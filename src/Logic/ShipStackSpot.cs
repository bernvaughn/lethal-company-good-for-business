using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum KeepClearKind { None, Station, Lane }

    /// <summary>
    /// The places inside the ship where a stack may not stand: keep-clear discs round stations (terminal, charger, lever, closet, ladder,
    /// suit rack, any interaction trigger) and one lane from the door inward. Ship-local metres on the XZ plane. No game types.
    /// </summary>
    public sealed class ShipStackSpot
    {
        /// <summary>Width of a player. A stack may not narrow a walkway below this.</summary>
        public const float PlayerWidth = 1.0f;
        /// <summary>Clear radius round a station, before the body radius of the base.</summary>
        public const float StationRadius = 1.2f;

        private readonly List<(float x, float z, float r)> _discs = new List<(float, float, float)>();
        private bool _hasLane;
        private float _lx0, _lz0, _lx1, _lz1, _lhalf;

        public int DiscCount => _discs.Count;
        public bool HasLane => _hasLane;

        public void Clear() { _discs.Clear(); _hasLane = false; }

        public void AddStation(float x, float z) => _discs.Add((x, z, StationRadius));

        /// <summary>The door lane: from the threshold inward to the room centre, half a player wide on each side.</summary>
        public void SetLane(float fromX, float fromZ, float toX, float toZ)
        {
            _hasLane = true; _lx0 = fromX; _lz0 = fromZ; _lx1 = toX; _lz1 = toZ; _lhalf = PlayerWidth;
        }

        /// <summary>True when a base of <paramref name="bodyRadius"/> at this spot would stand in a keep-clear place.</summary>
        public bool Blocked(float x, float z, float bodyRadius) => BlockedBy(x, z, bodyRadius, out _) != KeepClearKind.None;

        /// <summary>The first keep-clear place that holds this spot: a station (its index in <paramref name="station"/>) or the door lane.</summary>
        public KeepClearKind BlockedBy(float x, float z, float bodyRadius, out int station)
        {
            station = -1;
            for (int i = 0; i < _discs.Count; i++)
            {
                float dx = x - _discs[i].x, dz = z - _discs[i].z, r = _discs[i].r + bodyRadius;
                if (dx * dx + dz * dz < r * r) { station = i; return KeepClearKind.Station; }
            }
            if (!_hasLane) return KeepClearKind.None;
            float lim = _lhalf + bodyRadius;
            return DistanceToLane(x, z) < lim ? KeepClearKind.Lane : KeepClearKind.None;
        }

        private float DistanceToLane(float x, float z)
        {
            float vx = _lx1 - _lx0, vz = _lz1 - _lz0, len2 = vx * vx + vz * vz;
            float t = len2 <= 1e-6f ? 0f : ((x - _lx0) * vx + (z - _lz0) * vz) / len2;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            float px = _lx0 + vx * t - x, pz = _lz0 + vz * t - z;
            return (float)Math.Sqrt(px * px + pz * pz);
        }

        /// <summary>
        /// Free metres above the floor at a column: the lowest of the cast result and the undersides of boxes (lamps, monitor wall) over the column.
        /// A box is (minX, maxX, minY, maxY, minZ, maxZ) in the same frame as the column. Only boxes that start above <paramref name="ignoreBelow"/> count.
        /// </summary>
        public static float Headroom(float castHeadroom, float floorY, float x, float z, float radius, IReadOnlyList<float[]> boxes, float ignoreBelow = 0.5f)
        {
            float head = castHeadroom;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (b[2] - floorY <= ignoreBelow) continue;
                if (x + radius < b[0] || x - radius > b[1] || z + radius < b[4] || z - radius > b[5]) continue;
                head = Math.Min(head, b[2] - floorY);
            }
            return head;
        }
    }
}
