using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Slimes leave the ship by flight, not by walk route. Too-big slimes fly off shortly before touchdown, so players see the arc. Door-size slimes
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
        private float _nearRampSince = -1f;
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
            return ConfigRules.LaunchBand(min, tooBig ? cfg.TooBigLandingMeters.Value : cfg.LaunchMaxMeters.Value);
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
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime launch skipped ({kindOfLaunch}, {Kind}): {reason}");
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
                if (Captured || IsAway || InFacility || Errand != null || round.inShipPhase || round.shipIsLeaving || ShipRecall.Active) return;
                if (transform.parent != round.elevatorTransform || (_hopper != null && _hopper.IsHopping)) return;
                if (Porter != null && Porter.Active) return;
                if (Scav != null && Scav.Active) return;
                int id = SlimeLaunch.LandingId;
                if (id == 0 && round.shipHasLanded) id = -1; // joined after the descent: launch once now
                if (id == 0 || _launchedLanding == id) return;
                // Late in the descent, so the arc is seen and the slime lands at about touchdown. A landed ship launches at once.
                if (!TooBigLaunchTiming.Due(round.shipHasLanded, Time.time - SlimeLaunch.LandingStartTime,
                        TooBigLaunchTiming.ExpectedDescent(SlimeLaunch.LastDescentSeconds),
                        GoodForBusinessPlugin.ModConfig.TooBigLaunchSecondsBeforeTouchdown.Value)) return;
                if (!AtDeck(round) && !_wasFloating) { _launchedLanding = id; LogLaunchSkip(id, "too big", "not on the deck"); return; }
                var (tmin, tmax) = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip ? NearShipBandNow() : LaunchBandNow(true);
                var spot = FindLaunchSpot(round, tmin, tmax, true, out bool found);
                if (!found && !round.shipHasLanded) return; // the moon may still be loading: try again, or fall back at landing end
                _launchedLanding = id;
                _wasFloating = false;
                BeginLaunch(round, spot, !found, false);
                return;
            }
            int key = DoorLaunch.LandingKey(SlimeLaunch.LandingId);
            var input = new DoorLaunchInput
            {
                Enabled = true, Landed = round.shipHasLanded, DoorsClosed = round.hangarDoorsClosed, InShipPhase = round.inShipPhase,
                Leaving = round.shipIsLeaving, Recall = ShipRecall.Active, LandingKey = key, DoneKey = _doorLaunched,
                Aboard = IsAboard(round), Plan = LaunchRules.DoorSizePlan(Kind, OnCompany(round)),
                Hopping = _hopper != null && _hopper.IsHopping, OnShipParent = transform.parent == round.elevatorTransform,
                Captured = Captured, Away = IsAway, InFacility = InFacility, Errand = Errand != null,
                PorterActive = Porter != null && Porter.Active, ScavActive = Scav != null && Scav.Active,
            };
            var step = DoorLaunch.Decide(input, out var reason);
            if (step == DoorLaunchStep.Wait) return;
            _doorLaunched = key;
            if (step == DoorLaunchStep.Skip) { LogLaunchSkip(key, "door", reason ?? "skipped"); return; }
            var (min, max) = LaunchBandNow(false);
            var pop = FindLaunchSpot(round, min, max, false, out bool ok);
            BeginLaunch(round, pop, !ok, false);
        }

        private Vector3 LandingCenter(StartOfRound round)
        {
            if (round.shipLandingPosition != null) return round.shipLandingPosition.position;
            return RampFoot(round);
        }

        private Vector3 RampFoot(StartOfRound round)
        {
            var d = Door;
            if (d != null && d.outsideDoorPoint != null) return d.outsideDoorPoint.position;
            return round.elevatorTransform != null ? round.elevatorTransform.position : transform.position;
        }

        /// <summary>True when the first solid below the point is part of the ship (outer deck, ramp, roof).</summary>
        private static bool IsShipBelow(StartOfRound round, Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 12f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                return false;
            return hit.collider != null && hit.collider.transform.IsChildOf(round.elevatorTransform);
        }

        /// <summary>
        /// A walkable ground point at hull distance [minD, maxD]: on the nav mesh, on the ground (never the outer deck, the ramp or
        /// any part of the ship), not water, not blocked, and joined to the ship's ground point. With none, a point straight out
        /// from the door, then the point beside the outside door (found is false).
        /// </summary>
        private Vector3 FindLaunchSpot(StartOfRound round, float minD, float maxD, bool keepOffShip, out bool found)
        {
            found = false;
            float radius = BodyRadius;
            var foot = RampFoot(round);
            var ship = round.elevatorTransform;
            var ground = new Dictionary<(float, float), Vector3>();
            var valid = new List<(float x, float z)>();
            // The ship is still up in the descent when a too-big slime launches: sample the nav mesh at the landing height.
            float groundY = round.shipHasLanded ? foot.y : LandingCenter(round).y;
            ProbedGround.Ensure(round);
            if (ShipHullBox.TryGet(round, out var hmin, out var hmax))
            {
                foreach (var c in ShipHull.RingPoints(hmin, hmax, minD, maxD, 16, 4))
                {
                    var w = ship.TransformPoint(new Vector3(c.x, 0f, c.z));
                    w.y = groundY;
                    TryAddSpot(round, w, minD, maxD, ground, valid, keepOffShip);
                }
            }
            if (ShipWalkMap.Ready && ShipWalkMap.HasRoute)
                TryAddSpot(round, ShipWalkMap.GroundEnd, minD, maxD, ground, valid, keepOffShip);
            var others = LaunchOthers(round);
            Vector3 origin = ShipGroundPoint(round);
            // With the probe active there is no nav mesh, so haveOrigin stays false and the nav path check is skipped:
            // the probe grid only holds ground joined to the ship.
            bool haveOrigin = NavMesh.SamplePosition(origin, out var o, 6f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            Func<(float x, float z), float> dist = pt => ShipHullBox.Distance(round, new Vector3(pt.x, foot.y, pt.z));
            string why = "no ground point in the ring";
            for (int pass = 0; pass < 2; pass++)
            {
                var list = new List<(float x, float z)>(valid);
                var crowd = pass == 0 ? others : new List<(float x, float z, float r)>();
                for (int tries = 0; tries < 8 && list.Count > 0; tries++)
                {
                    if (!LaunchSpots.Pick(dist, minD, maxD, list, crowd, radius, _rng, out var spot)) break;
                    list.Remove(spot);
                    var gp = ground[(spot.x, spot.z)];
                    if (haveOrigin && keepOffShip
                        && !(NavMesh.CalculatePath(o.position, gp, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)) continue;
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
                    for (float t = 0f; t <= 60f; t += 1f)
                    {
                        var w = ship.TransformPoint(new Vector3(lf.x + dir.x * t - dir.y * off, 0f, lf.z + dir.y * t + dir.x * off));
                        w.y = groundY;
                        if (ShipHullBox.Distance(round, w) < minD + 1f) continue;
                        if (ProbedGround.Sample(w, 6f, out var fh)
                            && LaunchSpots.IsGround(IsShipBelow(round, fh), ShipHullBox.Distance(round, fh), minD)
                            && !GoodForBusinessAPI.IsWanderBlocked(fh) && !WaterSurface.TryFind(fh, fh.y, out _))
                        {
                            LogFallback(why + (keepOffShip ? ", out beside the door lane" : ", straight out from the door"));
                            return fh;
                        }
                        break;
                    }
                }
            }
            LogFallback(why + ", beside the outside door");
            return ProbedGround.Sample(foot, 4f, out var dh) ? dh : foot;
        }

        private void LogFallback(string why)
        {
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime launch spot fallback ({Kind}): {why}");
        }

        private void TryAddSpot(StartOfRound round, Vector3 candidate, float minD, float maxD,
            Dictionary<(float, float), Vector3> ground, List<(float x, float z)> valid, bool avoidLane)
        {
            if (!ProbedGround.Sample(candidate, 6f, out var p)) return;
            if (GoodForBusinessAPI.IsWanderBlocked(p)) return;
            if (WaterSurface.TryFind(p, p.y, out _)) return;
            float hd = ShipHullBox.Distance(round, p); // the nav sample can move the point toward the hull
            if (hd < minD || hd > maxD) return;
            if (!LaunchSpots.IsGround(IsShipBelow(round, p), hd, minD)) return;
            if (avoidLane && InDoorLane(round, p, BodyRadius)) return; // a too-big slime never rests in front of the door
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
                else if (!o.IsTooBig || !o.AtDeck(round)) list.Add((o.transform.position.x, o.transform.position.z, r));
            }
            return list;
        }

        private Vector3? _launchTo;

        /// <summary>Host only. Sends the launch. <paramref name="inward"/> is a return flight into the ship.</summary>
        private void BeginLaunch(StartOfRound round, Vector3 to, bool fallback, bool inward)
        {
            var from = transform.position;
            float dist = Vector3.Distance(from, to);
            float duration = LaunchPath.Duration(dist);
            float peak = LaunchPath.Peak(dist);
            _launchInward = inward;
            _launchTo = to;
            _mode = Mode.Idle;
            _plan.Rest(duration + 1f);
            if (LaunchLog.ShouldLog(_loggedLanding, SlimeLaunch.LandingId))
            {
                _loggedLanding = SlimeLaunch.LandingId;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                {
                    float away = Flat(to, LandingCenter(round));
                    float hull = ShipHullBox.Distance(round, to);
                    GoodForBusinessPlugin.Log.LogInfo(
                        $"[GoodForBusiness] Slime launched from the ship ({(inward ? "home" : IsTooBig ? "too big" : "door")}, {Kind}): to ({to.x:0.0}, {to.z:0.0}), {away:0.0} m from the landing spot, {hull:0.0} m from the hull{(fallback ? ", fallback" : "")}");
                }
            }
            LaunchClientRpc(from, to, duration, peak);
        }

        [ClientRpc]
        private void LaunchClientRpc(Vector3 from, Vector3 to, float duration, float peak)
        {
            SlimeLaunch.Begin(_sync!, this, from, to, duration, peak);
        }

        [ClientRpc]
        private void LaunchSettleClientRpc(Vector3 elevatorLocal)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null || SlimeLaunch.IsLaunching(_sync)) return;
            if (transform.parent != round.elevatorTransform) transform.SetParent(round.elevatorTransform, true);
            transform.localPosition = elevatorLocal;
            serverPosition = transform.position;
        }

        /// <summary>Host only. The flight ended and the slime rides the ship again.</summary>
        internal void OnLaunchLanded()
        {
            var round = StartOfRound.Instance;
            serverPosition = transform.position;
            _launchTo = null;
            _nearSet = false;
            _nearRampSince = -1f;
            if (round != null && round.elevatorTransform != null)
                LaunchSettleClientRpc(round.elevatorTransform.InverseTransformPoint(transform.position));
            if (_launchInward)
            {
                _mode = Mode.Idle;
            }
            else
            {
                _mode = Mode.Out;
                _launchAnchor = transform.position;
                _outsideUntil = Time.time + 1e6f;
            }
            _launchInward = false;
            _plan.Rest(1f);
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
                if (ShipRecall.SecondsLeft <= 0f) TeleportToShipIfOutside();
                return true;
            }
            if (!round.shipHasLanded) return true;
            bool near = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip || HeadHomeNow() || monster < turnBack
                || !GoodForBusinessPlugin.ModConfig.SlimesWander.Value;
            if (_mode != Mode.Out) { _mode = Mode.Out; _plan.Rest(1f); }
            if (!near) _nearSet = false;
            else if (!_nearSet)
            {
                _nearSet = true;
                if (TryPickLaunchedSpot(round, true, out var spot)) _plan.SetGoal((spot.x, spot.z), false);
            }
            return true;
        }

        /// <summary>
        /// Host only. A ground spot for a launched too-big slime. Near the ship: in the rest ring from the hull to the slime's edge.
        /// Roaming: around where it landed. Both keep out of the lane in front of the door.
        /// </summary>
        private bool TryPickLaunchedSpot(StartOfRound round, bool nearShip, out Vector3 spot)
        {
            spot = default;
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
                if (!ProbedGround.Sample(new Vector3(c.x, foot.y, c.z), 3f, out var p)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(p) || WaterSurface.TryFind(p, p.y, out _)) continue;
                if (InDoorLane(round, p, radius)) continue;
                if (useHull)
                {
                    if (IsShipBelow(round, p)) continue;
                    float hd = ShipHullBox.Distance(round, p);
                    if (hd < min || hd > max) continue;
                }
                else
                {
                    if (ship.HasValue)
                    {
                        var b = ship.Value;
                        b.Expand(new Vector3((radius + 2f) * 2f, 20f, (radius + 2f) * 2f));
                        if (b.Contains(p)) continue;
                    }
                    if (Flat(p, foot) < TooBigRoam.KeepOutMeters + radius) continue;
                }
                valid.Add((p.x, p.z));
                ground[(p.x, p.z)] = p;
            }
            bool ok = useHull
                ? LaunchSpots.Pick(pt => ShipHullBox.Distance(round, new Vector3(pt.x, foot.y, pt.z)), min, max, valid, LaunchOthers(round), radius, _rng, out var s)
                : LaunchSpots.Pick((center.x, center.z), min, max, valid, LaunchOthers(round), radius, _rng, out s);
            if (!ok) return false;
            spot = ground[(s.x, s.z)];
            return true;
        }

        // ---- Going home ----

        /// <summary>
        /// Host only. A door-size slime that is outside and returning. At the foot of the ramp it flies in when the walk map has
        /// no route, or when it makes no progress for five seconds.
        /// </summary>
        private void ReturnHopTick(StartOfRound round)
        {
            if (!LaunchEnabled || IsTooBig || _mode != Mode.Returning || InFacility || IsAway || Captured) { _nearRampSince = -1f; return; }
            if (!round.shipHasLanded || round.shipIsLeaving || IsAboard(round) || SlimeLaunch.IsLaunching(_sync)) { _nearRampSince = -1f; return; }
            if (_hopper != null && _hopper.IsHopping) return;
            var foot = RampFoot(round);
            if (Flat(transform.position, foot) > 3.5f) { _nearRampSince = -1f; return; }
            if (_nearRampSince < 0f) _nearRampSince = Time.time;
            if (ShipWalkMap.HasRoute && Time.time - _nearRampSince < 5f) return;
            _nearRampSince = -1f;
            BeginLaunch(round, InsideDoorPoint(round), false, true);
        }

        /// <summary>Host only. At the head-home time a free door-size slime outside turns for home.</summary>
        private void HeadHomeTick(StartOfRound round)
        {
            if (!LaunchEnabled || IsTooBig || InFacility || IsAway || Captured || Errand != null || _mode == Mode.Returning) return;
            if (!round.shipHasLanded || round.shipIsLeaving || IsAboard(round) || SlimeLaunch.IsLaunching(_sync)) return;
            if (Porter != null && Porter.Active) return;
            if (Scav != null && Scav.Active) return;
            if (!HeadHomeNow()) return;
            LogWhere("heading home");
            _mode = Mode.Returning;
            var d = HomePoint(round);
            _plan.SetGoal((d.x, d.z), true);
        }

        /// <summary>True when the generic wander code, not a job, must run this slime now (head-home time).</summary>
        private bool SkipJobsForHome(StartOfRound round) =>
            LaunchEnabled && !InFacility && HeadHomeNow()
            && !(Porter != null && Porter.Active) && !(Scav != null && Scav.Active);
    }
}
