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
        }

        /// <summary>Restarts only the progress clock, as after a new goal.</summary>
        public void ResetProgress() => _progress.Reset();

        private static bool Route(Vector3 from, Vector3 to)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            return UnityEngine.AI.NavMesh.CalculatePath(from, to, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
        }

        /// <summary>
        /// Stuck rule for a load on the way to the ship. True when it used this tick.
        /// <paramref name="spitHere"/> and <paramref name="lastResort"/> end the trip as delivered. <paramref name="setGoal"/> sends the slime on.
        /// </summary>
        /// <summary>Ticks the progress clock toward a goal. Returns the seconds without progress.</summary>
        public float Watch(Vector3 here, Vector3 goal, bool paused) => Quiet = _progress.Tick(Time.time, Flat(here, goal), paused || _goo.Hopping);

        public bool Step(StartOfRound round, Vector3 here, Vector3 home, bool paused, Action<Vector3> setGoal, Action spitHere, Action lastResort)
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
                    lastResort();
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
            return ShipExit.TryOutsideWorld(round, out var outside) ? outside : (Vector3?)null;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
