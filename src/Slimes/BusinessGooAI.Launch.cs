using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Slimes leave the ship by flight, not by walk route. Too-big slimes fly off at the start of the landing descent (see LandingLaunchHost), so players see the arc. Door-size slimes
    /// with a job away from the ship fly when the door opens. At the head-home time every slime outside comes back.
    /// The host decides. Every peer plays the same arc (see SlimeLaunch).
    /// </summary>
    public partial class BusinessGooAI
    {
        private int _launchedLanding;
        private int _doorLaunched;
        private int _skipLoggedKey;
        private int _loggedLanding;
        private bool _launchInward;
        private bool _nearSet;
        private Vector3? _launchAnchor;

        private static bool LaunchEnabled => GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value;

        /// <summary>Host only. True from the head-home time until the ship leaves.</summary>
        private static bool HeadHomeNow()
        {
            var tod = TimeOfDay.Instance;
            if (tod == null || tod.currentLevel == null || !tod.currentLevel.planetHasTime) return false;
            int minutes = HeadHome.ParseClock(GoodForBusinessPlugin.ModConfig.HeadHomeTime.Value);
            if (minutes < 0) minutes = HeadHome.DefaultMinutes;
            return HeadHome.Due(tod.normalizedTimeOfDay, HeadHome.Normalized(minutes, tod.numberOfHours), tod.currentDayTimeStarted);
        }

        private bool OnCompany(StartOfRound round) => TooBigCompany(round);

        private static (float min, float max) LaunchBandNow(bool tooBig)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float min = cfg.LaunchMinMeters.Value;
            return ConfigRules.LaunchBand(min, tooBig ? ConfigRules.WideLaunchMeters(cfg.TooBigLaunchMaxMeters.Value, cfg.TooBigLandingMeters.Value) : cfg.LaunchMaxMeters.Value);
        }

        /// <summary>The rest ring for a too-big slime that stays near the ship: hull distance of its centre.</summary>
        private (float min, float max) NearShipBandNow()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var (lo, hi) = ConfigRules.LaunchBand(cfg.TooBigNearShipMinMeters.Value, cfg.TooBigNearShipMaxMeters.Value);
            return NearShipRing.Band(lo, hi, BodyRadius);
        }

        /// <summary>True when a slime of this body radius at the world point would overlap the lane out from the door and ramp.</summary>
        private bool InDoorLane(StartOfRound round, Vector3 world, float radius)
        {
            var ship = round.elevatorTransform;
            if (ship == null || !ShipHullBox.TryGet(round, out var hmin, out var hmax)) return false;
            var lf = ship.InverseTransformPoint(RampFoot(round));
            var dir = LaneDir(lf, hmin, hmax);
            var lp = ship.InverseTransformPoint(world);
            return DoorLane.Blocks((lp.x, lp.z), (lf.x, lf.z), (dir.x, dir.y), radius);
        }

        private static Vector2 LaneDir(Vector3 localFoot, (float x, float z) hmin, (float x, float z) hmax)
        {
            var dir = new Vector2(localFoot.x - (hmin.x + hmax.x) * 0.5f, localFoot.z - (hmin.z + hmax.z) * 0.5f);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.right;
            return dir.normalized;
        }

        /// <summary>Logs why a due launch was skipped, once per slime per landing key.</summary>
        private void LogLaunchSkip(int key, string kindOfLaunch, string reason)
        {
            if (_skipLoggedKey == key) return;
            _skipLoggedKey = key;
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime launch skipped ({kindOfLaunch}, {Kind}): {reason}");
        }

        /// <summary>Host only. True while a door-size launch is still due, so the walk route and the jobs wait for it.</summary>
        private bool DoorLaunchPending(StartOfRound round)
        {
            if (!LaunchEnabled || IsTooBig || _sync == null || round.elevatorTransform == null) return false;
            if (!round.shipHasLanded || round.hangarDoorsClosed || round.shipIsLeaving) return false; // closed door: nothing to hold for yet
            return DoorLaunch.Pending(true, LaunchRules.DoorSizePlan(Kind, OnCompany(round)), round.inShipPhase,
                DoorLaunch.LandingKey(SlimeLaunch.LandingId), _doorLaunched);
        }

        /// <summary>Host only. Called every frame before the ship-moving gate. Starts a launch when one is due.</summary>
        private void LaunchTick(StartOfRound round)
        {
            if (!LaunchEnabled || isEnemyDead || _sync == null || IsFloating) return;
            if (round.elevatorTransform == null) return;
            if (IsTooBig)
            {
                if (Captured || IsAway || InFacility || round.inShipPhase || round.shipIsLeaving || ShipRecall.Active) return;
                if (transform.parent != round.elevatorTransform || (_hopper != null && _hopper.IsHopping)) return;
                int id = SlimeLaunch.LandingId;
                if (id == 0 && round.shipHasLanded) id = -1; // joined after the descent: launch once now
                if (id == 0 || _launchedLanding == id) return;
                // The plan owns the descent launch: until it has run, this slime waits (no search, no cost).
                if (id > 0 && !LandingLaunchHost.PlanDone) return;
                // The landing launch (LandingLaunchHost) sends the slimes at the descent start. A slime that was not ready then, or joined late, goes
                // from here once the descent has started or the ship has landed.
                if (!LandedShipPose.DescentStarted && !round.shipHasLanded) return;
                if (!SearchBudget.CanBegin(Time.frameCount)) return;
                EndLeftoverJobs(round, "landing launch");
                if (!AtDeck(round) && !_wasFloating) { _launchedLanding = id; LogLaunchSkip(id, "too big", "not on the deck"); return; }
                var (tmin, tmax) = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip ? NearShipBandNow() : LaunchBandNow(true);
                bool got = TryFindLaunchSpot(round, tmin, tmax, true, out var spot, out bool usedFallback, out bool deferred);
                if (deferred) return; // the frame's search budget is used up: the search has not run, so this costs nothing
                _launchedLanding = id; // the result is final for this landing, a fallback spot too
                if (!got && !round.shipHasLanded)
                {
                    // The moon may still be loading. The slime keeps its place and the timed retry looks again (capped per landing).
                    LogLaunchSkip(id, "too big", "no usable spot in the descent, waits in orbit");
                    KeepOrbitWaiting(id);
                    LandingLaunchHost.Wait(this);
                    return;
                }
                if (!got) { LogLaunchSkip(id, "too big", "no ground it can hop from"); LandingLaunchHost.PlaceOnRoof(round, id, this); return; }
                _wasFloating = false;
                BeginLaunch(round, spot, usedFallback, false, null, 0f, false, true, "landing launch", spotChecked: true);
                return;
            }
            var step = DoorLaunchDecide(round, out int key, out var reason);
            if (step == DoorLaunchStep.Wait) return;
            if (step == DoorLaunchStep.Skip) { _doorLaunched = key; LogLaunchSkip(key, "door", reason ?? "skipped"); return; }
            DoorLaunchBatch.Run(round, key);
        }

        /// <summary>Host only. What the door-size launch rule says for this slime now. It changes nothing.</summary>
        internal DoorLaunchStep DoorLaunchDecide(StartOfRound round, out int key, out string? reason)
        {
            key = DoorLaunch.LandingKey(SlimeLaunch.LandingId);
            reason = null;
            if (!LaunchEnabled || isEnemyDead || _sync == null || IsFloating || IsTooBig || round.elevatorTransform == null) return DoorLaunchStep.Wait;
            var input = new DoorLaunchInput
            {
                Enabled = true, Landed = round.shipHasLanded, DoorsClosed = round.hangarDoorsClosed, InShipPhase = round.inShipPhase,
                Leaving = round.shipIsLeaving, Recall = ShipRecall.Active, LandingKey = key, DoneKey = _doorLaunched,
                Aboard = IsAboard(round), Plan = LaunchRules.DoorSizePlan(Kind, OnCompany(round)),
                Hopping = _hopper != null && _hopper.IsHopping, OnShipParent = transform.parent == round.elevatorTransform,
                Captured = Captured, Away = IsAway, InFacility = InFacility,
                PorterActive = Porter != null && Porter.Active, ScavActive = JobBusy,
            };
            return DoorLaunch.Decide(input, out reason);
        }

        /// <summary>Host only. Launches this slime out of the door after <paramref name="delay"/> seconds. Marks the landing as done.</summary>
        internal bool LaunchThroughDoor(StartOfRound round, int key, float delay)
        {
            var (min, max) = LaunchBandNow(false);
            bool got = TryFindLaunchSpot(round, min, max, false, out var pop, out bool usedFallback, out bool deferred);
            if (deferred) return false;
            _doorLaunched = key;
            if (!got)
            {
                LogLaunchSkip(key, "door", "no ground it can hop from");
                return true;
            }
            BeginLaunch(round, pop, usedFallback, false, null, delay, true, spotChecked: true);
            return true;
        }

        /// <summary>Host only. Flat distance to the inside door point, for the launch order.</summary>
        internal float DoorDistance(StartOfRound round)
        {
            var d = InsideDoorPoint(round) - transform.position;
            return Mathf.Sqrt(d.x * d.x + d.z * d.z);
        }

        private Vector3 LandingCenter(StartOfRound round)
        {
            if (round.shipLandingPosition != null) return round.shipLandingPosition.position;
            return RampFoot(round);
        }

        private Vector3 RampFoot(StartOfRound round)
        {
            if (ShipExit.TryOutsideWorld(round, out var outside)) return outside;
            return round.elevatorTransform != null ? round.elevatorTransform.position : transform.position;
        }

        /// <summary>True when the first solid below the point is part of the ship (outer deck, ramp, roof).</summary>
        private static bool IsShipBelow(StartOfRound round, Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 12f, FloorMask.Of(round), QueryTriggerInteraction.Ignore))
                return false;
            return hit.collider != null && hit.collider.transform.IsChildOf(round.elevatorTransform);
        }

        // Leave enough for the origin, path check, and the final body and floor checks.
        private const int FinishReserve = 40;
        private const float SpreadExtraMeters = 40f;
        internal static readonly LaunchSearchBudget SearchBudget = new LaunchSearchBudget();

        /// <summary>One-off callers use their existing alternate exit when the frame is full.</summary>
        private bool TryFindLaunchSpot(StartOfRound round, float minD, float maxD, bool keepOffShip, out Vector3 spot, out bool fallback) =>
            TryFindLaunchSpot(round, minD, maxD, keepOffShip, out spot, out fallback, out _);

        internal bool TryFindLaunchSpot(StartOfRound round, float minD, float maxD, bool keepOffShip, out Vector3 spot, out bool fallback, out bool deferred)
        {
            spot = default;
            fallback = false;
            deferred = true;
            if (!SearchBudget.CanBegin(Time.frameCount) || !BeginSearch(out var turn)) return false;
            using var search = turn;
            deferred = !SearchBudget.Begin(Time.frameCount);
            if (deferred) return false;
            using var _ = FrameWatch.Time("launch spot search");
            SearchBudget.Charge(3); // probe activation
            ForeignStructures.Request(round);
            if (ForeignStructures.Pending)
            {
                deferred = true; // the sliced structure scan is not done: wait for it, as for the probe grid
                return false;
            }
            ProbedGround.Ensure(round);
            bool pendingGrid = ProbeGridWait.Pending(ProbedGround.Active(round), ProbedGround.GridReady, ProbedGround.GaveUp);
            if (keepOffShip && pendingGrid)
            {
                LogFallback("probe grid pending, waits for ground");
                return false;
            }
            Vector3 result = FindLaunchSpot(round, minD, maxD, keepOffShip, pendingGrid, out bool found, out bool refused);
            if (DriveDeadline.Expired) { deferred = true; return false; }
            if (refused) return false;
            if (!found)
            {
                fallback = true;
                // Every fallback point passes the same floor test. A point that fails is no launch spot.
                if (SearchBudget.Exhausted || !SpotUsable(round, result, SearchBudget)) return false;
            }
            // Resolve crowding once, within this search. BeginLaunch uses this exact spot.
            result = RoomFor(result, false, SearchBudget);
            if (IsTooBig)
            {
                if (!SearchBudget.Charge(LaunchSearchBudget.BodyClearCost)) return false;
                if (!LandingSpotClear(result, BodyRadius, out var hit))
                {
                    if (ModLog.DebugOn)
                        ModLog.DebugEvery(BodyClear.RefusedLine(Kind.ToString(), hit != null ? hit.name : "?", hit != null ? LayerMask.LayerToName(hit.gameObject.layer) : "?")
                            + (fallback ? ", fallback spot" : "") + ", waiting for a free spot");
                    return false;
                }
            }
            if (SearchBudget.Exhausted) return false;
            spot = result;
            return true;
        }

        /// <summary>True when the hop could start from the point: a floor under it, and a floor to hop onto. Clear of other mods' structures.</summary>
        private bool SpotUsable(StartOfRound round, Vector3 p, LaunchSearchBudget? budget = null) =>
            !ForeignStructures.Blocks(p, BodyRadius)
            && HopFloorProbe.Passes(round, p, HopScale, null, IsTooBig ? "too big" : "door", out _, budget);

        /// <summary>A Casino Slime on the Company moon launches toward the casino entrance, not to whichever side has a free spot.</summary>
        internal (float x, float z)? CasinoAimWorld() => CasinoLaunchAim();

        private (float x, float z)? CasinoLaunchAim()
        {
            if (Kind != SlimeType.Casino || !GoodForBusinessPlugin.ModConfig.CasinoVisitCasino.Value) return null;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null || round.currentLevel.sceneName != SlimeWander.CompanySceneName || !CasinoWatch.Present) return null;
            var door = CasinoWatch.Door();
            return door == null ? ((float, float)?)null : (door.Outside.x, door.Outside.z);
        }

        private static int _herdLanding = int.MinValue, _herdCount;

        /// <summary>The herd size for the scatter reach, fixed for one landing so every slime of it uses the same reach.</summary>
        private static int HerdForScatter()
        {
            int id = SlimeLaunch.LandingId;
            if (_herdLanding != id) { _herdLanding = id; _herdCount = 0; }
            _herdCount = System.Math.Max(_herdCount, GooSpawner.Live.Count);
            return _herdCount;
        }

        private int _launchTries;

        private Vector3 FindLaunchSpot(StartOfRound round, float minD, float maxD, bool keepOffShip, bool pendingGrid, out bool found, out bool refused)
        {
            found = false;
            refused = false;
            _launchTries++;
            ForeignStructures.Ensure(round);
            float radius = BodyRadius;
            var foot = RampFoot(round);
            var ship = round.elevatorTransform;
            var ground = new Dictionary<(float, float), Vector3>();
            var valid = new List<(float x, float z)>();
            // The ship is still up in the descent when a too-big slime launches: sample the nav mesh at the landing height.
            float groundY = round.shipHasLanded ? foot.y : LandingCenter(round).y;
            if (ShipHullBox.TryGet(round, out var hmin, out var hmax))
            {
                // Each slime samples its own scattered distances (seeded, host only), out to a reach that grows with the herd.
                var scatter = new System.Random(LandingScatter.Seed(SlimeLaunch.LandingId, (int)NetworkObjectId, _launchTries));
                float reach = LandingScatter.Reach(HerdForScatter(), minD, maxD);
                foreach (var c in LandingScatter.Samples(scatter, hmin, hmax, minD, reach, maxD, keepOffShip ? 128 : 64))
                {
                    if (DriveDeadline.Expired) break;
                    if (SearchBudget.Remaining < FinishReserve || SearchBudget.Exhausted) break;
                    var w = ShipWorld(round, new Vector3(c.x, 0f, c.z));
                    w.y = groundY;
                    TryAddSpot(round, w, minD, maxD, ground, valid, keepOffShip);
                }
            }
            if (SearchBudget.Remaining >= FinishReserve && ShipWalkMap.Ready && ShipWalkMap.HasRoute)
                TryAddSpot(round, ShipWalkMap.GroundEnd, minD, maxD, ground, valid, keepOffShip);
            var others = LaunchOthers(round);
            Vector3 origin = ShipGroundPoint(round);
            // With the probe active there is no nav mesh, so haveOrigin stays false and the nav path check is skipped:
            // the probe grid only holds ground joined to the ship.
            NavMeshHit o = default;
            bool haveOrigin = SearchBudget.Charge(LaunchSearchBudget.SampleCost) && NavMesh.SamplePosition(origin, out o, 6f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            Func<(float x, float z), float> dist = pt => ShipHullBox.DistanceLanded(round, new Vector3(pt.x, foot.y, pt.z));
            string why = "no ground point in the ring";
            valid = LaunchSpots.AvoidCircles(valid, KeepClearCircles());
            var aim = CasinoLaunchAim();
            if (aim.HasValue) LogFallback("aiming the launch at the casino entrance");
            for (int pass = 0; pass < 2; pass++)
            {
                var list = new List<(float x, float z)>(valid);
                var crowd = pass == 0 ? others : new List<(float x, float z, float r)>();
                for (int tries = 0; tries < 8 && list.Count > 0 && !DriveDeadline.Expired; tries++)
                {
                    if (!LaunchSpots.Pick(dist, minD, maxD, list, crowd, radius, _rng, out var spot, aim)) break;
                    list.Remove(spot);
                    var gp = ground[(spot.x, spot.z)];
                    if (haveOrigin && keepOffShip
                        && (!SearchBudget.Charge(LaunchSearchBudget.PathCost)
                            || !(NavMesh.CalculatePath(o.position, gp, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete))) continue;
                    found = true;
                    return gp;
                }
                if (pass == 0 && valid.Count > 0) why = "ring crowded by other slimes";
            }
            // Straight out from the door, past the minimum hull distance.
            if (ShipHullBox.TryGet(round, out hmin, out hmax))
            {
                var lf = ship.InverseTransformPoint(foot);
                var dir = LaneDir(lf, hmin, hmax);
                // A too-big slime steps out of the lane first; a door-size slime goes straight out.
                float side = DoorLane.HalfWidth + radius + 1f;
                float[] offsets = keepOffShip ? new[] { side, -side } : new[] { 0f };
                foreach (float off in offsets)
                {
                    for (float t = 0f; t <= 60f && !DriveDeadline.Expired && SearchBudget.Remaining >= FinishReserve; t += 1f)
                    {
                        var w = ShipWorld(round, new Vector3(lf.x + dir.x * t - dir.y * off, 0f, lf.z + dir.y * t + dir.x * off));
                        w.y = groundY;
                        if (ShipHullBox.DistanceLanded(round, w) < minD + 1f) continue;
                        if (!SearchBudget.Charge(LaunchSearchBudget.SampleCost + 2 * LaunchSearchBudget.RayCost + LaunchSearchBudget.BodyClearCost)) break;
                        if (ProbedGround.Sample(w, 6f, out var fh)
                            && LaunchSpots.IsGround(IsShipBelow(round, fh), ShipHullBox.DistanceLanded(round, fh), minD)
                            && !GoodForBusinessAPI.IsWanderBlocked(fh) && !WaterSurface.TryFind(fh, fh.y, out _)
                            && !LandingSpotBlockedAt(fh) && SpotUsable(round, fh, SearchBudget))
                        {
                            LogFallback(why + (keepOffShip ? ", out beside the door lane" : ", straight out from the door"));
                            return fh;
                        }
                        break;
                    }
                }
            }
            if (ShipHullBox.TryGet(round, out hmin, out hmax))
            {
                // Door-size slimes too: the shared point beside the door stacked them there. Never one shared point: this slime gets its own point on a ring that grows round the hull, clear of the others.
                var lf2 = ship.InverseTransformPoint(foot);
                var dir2 = LaneDir(lf2, hmin, hmax);
                var taken = BusinessGooAI.OutsideDiscs(round, this);
                // Skip ring construction while the landing grid is empty.
                if (pendingGrid || SearchBudget.Remaining < FinishReserve || SearchBudget.Exhausted)
                {
                    LogFallback(why + (pendingGrid ? ", probe grid pending" : ", query limit"));
                    refused = true;
                    return default;
                }
                var pts = FallbackSpread.Points(hmin, hmax, (dir2.x, dir2.y), new[] { radius }, minD, LaunchSpots.ApartExtra, (c, r) =>
                {
                    var w = ShipWorld(round, new Vector3(c.x, 0f, c.z));
                    if (DoorLane.Blocks(c, (lf2.x, lf2.z), (dir2.x, dir2.y), r) || !HopTargets.IsClear((w.x, w.z), r, taken)) return true;
                    if (DriveDeadline.Expired || SearchBudget.Remaining < FinishReserve || !SearchBudget.Charge(LaunchSearchBudget.SampleCost)) return true;
                    bool hasCell = ProbedGround.Sample(w, 6f, out var sp);
                    if (hasCell && !SearchBudget.Charge(LaunchSearchBudget.BodyClearCost)) return true;
                    if (hasCell && !SpotUsable(round, sp, SearchBudget)) return true;
                    // A too-big body needs a probed cell and room.
                    return IsTooBig && (!hasCell || !LandingSpotClear(sp, r, out _));
                }, SearchBudget.Remaining, maxD + SpreadExtraMeters, FallbackSpread.MaxRings, out bool cut);
                if (cut)
                {
                    // The synthetic far-out point has not passed any lane or clearance tests.
                    LogFallback(why + ", spread check limit");
                    refused = true;
                    return default;
                }
                var sw = ShipWorld(round, new Vector3(pts[0].x, 0f, pts[0].z));
                sw.y = groundY;
                LogFallback(why + ", own spread point");
                return SearchBudget.Charge(LaunchSearchBudget.SampleCost) && ProbedGround.Sample(sw, 6f, out var sg) ? sg : sw;
            }
            LogFallback(why + ", beside the outside door");
            return SearchBudget.Charge(LaunchSearchBudget.SampleCost) && ProbedGround.Sample(foot, 4f, out var dh) ? dh : foot;
        }

        /// <summary>A ship-local point in world space. In the descent the ship is still up, so the landed pose is used.</summary>
        private static Vector3 ShipWorld(StartOfRound round, Vector3 local) =>
            !round.shipHasLanded && LandedShipPose.HasPose ? LandedShipPose.ToWorld(round, local) : round.elevatorTransform.TransformPoint(local);

        private void LogFallback(string why)
        {
            if (ModLog.DebugOn)
                ModLog.DebugEvery($"Slime launch spot fallback ({Kind}): {why}");
        }

        private void TryAddSpot(StartOfRound round, Vector3 candidate, float minD, float maxD,
            Dictionary<(float, float), Vector3> ground, List<(float x, float z)> valid, bool avoidLane)
        {
            if (!SearchBudget.Charge(LaunchSearchBudget.SampleCost)) return;
            if (!ProbedGround.Sample(candidate, 6f, out var p)) return;
            if (GoodForBusinessAPI.IsWanderBlocked(p)) return;
            if (!SearchBudget.Charge(LaunchSearchBudget.RayCost) || WaterSurface.TryFind(p, p.y, out _)) return;
            float hd = ShipHullBox.DistanceLanded(round, p); // the nav sample can move the point toward the hull
            if (hd < minD || hd > maxD) return;
            if (!SearchBudget.Charge(LaunchSearchBudget.RayCost + LaunchSearchBudget.BodyClearCost)) return;
            if (!LaunchSpots.IsGround(IsShipBelow(round, p), hd, minD)) return;
            if (avoidLane && InDoorLane(round, p, BodyRadius)) return; // a too-big slime never rests in front of the door
            if (LandingSpotBlockedAt(p)) return; // the whole body must fit beside a building
            if (!SpotUsable(round, p, SearchBudget)) return;
            ground[(p.x, p.z)] = p;
            valid.Add((p.x, p.z));
        }

        private Vector3 ShipGroundPoint(StartOfRound round)
        {
            if (round.groundOutsideShipSpawnPosition != null) return round.groundOutsideShipSpawnPosition.position;
            return RampFoot(round);
        }

        /// <summary>Other launched slimes and their goals, so two slimes do not land on one spot.</summary>
        private List<(float x, float z, float r)> LaunchOthers(StartOfRound round)
        {
            var list = new List<(float x, float z, float r)>();
            foreach (var o in GooSpawner.Live)
            {
                if (o == null || o == this || o.isEnemyDead || o.InFacility) continue;
                float r = o._hopper != null ? o._hopper.Radius : SlimeBody.BaseRadius;
                if (SlimeLaunch.IsLaunching(o._sync) && o._launchTo.HasValue) list.Add((o._launchTo.Value.x, o._launchTo.Value.z, r));
                else if (o.IsTooBig && o._restSpotLocal.HasValue && round.elevatorTransform != null)
                {
                    var rw = round.elevatorTransform.TransformPoint(o._restSpotLocal.Value);
                    list.Add((rw.x, rw.z, r));
                }
                else if (!o.IsTooBig || !o.AtDeck(round)) list.Add((o.transform.position.x, o.transform.position.z, r));
            }
            return list;
        }

        private Vector3? _launchTo;

        /// <summary>Host only. Sends the launch. <paramref name="inward"/> is a return flight into the ship.</summary>
        private void BeginLaunch(StartOfRound round, Vector3 to, bool fallback, bool inward, float? peakOverride = null, float delay = 0f, bool doorRoute = false, bool noWindUp = false, string? reason = null, bool spotChecked = false)
        {
            var from = transform.position;
            if (!spotChecked)
                to = RoomFor(to, inward || (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(to))); // never a point another slime holds
            NoteMove(from, to, inward ? DoorCross.FlyHome : DoorCross.Launch);
            float dist = Vector3.Distance(from, to);
            float duration = LaunchPath.Duration(dist);
            float peak = peakOverride ?? LaunchPath.Peak(dist);
            if (inward && peakOverride == null && ShipHullBox.TryGetTop(round, out float topLocal) && round.elevatorTransform != null)
            {
                // The arc goes over the hull roof, not through it.
                float topY = round.elevatorTransform.TransformPoint(new Vector3(0f, topLocal, 0f)).y;
                peak = LaunchPath.PeakClearing(dist, from.y, to.y, topY);
            }
            _launchInward = inward;
            _launchTo = to;
            _mode = Mode.Idle;
            Vector3 via1 = default, via2 = default;
            float restFor = duration;
            if (doorRoute)
            {
                // Hop to the inside door point, glide out through the doorway, then the arc from the outside door point.
                via1 = InsideDoorPoint(round);
                via2 = RampFoot(round);
                float arc = Vector3.Distance(via2, to);
                duration = LaunchPath.Duration(arc);
                peak = LaunchPath.Peak(arc);
                restFor = DoorRoute.Total(DoorRoute.Durations((from.x, from.y, from.z), (via1.x, via1.y, via1.z), duration));
            }
            var charge = noWindUp ? default : ChargeFor(round, Flat(from, to), false);
            _plan.Rest(delay + charge.Seconds + restFor + 1f);
            if (inward && ModLog.DebugOn)
                ModLog.Debug($"Slime flies home ({Kind}): from {ShipHullBox.Distance(round, from):0.0} m from the hull");
            if (!inward && LaunchLog.ShouldLog(_loggedLanding, SlimeLaunch.LandingId))
            {
                _loggedLanding = SlimeLaunch.LandingId;
                if (ModLog.DebugOn)
                {
                    float away = Flat(to, LandingCenter(round));
                    float hull = ShipHullBox.DistanceLanded(round, to);
                    ModLog.Debug(
                        $"Slime launched from the ship ({(inward ? "home" : IsTooBig ? "too big" : "door")}, {Kind}): to ({to.x:0.0}, {to.z:0.0}), {away:0.0} m from the landing spot, {hull:0.0} m from the hull{(fallback ? ", fallback" : "")}");
                }
            }
            SendLaunch(from, to, duration, peak, delay, false, doorRoute, via1, via2, charge, reason ?? (inward ? "home" : IsTooBig ? "off the ship" : "out of the door"));
        }

        private bool _takeOffFlight;

        /// <summary>Host only. A door-size slime outside that flies home when the ship starts to leave.</summary>
        internal bool TakeOffCandidate(StartOfRound r) =>
            LaunchEnabled && !IsTooBig && !isEnemyDead && !Captured && !IsFloating && !IsAway && !InFacility
            && _sync != null && r.elevatorTransform != null && !IsAboard(r);

        /// <summary>The casino door when this slime is a Casino Slime inside the casino at take-off; else null.</summary>
        internal CasinoDoor? CasinoRoute(Vector3 from) => Kind == SlimeType.Casino && CasinoWatch.Present && CasinoWatch.Inside(from) ? CasinoWatch.Door() : null;

        /// <summary>Seconds of hop and glide before the arc of a routed take-off flight.</summary>
        internal float TakeOffLead(Vector3 from)
        {
            var d = CasinoRoute(from);
            return d == null ? 0f : DoorRoute.HopSeconds(DoorRoute.Dist((from.x, from.y, from.z), (d.Inside.x, d.Inside.y, d.Inside.z))) + DoorRoute.GlideSeconds;
        }

        private void Log_CasinoHome(Vector3 from)
        {
            if (!ModLog.DebugOn) return;
            ModLog.Debug($"Casino Slime: going home for take-off from ({from.x:0.0}, {from.y:0.0}, {from.z:0.0}) (inside the casino, by the entrance).");
        }

        /// <summary>Host only. Flies this slime home from where it is, in ship-local space, after <paramref name="delay"/> seconds.</summary>
        internal void BeginTakeOffFlight(StartOfRound r, float distance, float delay, float duration)
        {
            WakeNap(WakeReason.TakeOff);
            _hopper?.CancelForCapture();
            var from = transform.position;
            var to = InsideDoorPoint(r);
            if (!IsTooBig && ShipRecall.NextAnchor(to.y) is Vector3 anchor)
            {
                float tr = TargetRadius;
                // Claimed, so no two fliers land on one spot.
                if (ShipClearance.FindClearSpot(anchor, tr, TargetProbe, transform, ShipRecall.Claims, ShipClearance.DoorKeepOut + tr, out var landing, maxSearch: UnstickSteps.WideSearch, maxCandidates: ShipRecall.SpotLimit())) to = landing;
            }
            var cdoor = CasinoRoute(from);
            if (cdoor != null) distance = Vector3.Distance(cdoor.Outside, to);
            float peak = TakeOffFlight.Peak(distance);
            if (ShipHullBox.TryGetTop(r, out float topLocal) && r.elevatorTransform != null)
            {
                float topY = r.elevatorTransform.TransformPoint(new Vector3(0f, topLocal, 0f)).y;
                peak = Mathf.Max(peak, LaunchPath.PeakClearing(Vector3.Distance(from, to), from.y, to.y, topY));
            }
            _takeOffFlight = true;
            _launchInward = true;
            _launchTo = to;
            _mode = Mode.Idle;
            float lead = 0f;
            if (cdoor != null)
            {
                lead = TakeOffLead(from);
                peak = Mathf.Max(TakeOffFlight.Peak(distance), peak);
                Log_CasinoHome(from);
            }
            _plan.Rest(delay + lead + duration + 1f);
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime flies home (take-off, {Kind}): from {distance:0.0} m{(cdoor != null ? ", out by the casino door" : "")}");
            if (cdoor != null) SendLaunch(from, to, duration, peak, delay, true, true, cdoor.Inside, cdoor.Outside, default, "take-off");
            else SendLaunch(from, to, duration, peak, delay, true, false, default, default, default, "take-off");
        }

        [ClientRpc]
        private void LaunchClientRpc(Vector3 from, Vector3 to, float duration, float peak, float delay, bool local, bool route, Vector3 via1, Vector3 via2)
        {
            try
            {
                SlimeLaunch.Begin(_sync!, this, from, to, duration, peak, delay, local, route, via1, via2);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.LaunchClientRpc", faultEx, this);
            }
        }

        [ClientRpc]
        private void LaunchSettleClientRpc(Vector3 elevatorLocal)
        {
            try
            {
                var round = StartOfRound.Instance;
                if (round == null || round.elevatorTransform == null || SlimeLaunch.IsLaunching(_sync)) return;
                if (transform.parent != round.elevatorTransform) transform.SetParent(round.elevatorTransform, true);
                transform.localPosition = elevatorLocal;
                serverPosition = transform.position;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.LaunchSettleClientRpc", faultEx, this);
            }
        }

        // ---- Bee Lover trip flights (host) ----

        /// <summary>
        /// A point 30 m toward the hive (or straight out from the door with no hive), lifted so the slime reads as flying off.
        /// </summary>
        internal Vector3 BeeAwayPoint(Vector3? hive)
        {
            var round = StartOfRound.Instance;
            var foot = round != null ? RampFoot(round) : transform.position;
            var origin = IsTooBig ? transform.position : foot;
            var dir = hive.HasValue ? (x: hive.Value.x - origin.x, z: hive.Value.z - origin.z) : (x: 0f, z: 0f);
            var lane = round != null && round.elevatorTransform != null
                ? (x: foot.x - round.elevatorTransform.position.x, z: foot.z - round.elevatorTransform.position.z)
                : (x: 1f, z: 0f);
            var p = BeeTrip.AwayPoint((origin.x, origin.y, origin.z), dir, lane);
            return new Vector3(p.x, p.y, p.z);
        }

        /// <summary>Host only. The leave flight: a door-size slime hops out of the door first, a too-big one flies from where it stands.</summary>
        internal void BeeLeaveFlight(Vector3? hive)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return;
            _hopper?.CancelForCapture();
            if (hive.HasValue && TryCarrierJump(round, hive.Value, CarrierLeg.Hive, "Beehive", beeTrip: true)) return;
            BeginLaunch(round, BeeAwayPoint(hive), false, false, null, 0f, !IsTooBig);
        }

        /// <summary>Host only. The leave flight ended (or was cut short). Nothing else is to run for this slime.</summary>
        internal void FinishBeeLeave()
        {
            _launchTo = null;
            _launchInward = false;
            _mode = Mode.Idle;
            _plan.Rest(1f);
            serverPosition = transform.position;
        }

        /// <summary>Host only. Flies the slime home in ship-local space from where it is. Returns the flight time.</summary>
        internal float BeeReturnFlight(StartOfRound round, Vector3? outsideSpot, int load)
        {
            if (load > 0 && !round.shipIsLeaving && !ShipRecall.Active &&
                TryCarrierJump(round, CarrierJumpHome(round), CarrierLeg.CarryHome, "Slimed Beehive", load: load, beeTrip: true))
                return _travelUntil - Time.time;

            // The trip must still return when the voluntary jump is unavailable or the ship takes off.
            Vector3 to;
            if (IsTooBig)
                to = outsideSpot.HasValue && !round.shipIsLeaving && SpotUsable(round, outsideSpot.Value) ? outsideSpot.Value : DeckPoint(round);
            else
            {
                to = HomePoint(round);
                float r = TargetRadius;
                if (ShipClearance.FindClearSpot(to, r, TargetProbe, transform, null, ShipClearance.DoorKeepOut + r, out var spot)) to = spot;
            }
            var from = transform.position;
            float dist = Vector3.Distance(from, to);
            float duration = LaunchPath.Duration(dist);
            float peak = LaunchPath.Peak(dist);
            if (ShipHullBox.TryGetTop(round, out float topLocal) && round.elevatorTransform != null)
            {
                float topY = round.elevatorTransform.TransformPoint(new Vector3(0f, topLocal, 0f)).y;
                peak = LaunchPath.PeakClearing(dist, from.y, to.y, topY);
            }
            _launchInward = true;
            _launchTo = to;
            _mode = Mode.Idle;
            var beeWind = ChargeFor(round, Flat(from, to), false);
            _plan.Rest(beeWind.Seconds + duration + 3f);
            SendLaunch(from, to, duration, peak, 0f, true, false, default, default, beeWind, load > 0 ? CarrierJump.Reason(CarrierLeg.CarryHome, "Slimed Beehive") : "bee return");
            return duration + beeWind.Seconds;
        }

        /// <summary>Host only. The slime is home. A too-big slime that returns outside goes back to its outside mode.</summary>
        internal void FinishBeeReturn(bool outside)
        {
            _launchTo = null;
            _launchInward = false;
            _nearSet = false;
            serverPosition = transform.position;
            if (outside)
            {
                _mode = Mode.Out;
                _launchAnchor = transform.position;
                _outsideUntil = Time.time + 1e6f;
            }
            else
            {
                _mode = Mode.Idle;
                _launchAnchor = null;
            }
            _plan.Rest(1f);
        }

        /// <summary>Host only. The flight ended and the slime rides the ship again.</summary>
        internal void OnLaunchLanded()
        {
            if (_casinoClaim)
            {
                _casinoClaim = false;
                NoteDoorEntered("casino");
            }
            var round = StartOfRound.Instance;
            serverPosition = transform.position;
            if (IsServer) NapHost.WakeNear(transform.position, BodyRadius, WakeReason.LandedOn, this);
            if (_travelJump && Time.time < _travelUntil + 5f)
            {
                // A travel jump: the slime carries on with its job from where it landed.
                _travelJump = false;
                _launchTo = null;
                if (round != null && round.elevatorTransform != null)
                    LaunchSettleClientRpc(round.elevatorTransform.InverseTransformPoint(transform.position));
                OnHopLanded();
                return;
            }
            if (IsAway) { _launchTo = null; return; } // a Bee Lover trip flight: BeeLoverAbility runs the rest
            _launchTo = null;
            _flight = TooBigAbility.LandingFlight.None;
            UpdateFace();
            _nearSet = false;
            _noFloor.NewLanding();
            if (round != null && round.elevatorTransform != null)
                LaunchSettleClientRpc(round.elevatorTransform.InverseTransformPoint(transform.position));
            if (_launchInward)
            {
                _mode = Mode.Idle;
                _launchAnchor = null;
            }
            else
            {
                _mode = Mode.Out;
                _launchAnchor = transform.position;
                _outsideUntil = Time.time + 1e6f;
            }
            _launchInward = false;
            _plan.Rest(1f);
            if (_takeOffFlight && round != null)
            {
                _takeOffFlight = false;
                _mode = Mode.Idle;
                if (Kind == SlimeType.Casino && ModLog.DebugOn) ModLog.Debug("Casino Slime: aboard for take-off (flight).");
                Scav?.OnRecall(round);
                Casino?.OnRecall();
                if (Porter != null && Porter.CarriedCount > 0) Porter.End("ship taking off");
            }
        }

        // ---- Ground rules for a launched too-big slime ----

        /// <summary>
        /// Host only. A launched too-big slime stays off the deck. It stays near the ship, or roams where it landed.
        /// Returns true when it handled the slime.
        /// </summary>
        private bool RunLaunchedTooBig(StartOfRound round, float monster, float turnBack)
        {
            if (!LaunchEnabled) return false;
            bool atDeck = AtDeck(round);
            if (atDeck)
            {
                // Waiting for its launch. It never walks out on a route.
                if (ShipRecall.Active) return false;
                if (_mode != Mode.Idle) { _mode = Mode.Idle; _plan.Rest(1f); }
                return true;
            }
            if (ShipRecall.Active)
            {
                if (ShipRecall.SecondsLeft <= 0f) TeleportToShipIfOutside("too big, window over");
                return true;
            }
            if (!round.shipHasLanded) return true;
            bool near = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip || HeadHomeNow() || monster < turnBack
                || !GoodForBusinessPlugin.ModConfig.SlimesWander.Value;
            if (_mode != Mode.Out) { _mode = Mode.Out; _plan.Rest(1f); }
            if (!near) _nearSet = false;
            else if (!_nearSet)
            {
                if (!BeginSearch(out var nearTurn)) return true;
                using var nearSearch = nearTurn;
                _nearSet = true;
                if (TooBigRestSpot(round, out var spot)) _plan.SetGoal((spot.x, spot.z), false);
                else if (DriveDeadline.Expired) _nearSet = false;
                else if (TryPickLaunchedSpot(round, true, out spot)) _plan.SetGoal((spot.x, spot.z), false);
                else if (DriveDeadline.Expired) _nearSet = false;
            }
            NapStoreTurnBack(turnBack);
            if (near && _nearSet && !HeadHomeNow()) NapMarkIdle();
            return true;
        }

        /// <summary>
        /// Host only. A ground spot for a launched too-big slime. Near the ship: in the rest ring from the hull to the slime's edge.
        /// Roaming: around where it landed. Both keep out of the lane in front of the door.
        /// </summary>
        private bool TryPickLaunchedSpot(StartOfRound round, bool nearShip, out Vector3 spot, TooBigRest.RejectTally? tally = null, Func<Vector3, bool>? extra = null, float widen = 0f)
        {
            spot = default;
            if (!BeginSearch(out var turn)) return false;
            using var search = turn;
            using var timer = FrameWatch.Time("launched spot search");
            var foot = RampFoot(round);
            float radius = BodyRadius;
            var valid = new List<(float x, float z)>();
            var ground = new Dictionary<(float, float), Vector3>();
            Bounds? ship = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : (Bounds?)null;
            bool useHull = nearShip && ShipHullBox.TryGet(round, out _, out _);
            Vector3 center = nearShip || !_launchAnchor.HasValue ? foot : _launchAnchor.Value;
            float min, max;
            List<(float x, float z)> cand;
            if (useHull)
            {
                ShipHullBox.TryGet(round, out var hmin, out var hmax);
                (min, max) = NearShipBandNow();
                max += widen; // each failed retry searches 10 m wider
                cand = new List<(float x, float z)>();
                foreach (var c in ShipHull.RingPoints(hmin, hmax, min, max, 16, 4))
                {
                    var w = round.elevatorTransform.TransformPoint(new Vector3(c.x, 0f, c.z));
                    cand.Add((w.x, w.z));
                }
            }
            else
            {
                min = nearShip ? 6f : 3f;
                max = nearShip ? 12f : Mathf.Max(min + 1f, RoamRange(round));
                cand = LaunchSpots.RingPoints((center.x, center.z), min, max, 12, 3);
            }
            foreach (var c in cand)
            {
                if (DriveDeadline.Expired) break;
                if (!ProbedGround.Sample(new Vector3(c.x, foot.y, c.z), 3f, out var p)) { if (tally != null) tally.NoGround++; continue; }
                if (GoodForBusinessAPI.IsWanderBlocked(p) || WaterSurface.TryFind(p, p.y, out _)) { if (tally != null) tally.Water++; continue; }
                if (InDoorLane(round, p, radius) || (extra != null && !extra(p))) { if (tally != null) tally.Lane++; continue; }
                if (BodyBlockedAt(p) || InKeepClearCircle(p)) { if (tally != null) tally.Body++; continue; }
                if (ShipHullBox.TryGet(round, out var kmin, out var kmax) && round.elevatorTransform != null)
                {
                    var kl = round.elevatorTransform.InverseTransformPoint(p);
                    if (HullKeepOut.Inside((kl.x, kl.z), kmin, kmax, radius)) { if (tally != null) tally.Hull++; continue; }
                }
                if (useHull)
                {
                    if (IsShipBelow(round, p)) { if (tally != null) tally.Hull++; continue; }
                    float hd = ShipHullBox.Distance(round, p);
                    if (hd < min || hd > max) { if (tally != null) tally.OutOfBand++; continue; }
                }
                else
                {
                    if (ship.HasValue)
                    {
                        var b = ship.Value;
                        b.Expand(new Vector3((radius + 2f) * 2f, 20f, (radius + 2f) * 2f));
                        if (b.Contains(p)) { if (tally != null) tally.Hull++; continue; }
                    }
                    if (Flat(p, foot) < TooBigRoam.KeepOutMeters + radius) { if (tally != null) tally.OutOfBand++; continue; }
                }
                valid.Add((p.x, p.z));
                ground[(p.x, p.z)] = p;
            }
            bool ok = useHull
                ? LaunchSpots.Pick(pt => ShipHullBox.Distance(round, new Vector3(pt.x, foot.y, pt.z)), min, max, valid, LaunchOthers(round), radius, _rng, out var s)
                : LaunchSpots.Pick((center.x, center.z), min, max, valid, LaunchOthers(round), radius, _rng, out s);
            if (!ok) { if (tally != null) tally.Crowded += valid.Count; return false; }
            spot = ground[(s.x, s.z)];
            return true;
        }

        // ---- Going home ----

        private const float HullMargin = 1.5f;
        private float _underHullCheckAt;
        private readonly LaunchRetry _hullRetry = new LaunchRetry(1f, 3);
        private int _hullLanding;
        private (float x, float z)? _approachSet;

        /// <summary>Host only. Where a returning slime heads: the ship's home point aboard, else a point outside the hull to fly in from.</summary>
        private Vector3 HomeGoal(StartOfRound round)
        {
            if (!LaunchEnabled || IsTooBig || InFacility || IsAboard(round) || !ShipHullBox.TryGet(round, out var hmin, out var hmax)
                || round.elevatorTransform == null) return HomePoint(round);
            var ship = round.elevatorTransform;
            var l = ship.InverseTransformPoint(transform.position);
            float stand = Mathf.Max(GoodForBusinessPlugin.ModConfig.LaunchMinMeters.Value, GoodForBusinessPlugin.ModConfig.LaunchMaxMeters.Value - 2f);
            var a = HullKeepOut.ApproachPoint((l.x, l.z), hmin, hmax, stand);
            var w = ship.TransformPoint(new Vector3(a.x, l.y, a.z));
            w.y = transform.position.y;
            return ProbedGround.Sample(w, 4f, out var g) ? g : w;
        }

        /// <summary>The path with a way round the hull box. A job slime that walks up the ramp keeps the door lane.</summary>
        private List<(float x, float z)> KeepOffHull(StartOfRound round, List<(float x, float z)> corners)
        {
            var ship = round.elevatorTransform;
            if (ship == null || corners.Count < 2 || !ShipHullBox.TryGet(round, out var hmin, out var hmax)) return corners;
            float y = ship.InverseTransformPoint(transform.position).y;
            var local = new List<(float x, float z)>(corners.Count);
            foreach (var c in corners) { var l = ship.InverseTransformPoint(new Vector3(c.x, transform.position.y, c.z)); local.Add((l.x, l.z)); }
            Func<(float x, float z), (float x, float z), bool>? lane = null;
            bool walksUp = !LaunchEnabled || (Porter != null && Porter.Active) || JobBusy;
            if (walksUp)
            {
                var lf = ship.InverseTransformPoint(RampFoot(round));
                var dir = LaneDir(lf, hmin, hmax);
                float r = BodyRadius;
                lane = (a, b) => DoorLane.Blocks(a, (lf.x, lf.z), (dir.x, dir.y), r) && DoorLane.Blocks(b, (lf.x, lf.z), (dir.x, dir.y), r);
            }
            var routed = HullKeepOut.Detour(local, hmin, hmax, BodyRadius + HullMargin, lane);
            if (routed.Count == local.Count) return corners;
            var world = new List<(float x, float z)>(routed.Count);
            foreach (var c in routed) { var w = ship.TransformPoint(new Vector3(c.x, y, c.z)); world.Add((w.x, w.z)); }
            return world;
        }

        /// <summary>
        /// Host only. A door-size slime that is outside and returning walks to a point near the hull, then flies in along an arc
        /// (the launch in reverse). It never walks up to the door from the ground. A job slime that carries loot keeps its own walk.
        /// </summary>
        private void FlyHomeTick(StartOfRound round)
        {
            if (!WillFlyHome() || IsAway || Captured || CrowdResting(round)) return;
            if (!round.shipHasLanded || round.shipIsLeaving || IsAboard(round) || SlimeLaunch.IsLaunching(_sync)) return;
            if (_hopper != null && _hopper.IsHopping) return;
            float hull = ShipHullBox.Distance(round, transform.position);
            if (HullKeepOut.ShouldFlyIn(hull, GoodForBusinessPlugin.ModConfig.LaunchMaxMeters.Value))
            {
                _approachSet = null;
                BeginLaunch(round, InsideDoorPoint(round), false, true);
                return;
            }
            if (_plan.Mode == TravelMode.Resting || !_approachSet.HasValue)
            {
                var g = HomeGoal(round);
                _approachSet = (g.x, g.z);
                _plan.SetGoal((g.x, g.z), true);
            }
        }

        /// <summary>
        /// Host only. A slime outside on the ground under the hull or the outer deck flies in when it is going home, else out to a launch spot.
        /// </summary>
        private void UnderHullTick(StartOfRound round)
        {
            if (!LaunchEnabled || IsTooBig || InFacility || IsAway || Captured || isEnemyDead || Time.time < _underHullCheckAt) return;
            if (!round.shipHasLanded || round.shipIsLeaving || round.inShipPhase || round.elevatorTransform == null) return;
            if (SlimeLaunch.IsLaunching(_sync) || (_hopper != null && _hopper.IsHopping) || IsAboard(round)) return;
            if (Porter != null && Porter.Active) return;
            if (JobBusy) return;
            _underHullCheckAt = Time.time + 1f;
            if (!ShipHullBox.TryGet(round, out var hmin, out var hmax)) return;
            var ship = round.elevatorTransform;
            var l = ship.InverseTransformPoint(transform.position);
            if (!HullKeepOut.Inside((l.x, l.z), hmin, hmax, 0f)) return;
            if (InDoorLane(round, transform.position, 0f)) return; // on the ramp
            bool home = _mode == Mode.Returning || ShipRecall.Active || HeadHomeNow();
            if (home) { BeginLaunch(round, InsideDoorPoint(round), false, true); return; }
            var entrance = CasinoLaunchAim();
            if (!CasinoEntrance.UnderHullLaunchAllowed(entrance.HasValue))
            {
                // A Casino Slime off the ship has the entrance as its goal: it jumps there, never "out of the door" away from it.
                _underHullCheckAt = Time.time + 5f;
                var door = CasinoWatch.Door();
                if (door != null && !SlimeLaunch.IsLaunching(_sync))
                    TrySuperJump(round, door.Outside, "to the casino entrance", true);
                return;
            }
            var (min, max) = LaunchBandNow(false);
            if (_hullLanding != SlimeLaunch.LandingId)
            {
                _hullLanding = SlimeLaunch.LandingId;
                _hullRetry.Clear();
            }
            if (!SearchBudget.CanBegin(Time.frameCount) || !_hullRetry.TryNow(0, Time.realtimeSinceStartup, Time.frameCount)) return;
            if (!TryFindLaunchSpot(round, min, max, false, out var spot, out _))
            {
                if (_hullRetry.ShouldLogGiveUp(0)) ModLog.Debug($"Under-hull launch gave up ({Kind}) after three tries.");
                return;
            }
            BeginLaunch(round, spot, false, false, spotChecked: true);
        }

        /// <summary>Logs the reason a slime turns for home. One line per turn-back.</summary>
        private void LogTurnBack(ReturnReason reason, WanderInput i, EnemyAI? monster)
        {
            if (!ModLog.DebugOn) return;
            string detail = reason switch
            {
                ReturnReason.Range => SlimeWander.RangeDetail(i.DistanceFromAnchor, i.Range, i.Launched),
                ReturnReason.Monster => $"{(monster != null && monster.enemyType != null ? monster.enemyType.enemyName : "a monster")} {i.NearestMonsterDistance:0.0} m away, turn-back distance {i.TurnBackDistance:0.0} m",
                ReturnReason.Recall => $"ship recall, {Mathf.Max(0f, i.RecallSecondsLeft):0.0} s left",
                ReturnReason.Time => "head-home time",
                ReturnReason.NoJob => "nothing left to do",
                ReturnReason.ShipClosed => "the ship door is shut or the ship is not landed",
                _ => "unknown",
            };
            var p = transform.position;
            ModLog.Debug($"Slime turns back ({reason}, {Kind}): {detail}, goal {i.Goal.ToString().ToLowerInvariant()}. at ({p.x:0.0}, {p.z:0.0}), {(Door != null ? "door known" : "no door")}");
        }

        /// <summary>Host only. At the head-home time a free door-size slime outside turns for home.</summary>
        private void HeadHomeTick(StartOfRound round)
        {
            if (!LaunchEnabled || IsTooBig || InFacility || IsAway || Captured || _mode == Mode.Returning) return;
            if (!round.shipHasLanded || round.shipIsLeaving || IsAboard(round) || SlimeLaunch.IsLaunching(_sync)) return;
            if (Porter != null && Porter.Active) return;
            if (JobBusy) return;
            if (!HeadHomeNow()) return;
            LogWhere("heading home");
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime turns back (Time, {Kind}): head-home time");
            _mode = Mode.Returning;
            var d = HomeGoal(round);
            _plan.SetGoal((d.x, d.z), true);
        }

        /// <summary>True when the generic wander code, not a job, must run this slime now (head-home time).</summary>
        private bool SkipJobsForHome() =>
            LaunchEnabled && !InFacility && HeadHomeNow()
            && !(Porter != null && Porter.Active) && !JobBusy;
    }
}

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. When the ship starts to leave, every door-size slime outside flies home, nearest first.</summary>
    internal static class TakeOffFlyHome
    {
        public static void Begin(StartOfRound round)
        {
            var goos = new List<BusinessGooAI>();
            var dist = new List<float>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned || !g.TakeOffCandidate(round)) continue;
                goos.Add(g);
                dist.Add(ShipHullBox.Distance(round, g.transform.position));
            }
            if (goos.Count == 0) return;
            var leads = new List<float>();
            foreach (var g in goos) leads.Add(g.TakeOffLead(g.transform.position));
            var plan = TakeOffFlight.Plan(dist, 0f, leads);
            int flying = 0, teleported = 0;
            for (int i = 0; i < goos.Count; i++)
            {
                if (plan[i].Fly) { goos[i].BeginTakeOffFlight(round, dist[i], plan[i].Delay, plan[i].Duration); flying++; }
                else { goos[i].TeleportToShipIfOutside(plan[i].Reason ?? "no time to fly"); teleported++; }
            }
            if (ModLog.DebugOn)
                ModLog.Debug($"Take-off fly-home: {flying} flying, {teleported} teleported, stagger {TakeOffFlight.Step(goos.Count):0.00} s");
        }
    }
}

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. At landing the door-size slimes that are due fly out one after another, nearest the door first.</summary>
    internal static class DoorLaunchBatch
    {
        private static int _batchFrame = -1;
        private static int _cursorKey;
        private static float _cursor;

        public static void Run(StartOfRound round, int key)
        {
            if (_batchFrame == Time.frameCount || !BusinessGooAI.SearchBudget.CanBegin(Time.frameCount)) return;
            _batchFrame = Time.frameCount;
            var goos = new List<BusinessGooAI>();
            var dist = new List<float>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned) continue;
                if (g.DoorLaunchDecide(round, out int k, out _) != DoorLaunchStep.Launch || k != key) continue;
                goos.Add(g);
                dist.Add(g.DoorDistance(round));
            }
            if (goos.Count == 0) return;
            float setting = GoodForBusinessPlugin.ModConfig.LaunchStaggerSeconds.Value;
            float offset = _cursorKey == key ? Mathf.Clamp(_cursor - Time.time, 0f, LaunchStagger.MaxTotalSeconds) : 0f;
            var delays = LaunchStagger.Plan(dist, setting, offset);
            float gap = LaunchStagger.Gap(goos.Count, setting);
            // Nearest first, so each landing spot is picked with the earlier ones in place.
            var order = new List<int>();
            for (int i = 0; i < goos.Count; i++) order.Add(i);
            order.Sort((a, b) => delays[a] != delays[b] ? delays[a].CompareTo(delays[b]) : a.CompareTo(b));
            foreach (int i in order)
            {
                // Deferred slimes keep their pending key. Reserve stagger time only for searches that ran.
                if (!goos[i].LaunchThroughDoor(round, key, delays[i])) break;
                _cursorKey = key;
                _cursor = Time.time + delays[i] + gap;
            }
        }
    }
}
