using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Decides whether a slime is on the ship. The ship may be wider or have a second floor.</summary>
    public static class ShipPresence
    {
        /// <summary>Aboard when inside the room bounds, or when the floor under it belongs to the ship.</summary>
        public static bool IsAboard(bool inRoomBounds, bool floorIsShipCollider) => inRoomBounds || floorIsShipCollider;
    }

    /// <summary>Choosing where a grown slime goes and which point it hops to next. Pure logic.</summary>
    public static class SlimeTravel
    {
        public const float ArriveRadius = 0.6f;
        public const int MaxFailedHops = 3;

        /// <summary>
        /// A spot inside the ship box on the floor plane. It keeps away from the door and is at least minDist
        /// from the slime. Returns false when ten tries find nothing.
        /// </summary>
        public static bool PickShipSpot(
            (float x, float z) from, (float x, float z) boundsMin, (float x, float z) boundsMax,
            float margin, float minDist, (float x, float z)? door, float doorKeepOut, Random rng,
            out (float x, float z) spot)
        {
            spot = default;
            float w = boundsMax.x - boundsMin.x - 2f * margin;
            float d = boundsMax.z - boundsMin.z - 2f * margin;
            if (w <= 0f || d <= 0f) return false;
            for (int i = 0; i < 10; i++)
            {
                var c = (x: boundsMin.x + margin + (float)rng.NextDouble() * w,
                         z: boundsMin.z + margin + (float)rng.NextDouble() * d);
                float dx = c.x - from.x, dz = c.z - from.z;
                if (dx * dx + dz * dz < minDist * minDist) continue;
                if (door.HasValue && !HopTargets.OutsideKeepOut(c, door.Value, doorKeepOut)) continue;
                spot = c;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The point to hop toward along a path. It stops at the first corner when that is within maxHop,
        /// so a hop never cuts a corner. Returns false when the path has nothing left to walk.
        /// </summary>
        public static bool NextHopPoint(
            (float x, float z) from, IReadOnlyList<(float x, float z)> corners, float maxHop, out (float x, float z) point)
        {
            point = from;
            if (corners == null) return false;
            foreach (var c in corners)
            {
                float dx = c.x - from.x, dz = c.z - from.z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < 0.05f) continue;
                point = d <= maxHop ? c : (from.x + dx / d * maxHop, from.z + dz / d * maxHop);
                return true;
            }
            return false;
        }

        [ThreadStatic] private static List<(float x, float y, float z)>? _hopPts;

        /// <summary>
        /// The point to hop toward along a path with heights: the point maxHop of path length ahead, or the end of the path.
        /// It stops early at a sharp turn once a minimum hop is covered, so a hop does not cut a doorway corner.
        /// A first corner that lies behind the slime is skipped. The point keeps a height from the path, so stairs climb.
        /// </summary>
        public static bool NextHopPoint3(
            (float x, float y, float z) from, IReadOnlyList<(float x, float y, float z)> corners, float maxHop,
            out (float x, float y, float z) point)
        {
            point = from;
            if (corners == null || corners.Count == 0) return false;
            // One reused buffer per thread: a hop decision allocates nothing.
            var pts = _hopPts ??= new List<(float x, float y, float z)>();
            pts.Clear();
            pts.Add(from);
            int first = 0;
            if (corners.Count >= 2 && Flat(from, corners[0]) < maxHop)
            {
                var c0 = corners[0]; var c1 = corners[1];
                if ((c0.x - from.x) * (c1.x - c0.x) + (c0.z - from.z) * (c1.z - c0.z) < 0f) first = 1;
            }
            for (int k = first; k < corners.Count; k++) pts.Add(corners[k]);
            float minHop = Math.Min(maxHop * 0.55f, 1.5f), travelled = 0f;
            for (int k = 1; k < pts.Count; k++)
            {
                var a = pts[k - 1]; var b = pts[k];
                float seg = Flat(a, b);
                if (seg < 1e-4f) continue;
                if (travelled + seg >= maxHop)
                {
                    float t = (maxHop - travelled) / seg;
                    point = (a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
                    return Flat(from, point) >= 0.05f;
                }
                travelled += seg;
                point = b;
                if (travelled >= minHop && k + 1 < pts.Count)
                {
                    var n = pts[k + 1];
                    float ax = b.x - a.x, az = b.z - a.z, bx = n.x - b.x, bz = n.z - b.z;
                    float la = (float)Math.Sqrt(ax * ax + az * az), lb = (float)Math.Sqrt(bx * bx + bz * bz);
                    if (lb > 0.01f && (ax * bx + az * bz) / (la * lb) < 0.6f) return true; // a sharp turn
                }
            }
            return Flat(from, point) >= 0.05f;
        }

        private static float Flat((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static bool Arrived((float x, float z) at, (float x, float z) goal)
        {
            float dx = goal.x - at.x, dz = goal.z - at.z;
            return dx * dx + dz * dz <= ArriveRadius * ArriveRadius;
        }
    }

    public enum TravelMode { Resting, Travelling, Returning }
    public enum TravelEvent { None, NeedDestination, NeedHop }

    /// <summary>The rest, travel and return loop of one grown slime. The host ticks it.</summary>
    public sealed class TravelPlan
    {
        public const float PauseBetweenHops = 0.3f;
        public const float FastPauseBetweenHops = 0.1f;

        private float _timer;
        private bool _hopInFlight;
        private int _failed;
        private bool _fast;

        /// <summary>Scales the pauses between hops: below 1 while travelling, 1 while idle. The host sets it.</summary>
        public float PauseScale { get; set; } = 1f;

        public TravelMode Mode { get; private set; } = TravelMode.Resting;
        public (float x, float z) Goal { get; private set; }
        public int FailedHops => _failed;

        public TravelPlan() { _timer = 0f; }

        public void Rest(float seconds)
        {
            Mode = TravelMode.Resting;
            _timer = Math.Max(0f, seconds);
            _hopInFlight = false;
            _failed = 0;
            _fast = false;
        }

        public void SetGoal((float x, float z) goal, bool returning, bool fast = false)
        {
            Goal = goal;
            Mode = returning ? TravelMode.Returning : TravelMode.Travelling;
            _timer = 0f;
            _hopInFlight = false;
            _failed = 0;
            _fast = fast;
        }

        public TravelEvent Tick(float dt)
        {
            if (_hopInFlight) return TravelEvent.None;
            _timer -= dt;
            if (_timer > 0f) return TravelEvent.None;
            return Mode == TravelMode.Resting ? TravelEvent.NeedDestination : TravelEvent.NeedHop;
        }

        public void HopStarted() => _hopInFlight = true;

        /// <summary>
        /// True when a resting slime sleeps this frame: its rest timer runs down and no drive call is needed. A slime that is not resting,
        /// or whose rest ended and whose wake bucket has come, returns false and is driven as before.
        /// </summary>
        public bool Asleep(float dt, ulong id, int frame)
        {
            if (Mode != TravelMode.Resting || _hopInFlight) return false;
            float left = _timer - dt;
            if (WakeWheel.ShouldDrive(left, id, frame)) return false; // the drive call takes the dt itself
            _timer = left;
            return true;
        }

        /// <summary>Makes the next event wait at least this long (a backoff after a refused hop). It never shortens a wait.</summary>
        public void Delay(float seconds) { if (seconds > _timer) _timer = seconds; }

        /// <summary>A hop ended at "at". Rests when the goal is reached. A goal on another deck is not reached by standing under it.</summary>
        public void HopLanded((float x, float z) at, float restSeconds, bool sameLevel = true)
        {
            _hopInFlight = false;
            _failed = 0;
            if (Mode == TravelMode.Resting) return;
            if (sameLevel && SlimeTravel.Arrived(at, Goal)) { Rest(restSeconds); return; }
            _timer = (_fast ? FastPauseBetweenHops : PauseBetweenHops) * PauseScale;
        }

        /// <summary>No hop could start. Gives up after three misses in a row.</summary>
        public void HopFailed(float restSeconds)
        {
            _hopInFlight = false;
            _failed++;
            if (_failed >= SlimeTravel.MaxFailedHops) { Rest(restSeconds); return; }
            _timer = PauseBetweenHops * PauseScale;
        }
    }

    [Flags]
    public enum ShipEdge { None = 0, LandingStart = 1, LandingEnd = 2, DoorOpen = 4, TakeOff = 8 }

    /// <summary>Finds the moments the ship changes phase. Each edge fires once.</summary>
    public sealed class ShipPhaseWatch
    {
        private bool _primed, _inShipPhase, _landed, _doorsClosed, _leaving;

        public ShipEdge Update(bool inShipPhase, bool shipHasLanded, bool doorsClosed, bool shipIsLeaving)
        {
            var edge = ShipEdge.None;
            if (_primed)
            {
                if (_inShipPhase && !inShipPhase && !shipIsLeaving) edge |= ShipEdge.LandingStart;
                if (!_landed && shipHasLanded) edge |= ShipEdge.LandingEnd;
                if (_doorsClosed && !doorsClosed && shipHasLanded) edge |= ShipEdge.DoorOpen;
                if (!_leaving && shipIsLeaving) edge |= ShipEdge.TakeOff;
            }
            _primed = true;
            _inShipPhase = inShipPhase;
            _landed = shipHasLanded;
            _doorsClosed = doorsClosed;
            _leaving = shipIsLeaving;
            return edge;
        }
    }
}
