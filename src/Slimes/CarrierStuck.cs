using System;
using UnityEngine;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The game side of the stuck rule for a slime that carries a load to the ship (Porter, Forager, Scavenger).
    /// The rule is <see cref="PorterStuck.Decide"/>. This class owns the progress watch and the other-approach state.
    /// </summary>
    internal sealed class CarrierStuck
    {
        private readonly BusinessGooAI _goo;
        private readonly Action<string> _log;
        private readonly CargoProgressWatch _progress = new CargoProgressWatch();
        private readonly RefusalWatch _refusals = new RefusalWatch();
        private bool _triedOther;
        private int _movesUsed;
        private float _routeAt = -99f;
        private bool _standRoute = true, _otherRoute = true;

        /// <summary>The goal of the other approach, once it was chosen.</summary>
        public Vector3? OtherGoal { get; private set; }

        /// <summary>Seconds without progress at the last <see cref="Step"/>.</summary>
        public float Quiet { get; private set; }

        public CarrierStuck(BusinessGooAI goo, Action<string> log) { _goo = goo; _log = log; }

        public void Reset()
        {
            _progress.Reset();
            _triedOther = false;
            _movesUsed = 0;
            OtherGoal = null;
            _routeAt = -99f;
            _refusals.Reset();
        }

        /// <summary>Logs the start of the trip home: how many things and how far the route is.</summary>
        public void HeadingHome(int count, Vector3 here, Vector3 home, string one, string many)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            float len = Flat(here, home);
            if (UnityEngine.AI.NavMesh.CalculatePath(here, home, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
            {
                len = 0f;
                for (int k = 1; k < path.corners.Length; k++) len += Vector3.Distance(path.corners[k - 1], path.corners[k]);
            }
            _log($"heading home with {count} {(count == 1 ? one : many)}, route {len:0} m.");
        }

        /// <summary>Logs a hop refusal that lasts over 5 s, with its reason and place. Once per reason.</summary>
        public void LogRefusal(Vector3 pos)
        {
            _goo.HopRefusalNow(out string refusal, out string blocker);
            if (_refusals.Tick(Time.time, refusal.Length == 0 ? null : refusal + blocker, out float secs))
                _log($"refused by {refusal}{(blocker.Length > 0 ? " (" + blocker + ")" : "")} for {secs:0} s at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}).");
        }

        private static bool Route(Vector3 from, Vector3 to)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            return UnityEngine.AI.NavMesh.CalculatePath(from, to, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
        }

        /// <summary>
        /// Stuck rule for a load on the way to the ship. True when it used this tick.
        /// <paramref name="spitHere"/> and <paramref name="throwOutside"/> start the throw from where the slime stands. The trip ends as delivered. <paramref name="setGoal"/> sends the slime on.
        /// </summary>
        /// <summary>Ticks the progress clock toward a goal. Returns the seconds without progress.</summary>
        public float Watch(Vector3 here, Vector3 goal, bool paused) => Quiet = _progress.Tick(Time.time, Flat(here, goal), paused || _goo.Hopping);

        public bool Step(StartOfRound round, Vector3 here, Vector3 home, bool paused, Action<Vector3> setGoal, Action spitHere, Action throwOutside)
        {
            var goal = OtherGoal ?? home;
            float quiet = Watch(here, goal, paused);
            bool tooBig = _goo.IsTooBig;
            bool hasDoor = CargoDoor.TryGet(_goo, round, out var door);
            float doorM = hasDoor ? Flat(here, door.Threshold) : float.MaxValue;
            if (Time.time - _routeAt >= 3f)
            {
                _routeAt = Time.time;
                _standRoute = Route(here, home);
                var other = _triedOther ? null : OtherApproach(round);
                _otherRoute = other.HasValue && Route(here, other.Value);
            }
            var step = PorterStuck.Decide(new PorterStuck.Input
            {
                NoProgressSeconds = quiet, Carrying = true, TooBig = tooBig, TriedOther = _triedOther,
                OtherRoute = _otherRoute, StandRoute = _standRoute, DoorMeters = doorM, MovesUsed = _movesUsed,
            });
            if (step == PorterStuckStep.None) return false;
            _goo.HopRefusalNow(out string refusal, out string obj);
            string why = "stuck" + PorterRules.StuckWhy(refusal, obj);
            switch (step)
            {
                case PorterStuckStep.OtherApproach:
                    _triedOther = true;
                    OtherGoal = OtherApproach(round);
                    _progress.Reset();
                    _log($"stuck {quiet:0} s at ({here.x:0.0}, {here.y:0.0}, {here.z:0.0}) with cargo ({why}); tries {(OtherGoal.HasValue ? "the other side of the door" : "again")}.");
                    if (OtherGoal.HasValue) setGoal(OtherGoal.Value);
                    return OtherGoal.HasValue;
                case PorterStuckStep.SpitHere:
                    _log(PorterStuck.SpitHereLine(doorM));
                    spitHere();
                    return true;
                case PorterStuckStep.MoveCloser:
                    _movesUsed++;
                    _progress.Reset();
                    bool hopped = _goo.PorterHopToward(home);
                    _log($"stuck {quiet:0} s with cargo, {doorM:0} m from the door ({why}); moves closer ({(hopped ? "hop" : "no hop possible")}, move {_movesUsed} of {PorterStuck.MoveCap}).");
                    return hopped;
                default:
                    throwOutside();
                    return true;
            }
        }

        /// <summary>The mirrored stand point on the other side of the door lane. Null when there is none.</summary>
        public Vector3? OtherApproach(StartOfRound round)
        {
            if (_goo.IsTooBig && CargoDoor.TryGet(_goo, round, out var door))
            {
                float r = EquipmentDrop.BodyRadius(_goo);
                float side = Vector3.Dot(_goo.transform.position - door.Threshold, door.Lateral) >= 0f ? -1f : 1f;
                var p = door.Threshold + door.Outward * (r + 1f) + door.Lateral * side * (door.HalfWidth + r);
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) return hit.position;
                return null;
            }
            // A door-size slime tries the foot of the way in on the ground. The point outside the door is on the ramp, which is aboard.
            if (ShipWalkMap.Ready) return ShipWalkMap.GroundEnd;
            return ShipExit.TryOutsideWorld(round, out var outside) ? outside : (Vector3?)null;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
