using System.Collections.Generic;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Room for every placed slime, the launch at the descent start, pile separation and the rescue from under the map.
    /// </summary>
    public partial class BusinessGooAI
    {
        private float _separateAt, _underMapAt;
        private float _overlapSince = -1f;
        private int _underMapStrikes;

        internal float LaunchRadius => BodyRadius;
        internal float HopScale => _hopper != null ? _hopper.BodyScale : 1f;
        internal Vector3 RampFootWorld(StartOfRound round) => RampFoot(round);
        internal bool BodyBlockedAtRadius(Vector3 ground, float radius) => !LandingSpotClear(ground, radius, out _);
        internal bool BodyBlockedAtRadius(Vector3 ground, float radius, out string by)
        {
            bool clear = LandingSpotClear(ground, radius, out var hit);
            by = clear ? "" : BuildingProbe.Describe(hit);
            return !clear;
        }
        internal static Vector2 LaneDirOf(Vector3 localFoot, (float x, float z) hmin, (float x, float z) hmax) => LaneDir(localFoot, hmin, hmax);

        /// <summary>Discs of the slimes that stand outside, and the goals of those that fly. The slime itself and the floating, aboard and facility ones are left out.</summary>
        internal static List<(float x, float z, float r)> OutsideDiscs(StartOfRound round, BusinessGooAI? except, ICollection<BusinessGooAI>? alsoSkip = null)
        {
            var list = new List<(float x, float z, float r)>();
            foreach (var o in GooSpawner.Live.ToArray())
            {
                if (o == null || o == except || !o.IsSpawned || o.isEnemyDead || o.InFacility || o.IsAway) continue;
                if (alsoSkip != null && alsoSkip.Contains(o)) continue;
                float r = o._hopper != null ? o._hopper.Radius : SlimeBody.BaseRadius;
                if (SlimeLaunch.IsLaunching(o._sync)) { if (o._launchTo.HasValue) list.Add((o._launchTo.Value.x, o._launchTo.Value.z, r)); continue; }
                if (o.IsFloating || o.IsAboard(round)) continue;
                list.Add((o.transform.position.x, o.transform.position.z, r));
            }
            return list;
        }

        /// <summary>
        /// Host only. The nearest point to <paramref name="world"/> where this slime has room: no other slime on it, and for a
        /// slime outside, ground that is dry and clear of buildings. Returns the point itself when it is free, or when no
        /// free point is near (a spiral of 25 m).
        /// </summary>
        private Vector3 RoomFor(Vector3 world, bool aboard, LaunchSearchBudget? budget = null)
        {
            var round = StartOfRound.Instance;
            if (round == null) return world;
            float r = TargetRadius;
            if (aboard)
            {
                var discs = SlimeHopper.CollectDiscs(transform, world.y);
                if (HopTargets.IsClear((world.x, world.z), r, discs)) return world;
                return ShipClearance.FindClearSpot(world, r, TargetProbe, transform, null, 0f, out var spot) ? spot : world;
            }
            var live = OutsideDiscs(round, this);
            if (budget != null && !budget.Charge(LaunchSearchBudget.BodyClearCost)) return world;
            bool free = HopTargets.IsClear((world.x, world.z), r, live) && !(IsTooBig && LandingSpotBlockedAt(world));
            if (free) return world;
            float step = Mathf.Max(0.5f, r * 0.6f);
            foreach (var c in ClearSpots.Candidates((world.x, world.z), step, 25f, (-1e6f, -1e6f), (1e6f, 1e6f), 0f, null, 0f, step))
            {
                if (!HopTargets.IsClear(c, r, live)) continue;
                if (budget != null && !budget.Charge(LaunchSearchBudget.SampleCost + LaunchSearchBudget.RayCost + LaunchSearchBudget.BodyClearCost)) break;
                var p = new Vector3(c.x, world.y, c.z);
                if (!ProbedGround.Sample(p, 2f, out var g) || Mathf.Abs(g.y - world.y) > 1f) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(g) || WaterSurface.TryFind(g, g.y, out _)) continue;
                if (IsTooBig && (LandingSpotBlockedAt(g) || InDoorLane(round, g, r))) continue;
                return g;
            }
            return world;
        }

        /// <summary>
        /// Host only. Puts the slime at a ship-local point on every peer, at the nearest point where it has room.
        /// Facility points are used as they are.
        /// </summary>
        private void Teleport(Vector3 elevatorLocal, bool inside)
        {
            DropRiders("base teleported");
            var round = StartOfRound.Instance;
            if (!inside && IsServer && round != null && round.elevatorTransform != null)
            {
                var ship = round.elevatorTransform;
                var want = ship.TransformPoint(elevatorLocal);
                bool aboard = round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(want);
                var free = RoomFor(want, aboard);
                if ((free - want).sqrMagnitude > 0.01f)
                {
                    if (ModLog.DebugOn)
                        ModLog.Debug($"Slime placed at a free point ({Kind}): {Flat(want, free):0.0} m from the shared one.");
                    elevatorLocal = ship.InverseTransformPoint(free);
                }
            }
            if (!inside && IsServer && round != null && round.elevatorTransform != null)
                NoteMove(transform.position, round.elevatorTransform.TransformPoint(elevatorLocal), DoorCross.Teleport);
            PlaceClientRpc(elevatorLocal, inside);
        }

        // ---- The launch at the descent start ----

        /// <summary>Host only. What the landing launch knows about this slime now.</summary>
        internal LandingLaunchFacts LaunchFacts(StartOfRound round, int id) => new LandingLaunchFacts
        {
            TooBig = IsTooBig,
            Alive = IsSpawned && !isEnemyDead && _sync != null,
            Captured = IsSpawned && _sync != null && Captured,
            Away = IsAway,
            InFacility = InFacility,
            OnShip = round.elevatorTransform != null && transform.parent == round.elevatorTransform,
            AlreadyLaunched = _launchedLanding == id,
            Launching = _sync != null && SlimeLaunch.IsLaunching(_sync),
            OnRoof = IsOnRoof || LandingLaunchHost.WaitsForSpot(this),
            Hopping = _hopper != null && _hopper.IsHopping,
            Recall = ShipRecall.Active,
            PorterActive = Porter != null && Porter.Active,
            JobBusy = JobBusy,
            Floating = IsFloating || _wasFloating,
            AtDeck = AtDeck(round),
        };

        /// <summary>Host only. Decides for this slime. A leftover job is not a reason to wait: the caller ends it.</summary>
        internal LaunchGateStep LaunchGate(StartOfRound round, int id, out string reason)
        {
            if (!IsSpawned || _sync == null) { reason = "not spawned"; return LaunchGateStep.NotPresent; }
            return LandingLaunchGate.Decide(LaunchFacts(round, id), out reason, out _);
        }

        /// <summary>Host only. Missed by the plan: leaves at once, from the orbit or the deck. Returns false when it had to wait.</summary>
        internal bool LaunchLate(StartOfRound round, int id, string reason)
        {
            EndLeftoverJobs(round, "late landing launch");
            bool fromFloat = OutsideTheShip();
            var (tmin, tmax) = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip ? NearShipBandNow() : LaunchBandNow(true);
            bool got = TryFindLaunchSpot(round, tmin, tmax, true, out var spot, out bool usedFallback, out bool deferred);
            if (deferred) return false; // the frame's search budget is used up: nothing ran, the sweep asks again after its wait
            if (!got && !round.shipHasLanded)
            {
                // The result is final for this landing: the slime keeps its orbit place and the capped timed retry looks again.
                KeepOrbitWaiting(id);
                LandingLaunchHost.Wait(this);
                return false;
            }
            ChainClear(); // the orbit stops only now, when the slime really leaves it
            ShipChainHost.Forget(this);
            ModLog.Debug(LandingLaunchLines.Late(Kind.ToString(), reason));
            _launchedLanding = id;
            _wasFloating = false;
            if (!got) { LandingLaunchHost.PlaceOnRoof(round, id, this); return true; }
            BeginLaunch(round, spot, usedFallback, false, null, 0f, false, true, "landing launch", spotChecked: true);
            StartLandingFlight(fromFloat);
            return true;
        }

        private bool OutsideTheShip() => IsFloating || _wasFloating || IsOnRoof || LandingLaunchHost.WaitsForSpot(this);

        /// <summary>Host only. A too-big slime starts a landing flight: sad while it waits if it came from outside the ship, excited in the air.</summary>
        private void StartLandingFlight(bool fromFloat)
        {
            if (!IsTooBig) return;
            _flight = TooBigAbility.LandingFlight.Waiting;
            _flightFromFloat = fromFloat;
            UpdateFace();
        }

        /// <summary>Host only. Leaves the orbit or the deck and flies to its landing spot, after <paramref name="delay"/> seconds.</summary>
        internal void LaunchFromDescent(StartOfRound round, int id, Vector3 spot, bool fallback, float delay)
        {
            bool fromFloat = OutsideTheShip();
            ChainClear(); // the orbit stops in this very frame, before the launch takes the slime off the ship
            ShipChainHost.Forget(this); // a release that is still running must not put the launched slime on a shell again
            _launchedLanding = id;
            _wasFloating = false;
            BeginLaunch(round, spot, fallback, false, null, delay, false, true, "landing launch", spotChecked: true);
            StartLandingFlight(fromFloat);
        }

        /// <summary>Host only. Found no landing spot: floats on a flat, slow ring above the roof until take-off.</summary>
        internal void WaitAboveRoof(StartOfRound round, int id, ShellOrbit o)
        {
            _launchedLanding = id;
            _wasFloating = false;
            var centre = OrbitFloatHost.Centre(round);
            var from = transform.localPosition;
            float now = (float)NetworkManager.Singleton.ServerTime.Time;
            SetShellOrbit(o, from, DriftYaw(round, from, centre), 0f, now);
        }

        /// <summary>Host only. Down on the dock or the deck: not floating, not above the roof, not in the wait set, on ground or on the ship.</summary>
        internal bool Grounded(StartOfRound round) =>
            !IsFloating && !IsOnRoof && !LandingLaunchHost.WaitsForSpot(this) && (IsAboard(round) || ProbedGround.Sample(transform.position, 1.5f, out _));

        /// <summary>Host only. Found no spot in the descent: stays in its orbit place and tumble. The landing launch retries for it.</summary>
        internal void KeepOrbitWaiting(int id)
        {
            _launchedLanding = id;
            _wasFloating = false;
        }

        /// <summary>Host only. Ends the wait above the roof: take-off (the chain takes the slime) or a new day in orbit.</summary>
        internal void EndRoofWait(StartOfRound round)
        {
            if (IsOnRoof) ClearOrbitSlot(round, false, false);
        }

        /// <summary>Host only. No ground to land on: the slime stops floating and glides to the deck.</summary>
        internal void ComeDownToDeck(StartOfRound round)
        {
            ShipChainHost.Forget(this);
            _launchedLanding = SlimeLaunch.LandingId;
            ClearOrbitSlot(round, false, true);
        }

        /// <summary>Host only. Leaves the wait above the roof and flies to a spot found by a retry.</summary>
        internal void LaunchFromRoof(StartOfRound round, Vector3 spot)
        {
            bool fromFloat = OutsideTheShip();
            if (IsOnRoof) EndRoofWait(round); else ChainClear(); // a slime in its orbit leaves it as the first plan's slimes do
            ShipChainHost.Forget(this);
            _wasFloating = false;
            BeginLaunch(round, spot, false, false, null, 0f, false, true, "landing launch", spotChecked: true);
            StartLandingFlight(fromFloat);
        }

        // ---- Piles ----

        /// <summary>Host only. Every second, a slime outside that overlaps another hops directly away from it.</summary>
        private void SeparateTick(StartOfRound round)
        {
            if (Time.time < _separateAt) return;
            _separateAt = Time.time + 1f;
            if (!LaunchEnabled || isEnemyDead || Captured || HasStackRiders || IsAway || InFacility || IsFloating || InChain || _hopper == null) { _overlapSince = -1f; return; }
            if (!round.shipHasLanded || round.shipIsLeaving || round.inShipPhase || IsAboard(round) || SlimeLaunch.IsLaunching(_sync)) { _overlapSince = -1f; return; }
            bool holding = HoldsRescueSpot;
            bool busy = (Porter != null && Porter.Active) || JobBusy;
            var pos = transform.position;
            float r = TargetRadius;
            var overlapping = new List<(float x, float z)>();
            bool yield = false;
            foreach (var o in GooSpawner.Live.ToArray())
            {
                if (o == null || o == this || !o.IsSpawned || o.isEnemyDead || o.InFacility || o.IsAway || o.Captured || o.IsFloating) continue;
                if (SlimeLaunch.IsLaunching(o._sync) || (o._hopper != null && o._hopper.IsHopping)) continue;
                if (Mathf.Abs(o.transform.position.y - pos.y) > 3f) continue;
                float d = Flat(o.transform.position, pos);
                if (d >= r + o.TargetRadius - Separation.Tolerance) continue;
                bool rescuing = o.HoldsRescueSpot;
                if (busy && !rescuing) continue;
                overlapping.Add((o.transform.position.x, o.transform.position.z));
                if (Separation.ShouldYield(NetworkObjectId, o.NetworkObjectId, d, r, o.TargetRadius, rescuing, holding)) yield = true;
            }
            if (overlapping.Count == 0) { _overlapSince = -1f; return; }
            if (_overlapSince < 0f) _overlapSince = Time.time;
            if (!yield) return;
            if (_hopper.IsHopping) return;
            float head = Separation.AwayHeading((pos.x, pos.z), overlapping, NetworkObjectId);
            float hop = Mathf.Max(2f * r + 1f, 2f);
            foreach (float off in new[] { 0f, 0.785f, -0.785f, 1.571f, -1.571f })
            {
                var goal = pos + new Vector3(Mathf.Sin(head + off), 0f, Mathf.Cos(head + off)) * hop;
                if (_hopper.TryHopToward(goal, new HopRules { Outside = true, KeepOutOfRoom = true, BuildingClearance = IsTooBig ? Mathf.Max(0.01f, BuildingProbe.Clearance) : 0f }))
                {
                    _plan.Rest(1f);
                    return;
                }
            }
            if (Time.time - _overlapSince < 8f) return;
            var free = RoomFor(pos, false);
            if (Flat(free, pos) < 0.3f) return;
            ModLog.Debug($"Slimes overlapped for {Time.time - _overlapSince:0} s ({Kind}): moved {Flat(free, pos):0.0} m to a free point.");
            _overlapSince = Time.time;
            _stuck.Reset();
            MoveTo(free, "pile separation");
        }

        // ---- Under the map ----

        /// <summary>Host only. A slime outside that is below the world goes back to the nearest valid ground. Checked every 3 s.</summary>
        private void UnderMapTick(StartOfRound round)
        {
            if (Time.time < _underMapAt) return;
            _underMapAt = Time.time + 3f;
            if (!LaunchEnabled || isEnemyDead || Captured || IsAway || InFacility || IsFloating || InChain || round.elevatorTransform == null) return;
            if (!round.shipHasLanded || round.shipIsLeaving || SlimeLaunch.IsLaunching(_sync) || (_hopper != null && _hopper.IsHopping)) return;
            if (IsAboard(round) || AtDeck(round)) { _underMapStrikes = 0; return; }
            var pos = transform.position;
            float shipY = LandedShipPose.HasPose ? LandedShipPose.Position.y : round.elevatorTransform.position.y;
            float killY = shipY - UnderMap.KillDepth;
            bool below = Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, 6f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            bool above = Physics.Raycast(pos + Vector3.up * 1f, Vector3.up, 300f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            bool deep = pos.y < killY;
            if (!UnderMap.Is(pos.y, killY, below, above)) { _underMapStrikes = 0; return; }
            if (!deep && ++_underMapStrikes < 2) return; // the ray rule needs two checks in a row, so a hop over a gap does not count
            _underMapStrikes = 0;
            var at = new Vector3(pos.x, shipY, pos.z);
            Vector3 ground;
            if (!ProbedGround.Sample(at, 40f, out ground))
            {
                var foot = ShipGroundPoint(round);
                if (!ProbedGround.Sample(foot, 20f, out ground)) ground = foot;
            }
            var free = RoomFor(ground, false);
            ModLog.DebugEvery($"Slime under the map: {Kind} at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}), moved to ({free.x:0.0}, {free.y:0.0}, {free.z:0.0}).");
            _stuck.Reset();
            _launchAnchor = null;
            _hopper?.CancelForCapture();
            Teleport(round.elevatorTransform.InverseTransformPoint(free), false);
        }
    }
}
