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
    /// Slimes leave the ship by flight, not by walk route. Too-big slimes fly off when the descent begins. Door-size slimes
    /// with a job away from the ship fly when the door opens. At the head-home time every slime outside comes back.
    /// The host decides. Every peer plays the same arc (see SlimeLaunch).
    /// </summary>
    public partial class BusinessGooAI
    {
        private int _launchedLanding;
        private int _poppedDoor;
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

        /// <summary>Host only. Called every frame before the ship-moving gate. Starts a launch when one is due.</summary>
        private void LaunchTick(StartOfRound round)
        {
            if (!LaunchEnabled || Captured || IsAway || InFacility || isEnemyDead || Errand != null || _sync == null || IsFloating) return;
            if (round.elevatorTransform == null || round.inShipPhase || round.shipIsLeaving || ShipRecall.Active) return;
            if (transform.parent != round.elevatorTransform || (_hopper != null && _hopper.IsHopping)) return;
            if (Porter != null && Porter.Active) return;
            if (Scav != null && Scav.Active) return;
            if (IsTooBig)
            {
                int id = SlimeLaunch.LandingId;
                if (id == 0 && round.shipHasLanded) id = -1; // joined after the descent: launch once now
                if (id == 0 || _launchedLanding == id) return;
                if (!AtDeck(round) && !_wasFloating) { _launchedLanding = id; return; }
                var spot = FindLaunchSpot(round, LandingCenter(round), TooBigMinRing, GoodForBusinessPlugin.ModConfig.TooBigLandingMeters.Value, true, out bool found);
                if (!found && !round.shipHasLanded) return; // the moon may still be loading: try again, or fall back at landing end
                _launchedLanding = id;
                _wasFloating = false;
                BeginLaunch(round, spot, !found, false);
                return;
            }
            if (!round.shipHasLanded || round.hangarDoorsClosed) return;
            int door = SlimeLaunch.DoorOpenId;
            if (door == 0 && SlimeLaunch.LandingId == 0) door = -1;
            if (door == 0 || _poppedDoor == door) return;
            _poppedDoor = door;
            if (!IsAboard(round) || LaunchRules.DoorSizePlan(Kind, OnCompany(round)) == DoorPlan.StayAboard) return;
            var outDoor = RampFoot(round);
            var pop = FindLaunchSpot(round, outDoor, 3f, 6f, false, out bool ok);
            BeginLaunch(round, pop, !ok, false);
        }

        private const float TooBigMinRing = 8f;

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

        /// <summary>
        /// A walkable ground point in the ring around the centre: on the nav mesh, not water, not blocked, not in the ship,
        /// and joined to the ship's ground point. With none, the point beside the ship's outside door (found is false).
        /// </summary>
        private Vector3 FindLaunchSpot(StartOfRound round, Vector3 center, float minR, float maxR, bool keepOffShip, out bool found)
        {
            found = false;
            float radius = BodyRadius;
            var cand = new List<(float x, float z)>(LaunchSpots.RingPoints((center.x, center.z), minR, maxR, 16, 4));
            if (ShipWalkMap.Ready && ShipWalkMap.HasRoute) cand.Add((ShipWalkMap.GroundEnd.x, ShipWalkMap.GroundEnd.z));
            var ground = new Dictionary<(float, float), Vector3>();
            var valid = new List<(float x, float z)>();
            Bounds? ship = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : (Bounds?)null;
            foreach (var c in cand)
            {
                if (!NavMesh.SamplePosition(new Vector3(c.x, center.y, c.z), out var hit, 6f, NavMesh.AllAreas)) continue;
                var p = hit.position;
                if (GoodForBusinessAPI.IsWanderBlocked(p)) continue;
                if (WaterSurface.TryFind(p, p.y, out _)) continue;
                if (keepOffShip && ship.HasValue)
                {
                    var b = ship.Value;
                    b.Expand(new Vector3((radius + 2f) * 2f, 20f, (radius + 2f) * 2f));
                    if (b.Contains(p)) continue;
                }
                ground[(c.x, c.z)] = p;
                valid.Add((p.x, p.z));
                ground[(p.x, p.z)] = p;
            }
            var others = LaunchOthers(round);
            Vector3 origin = ShipGroundPoint(round);
            bool haveOrigin = NavMesh.SamplePosition(origin, out var o, 6f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            for (int tries = 0; tries < 8 && valid.Count > 0; tries++)
            {
                if (!LaunchSpots.Pick((center.x, center.z), minR, maxR, valid, others, radius, _rng, out var spot)) break;
                valid.Remove(spot);
                var gp = ground[(spot.x, spot.z)];
                if (haveOrigin && keepOffShip
                    && !(NavMesh.CalculatePath(o.position, gp, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)) continue;
                found = true;
                return gp;
            }
            // Nothing fits: land beside the outside door.
            var door = RampFoot(round);
            return NavMesh.SamplePosition(door, out var dh, 4f, NavMesh.AllAreas) ? dh.position : door;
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
                    GoodForBusinessPlugin.Log.LogInfo(
                        $"[GoodForBusiness] Slime launched from the ship ({(inward ? "home" : IsTooBig ? "too big" : "door")}, {Kind}): to ({to.x:0.0}, {to.z:0.0}), {away:0.0} m from the landing spot{(fallback ? ", fallback" : "")}");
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

        /// <summary>Host only. A ground spot for a launched too-big slime: near the ship, or around where it landed.</summary>
        private bool TryPickLaunchedSpot(StartOfRound round, bool nearShip, out Vector3 spot)
        {
            spot = default;
            var foot = RampFoot(round);
            Vector3 center = nearShip || !_launchAnchor.HasValue ? foot : _launchAnchor.Value;
            float min = nearShip ? 6f : 3f;
            float max = nearShip ? 12f : Mathf.Max(min + 1f, RoamRange(round));
            float radius = BodyRadius;
            var cand = LaunchSpots.RingPoints((center.x, center.z), min, max, 12, 3);
            var valid = new List<(float x, float z)>();
            var ground = new Dictionary<(float, float), Vector3>();
            Bounds? ship = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : (Bounds?)null;
            foreach (var c in cand)
            {
                if (!NavMesh.SamplePosition(new Vector3(c.x, foot.y, c.z), out var hit, 3f, NavMesh.AllAreas)) continue;
                var p = hit.position;
                if (GoodForBusinessAPI.IsWanderBlocked(p) || WaterSurface.TryFind(p, p.y, out _)) continue;
                if (ship.HasValue)
                {
                    var b = ship.Value;
                    b.Expand(new Vector3((radius + 2f) * 2f, 20f, (radius + 2f) * 2f));
                    if (b.Contains(p)) continue;
                }
                if (Flat(p, foot) < TooBigRoam.KeepOutMeters + radius) continue;
                valid.Add((p.x, p.z));
                ground[(p.x, p.z)] = p;
            }
            if (!LaunchSpots.Pick((center.x, center.z), min, max, valid, LaunchOthers(round), radius, _rng, out var s)) return false;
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
