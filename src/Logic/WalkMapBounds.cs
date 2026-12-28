using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>The extent of the walk map and the order its columns are cast in. Pure logic.</summary>
    public static class WalkMapBounds
    {
        /// <summary>
        /// Clamps the ship-local x, z box to the hull box plus maxMeters on every side. capped is true when the box was cut.
        /// A hull that is not known leaves the box as it is.
        /// </summary>
        public static ((float x, float z) lo, (float x, float z) hi) Clamp((float x, float z) lo, (float x, float z) hi,
            (float x, float z)? hullMin, (float x, float z)? hullMax, float maxMeters, out bool capped)
        {
            capped = false;
            if (!hullMin.HasValue || !hullMax.HasValue) return (lo, hi);
            var cl = (x: Math.Max(lo.x, hullMin.Value.x - maxMeters), z: Math.Max(lo.z, hullMin.Value.z - maxMeters));
            var ch = (x: Math.Min(hi.x, hullMax.Value.x + maxMeters), z: Math.Min(hi.z, hullMax.Value.z + maxMeters));
            capped = cl.x > lo.x || cl.z > lo.z || ch.x < hi.x || ch.z < hi.z;
            return (cl, ch);
        }

        /// <summary>The cells of the box, nearest the centre first (rings), so a node cap drops the far ground and never the ship.</summary>
        public static List<(int ix, int iz)> RingOrder(int x0, int x1, int z0, int z1)
        {
            var list = new List<(int ix, int iz)>(Math.Max(0, (x1 - x0 + 1) * (z1 - z0 + 1)));
            for (int ix = x0; ix <= x1; ix++)
                for (int iz = z0; iz <= z1; iz++) list.Add((ix, iz));
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            var keys = new float[list.Count];
            for (int i = 0; i < keys.Length; i++)
            {
                float dx = Math.Abs(list[i].ix - cx), dz = Math.Abs(list[i].iz - cz);
                keys[i] = Math.Max(dx, dz) * 1000f + dx + dz; // ring first, then tidy within a ring
            }
            var arr = list.ToArray();
            Array.Sort(keys, arr);
            return new List<(int ix, int iz)>(arr);
        }
    }

    /// <summary>The node cap of the walk map. Ship nodes are never dropped.</summary>
    public sealed class WalkMapLimits
    {
        private readonly int _cap;
        public bool Hit { get; private set; }

        public WalkMapLimits(int cap) { _cap = cap; }

        /// <summary>True when a node of this kind may be kept, given how many nodes are kept already. The first refusal sets <see cref="Hit"/>.</summary>
        public bool Accept(int count, FloorKind kind)
        {
            if (kind == FloorKind.Ship || count < _cap) return true;
            Hit = true;
            return false;
        }
    }
}
