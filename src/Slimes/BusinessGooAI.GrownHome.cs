using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A door-size slime that grows inside the facility walks to the nearest entrance on the indoor nav mesh,
    /// leaves by it, and goes home outdoors. The decisions are in <see cref="GrownHome"/>.
    /// This part reads the game and moves the slime.
    /// </summary>
    public partial class BusinessGooAI
    {
        private sealed class GrownHomeState
        {
            public bool Active;
            public string? ReturnReason;
            /// <summary>The slime left by the door. The normal walk or flight home runs the rest.</summary>
            public bool Outdoor;
            public int Door = -1;
            public Vector3? Waypoint;
            public int WaypointsTried;
            public bool UsedOther;
            public bool StallDue;
            public float Since;
            public float NextDist;
            public float Dist = 1e9f;
            public Vector3 StallSpot;
            public readonly ProgressWatch Watch = new ProgressWatch();
        }

        private GrownHomeState _gh = new GrownHomeState();

        /// <summary>Every entrance of the level: id, inside point and outside point. Filled by <see cref="RefreshDoors"/>.</summary>
        private static readonly List<(int id, Vector3 inside, Vector3 outside)> _entrances = new List<(int, Vector3, Vector3)>();

        private bool GrownHomeInside => _gh.Active && !_gh.Outdoor;

        /// <summary>Host only. A door-size slime that grew inside the facility starts its trip out.</summary>
        private void BeginGrownHome(StartOfRound round) => BeginIndoorHome(round, null);

        private void BeginIndoorHome(StartOfRound round, string? reason, int preferDoor = -1)
        {
            if (!IsServer || IsTooBig) return;
            if (GrownHomeInside) return;
            _diDoorIn = _diDoorOut = null;
            _gh = new GrownHomeState { Active = true, Since = Time.time, ReturnReason = reason };
            _mode = Mode.Inside;
            _goal3 = null;
            _ladderGoal = transform.position;
            _gh.Watch.Seed(Time.time, 1e9f);
            ClearTripHold(false);
            RefreshDoors(round, true);
            PickGrownDoor(-1, preferDoor);
            _plan.Rest(0.1f);
        }

        private bool TryEntrance(int id, out (int id, Vector3 inside, Vector3 outside) e)
        {
            foreach (var x in _entrances) if (x.id == id) { e = x; return true; }
            e = default;
            return false;
        }

        /// <summary>Picks the nearest entrance by nav length (not <paramref name="exclude"/>), logs it when it is the first pick.</summary>
        private bool PickGrownDoor(int exclude, int prefer = -1)
        {
            if (_entrances.Count == 0) return false;
            var pos = transform.position;
            var list = new List<EntranceOption>();
            foreach (var e in _entrances)
            {
                float? nav = RouteLength(pos, e.inside, out float len) ? len : (float?)null;
                list.Add(new EntranceOption(e.id, nav, Flat(pos, e.inside)));
            }
            int id = prefer >= 0 && TryEntrance(prefer, out _) ? prefer : GrownHome.PickNearest(list, exclude);
            if (id < 0) return false;
            bool first = exclude < 0;
            _gh.Door = id;
            _gh.Waypoint = null;
            _gh.WaypointsTried = 0;
            _gh.NextDist = 0f;
            _gh.Dist = DoorDistance(pos);
            _gh.Watch.Seed(Time.time, _gh.Dist);
            if (first) ModLog.Debug(_gh.ReturnReason == null
                ? GrownHome.GoingHomeLine(Kind.ToString(), GrownHome.Label(id))
                : $"Slime inside, going home ({Kind}): via {GrownHome.Label(id)} ({_gh.ReturnReason})");
            return true;
        }

        private float DoorDistance(Vector3 pos)
        {
            if (!TryEntrance(_gh.Door, out var e)) return 1e9f;
            return RouteLength(pos, e.inside, out float len) ? len : Flat(pos, e.inside) + 20f;
        }

        private float NearestInsideDoor(Vector3 pos, out int id)
        {
            id = -1;
            float best = float.PositiveInfinity;
            foreach (var e in _entrances)
            {
                float d = Flat(pos, e.inside);
                if (d < best) { best = d; id = e.id; }
            }
            return best;
        }

        /// <summary>Host only. Called once a tick. Returns true while the inside leg owns the tick.</summary>
        private bool GrownHomeTick(StartOfRound round, float tripMonster, float tripTurn)
        {
            if (!_gh.Active) return false;
            if (IsTooBig || (IsAboard(round) && !InFacility)) { _gh = new GrownHomeState(); return false; }
            if (_gh.Outdoor)
            {
                if (InFacility) { _gh = new GrownHomeState(); return false; }
                // After a flee or a hold the slime is idle outdoors. It still goes home, with no job on the way.
                if (_mode != Mode.Returning && _fleeUntil <= 0f && !_hold.Active)
                {
                    _mode = Mode.Returning;
                    var h = HomeGoal(round);
                    _plan.SetGoal((h.x, h.z), true);
                }
                return false;
            }
            if (!InFacility)
            {
                if (Time.time - _gh.Since > 2f) _gh = new GrownHomeState(); // something else moved it out
                return false;
            }
            var pos = transform.position;
            if (_gh.Door < 0 && !PickGrownDoor(-1)) { RefreshDoors(round, true); PickGrownDoor(-1); }
            if (!TryEntrance(_gh.Door, out var door))
            {
                // No entrance is known. Only the last resort can help, after the wait.
                if (Time.time - _gh.Since >= GrownHome.TeleportSeconds) GrownHomeTeleport("no entrance known", 0f);
                return true;
            }
            if (Time.time >= _gh.NextDist)
            {
                _gh.NextDist = Time.time + 1f;
                _gh.Dist = DoorDistance(pos);
                _gh.Watch.Note(Time.time, _gh.Dist);
            }
            if (!_hold.Active && !_holdGaveUp && tripMonster < tripTurn) return HoldTrip(round, door.inside);

            float nearest = NearestInsideDoor(pos, out int nearestId);
            bool stall = _gh.StallDue;
            _gh.StallDue = false;
            bool climb = false;
            if (stall) climb = FindRouteClimb(pos, door.inside, false, out _);
            var step = GrownHome.Decide(new GrownHomeInput
            {
                DistanceToDoor = Flat(pos, door.inside) <= GrownHome.ArriveMeters ? 0f : _gh.Dist,
                NearestInsideDoorMeters = nearest,
                StallDue = stall,
                RealClimb = climb,
                WaypointsTried = _gh.WaypointsTried,
                OtherDoorAvailable = _entrances.Count > 1,
                OnOtherDoor = _gh.UsedOther,
                NoProgressSeconds = _gh.Watch.NoProgressSeconds(Time.time),
            });
            string via = GrownHome.Label(_gh.Door);
            if (stall) ModLog.Debug(GrownHome.StallLine(Kind.ToString(), step, via));
            switch (step)
            {
                case GrownHomeStep.Exit:
                {
                    int use = Flat(pos, door.inside) <= GrownHome.ArriveMeters ? _gh.Door : nearestId;
                    if (TryEntrance(use, out var by)) { GrownHomeExit(round, by); return true; }
                    break;
                }
                case GrownHomeStep.Teleport:
                    if (_gh.ReturnReason == null) GrownHomeTeleport("no way past a refused hop", Flat(pos, door.inside));
                    else
                    {
                        _gh.Watch.Seed(Time.time, _gh.Dist);
                        IndoorStalled(round);
                    }
                    return true;
                case GrownHomeStep.Climb:
                    if (TryLadderJump(round, pos, door.inside, false)) return true;
                    GrownHomeWaypoint(pos, door.inside);
                    break;
                case GrownHomeStep.Waypoint:
                    GrownHomeWaypoint(pos, door.inside);
                    break;
                case GrownHomeStep.OtherDoor:
                    _gh.UsedOther = true;
                    if (PickGrownDoor(_gh.Door)) TryEntrance(_gh.Door, out door);
                    break;
            }
            // Keep the goal on the waypoint or the door. A flee, a hold or a waypoint arrival sends it elsewhere.
            if (_gh.Waypoint.HasValue && Flat(pos, _gh.Waypoint.Value) < 2.5f) _gh.Waypoint = null;
            var target = _gh.Waypoint ?? door.inside;
            if (_mode != Mode.Inside) _mode = Mode.Inside;
            if (_fleeUntil <= 0f && !_hold.Active && (Mathf.Abs(_plan.Goal.x - target.x) > 1f || Mathf.Abs(_plan.Goal.z - target.z) > 1f))
                SetGoal3(target, false);
            return true;
        }

        /// <summary>Host only. A stalled hop on the inside leg asks for another route.</summary>
        private void GrownHomeStalled(Vector3 pos)
        {
            if (InFacility && IndoorStalled(StartOfRound.Instance)) return;
            _gh.StallDue = true;
            _gh.StallSpot = pos;
            _ladderStall.Reset();
            _ladderTries.Reset();
            _plan.Rest(0.1f);
        }

        private int _indoorFailures;
        private float _lastIndoorMove = float.NegativeInfinity;

        // Count whole failed routes, not individual hop candidates or frames in a backoff.
        private bool IndoorStalled(StartOfRound round, bool force = false)
        {
            if (!IndoorLastResort.Due(++_indoorFailures, Time.time, _lastIndoorMove) && !force) return false;
            if (!LastResortAllowed(round)) return true;
            var pos = transform.position;
            var corners = NavCorners3(pos, _ladderGoal, out _);
            Vector3? target = null;
            string via = "route point";
            if (ShaftExitFor(pos, _ladderGoal, out string shaftLevel) is Vector3 shaftSpot)
            {
                // The goal is on the other shaft level: never a door on this level. The free spot beside the far landing.
                target = shaftSpot;
                via = "shaft exit (" + shaftLevel + ")";
            }
            if (!target.HasValue && corners != null)
            {
                foreach (var corner in corners)
                {
                    if (!NavMesh.SamplePosition(corner, out var hit, 1.5f, NavMesh.AllAreas)) continue;
                    if (!IndoorLastResort.CanUseCorner(Vector3.Distance(pos, hit.position), GooSpawner.InFacilityAt(hit.position))) continue;
                    target = hit.position;
                    break;
                }
            }
            if (!target.HasValue)
            {
                RefreshDoors(round, true);
                target = TripInDoor();
                int id = target.HasValue && target == _fireIn && _hasFire ? _fireId : 0;
                if (!target.HasValue && NearestInsideDoor(pos, out id) < float.MaxValue && TryEntrance(id, out var door))
                    target = door.inside;
                if (!target.HasValue) return false;
                // A door on another level than the goal is no route: only a door with a way to the goal counts.
                if (MineShaft.TryGet(out _) && !RouteLength(target.Value, _ladderGoal, out _)) return false;
                via = GrownHome.Label(id);
            }
            ModLog.Debug(IndoorLastResort.Line(Kind.ToString(), via, target.Value.ToString("F1"), _indoorFailures));
            _lastIndoorMove = Time.time;
            _indoorFailures = 0;
            _ladderStall.Reset();
            _ladderTries.Reset();
            _stallBackoffUntil = 0f;
            _gh.Waypoint = null;
            Teleport(round.elevatorTransform.InverseTransformPoint(target.Value), true);
            return true;
        }

        private void GrownHomeWaypoint(Vector3 pos, Vector3 door)
        {
            _gh.WaypointsTried++;
            _gh.Waypoint = null;
            var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (nodes == null || nodes.Length == 0) return;
            float far = -1f;
            for (int i = 0; i < 16; i++)
            {
                var n = nodes[_rng.Next(nodes.Length)];
                if (n == null) continue;
                var p = n.transform.position;
                float d = Flat(pos, p);
                if (d < 4f || d > 15f || !NavLength(p, door, out _)) continue;
                float away = Flat(_gh.StallSpot == default ? pos : _gh.StallSpot, p);
                if (away > far) { far = away; _gh.Waypoint = p; }
            }
        }

        private void GrownHomeExit(StartOfRound round, (int id, Vector3 inside, Vector3 outside) by)
        {
            LogWhere($"grown inside, leaving by the {GrownHome.Label(by.id)}");
            ClearTripHold(false);
            _launchAnchor = null;
            Teleport(round.elevatorTransform.InverseTransformPoint(by.outside), false);
            _gh.Outdoor = true;
            _gh.Waypoint = null;
            _mode = Mode.Returning;
            _plan.Rest(1f);
        }

        private void GrownHomeTeleport(string why, float meters)
        {
            string via = _gh.Door >= 0 ? GrownHome.Label(_gh.Door) : "entrance";
            float secs = Mathf.Max(GrownHome.TeleportSeconds, _gh.Watch.NoProgressSeconds(Time.time));
            string line = GrownHome.TeleportLine(Kind.ToString(), secs, why, meters, via);
            ModLog.Debug(line);
            _gh = new GrownHomeState();
            TeleportToShipIfOutside("grown inside: " + why);
        }
    }
}
