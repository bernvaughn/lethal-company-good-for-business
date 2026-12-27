using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Keeps a slime off the ground under the ship. All values are ship-local XZ. The hull box is the ship's footprint (see ShipHullBox).
    /// A slime outside never stands, rests or routes inside the hull box grown by a margin. It flies in instead.
    /// </summary>
    public static class HullKeepOut
    {
        public static bool Inside((float x, float z) p, (float x, float z) min, (float x, float z) max, float margin) =>
            p.x > min.x - margin && p.x < max.x + margin && p.z > min.z - margin && p.z < max.z + margin;

        /// <summary>The nearest point on the edge of the box grown by the margin. A point outside stays where it is.</summary>
        public static (float x, float z) PushOut((float x, float z) p, (float x, float z) min, (float x, float z) max, float margin)
        {
            if (!Inside(p, min, max, margin)) return p;
            float l = p.x - (min.x - margin), r = (max.x + margin) - p.x, b = p.z - (min.z - margin), t = (max.z + margin) - p.z;
            float m = Math.Min(Math.Min(l, r), Math.Min(b, t));
            if (m == l) return (min.x - margin, p.z);
            if (m == r) return (max.x + margin, p.z);
            if (m == b) return (p.x, min.z - margin);
            return (p.x, max.z + margin);
        }

        /// <summary>True when the segment passes through the open box grown by the margin.</summary>
        public static bool Crosses((float x, float z) a, (float x, float z) b, (float x, float z) min, (float x, float z) max, float margin)
        {
            float x0 = min.x - margin, x1 = max.x + margin, z0 = min.z - margin, z1 = max.z + margin;
            float t0 = 0f, t1 = 1f, dx = b.x - a.x, dz = b.z - a.z;
            if (!Clip(-dx, a.x - x0, ref t0, ref t1) || !Clip(dx, x1 - a.x, ref t0, ref t1)
                || !Clip(-dz, a.z - z0, ref t0, ref t1) || !Clip(dz, z1 - a.z, ref t0, ref t1)) return false;
            return t1 - t0 > 1e-4f;
        }

        private static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (Math.Abs(p) < 1e-9f) return q > 0f;
            float r = q / p;
            if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }

        /// <summary>
        /// The path with a way round the grown box inserted wherever a segment crosses it. A path that starts or ends inside the box is
        /// first pushed to the box edge. <paramref name="lane"/> (optional) says where a walk through the box is allowed.
        /// </summary>
        public static List<(float x, float z)> Detour(IReadOnlyList<(float x, float z)> corners, (float x, float z) min, (float x, float z) max,
            float margin, Func<(float x, float z), (float x, float z), bool>? laneOk = null)
        {
            var result = new List<(float x, float z)>();
            if (corners == null || corners.Count == 0) return result;
            float x0 = min.x - margin, x1 = max.x + margin, z0 = min.z - margin, z1 = max.z + margin;
            var ring = new[] { (x0, z0), (x1, z0), (x1, z1), (x0, z1) };
            result.Add(corners[0]);
            for (int i = 1; i < corners.Count; i++)
            {
                var a = result[result.Count - 1];
                var b = corners[i];
                if (laneOk != null && laneOk(a, b)) { result.Add(b); continue; }
                if (!Crosses(a, b, min, max, margin)) { result.Add(b); continue; }
                // Walk round the ring the shorter way, from the ring corner nearest a to the one nearest b.
                int ia = Nearest(ring, a), ib = Nearest(ring, b);
                var cw = new List<(float, float)>(); var ccw = new List<(float, float)>();
                for (int k = ia; ; k = (k + 1) % 4) { cw.Add(ring[k]); if (k == ib) break; }
                for (int k = ia; ; k = (k + 3) % 4) { ccw.Add(ring[k]); if (k == ib) break; }
                var way = Length(a, cw, b) <= Length(a, ccw, b) ? cw : ccw;
                foreach (var c in way) result.Add(c);
                result.Add(b);
            }
            return result;
        }

        private static int Nearest((float x, float z)[] ring, (float x, float z) p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < ring.Length; i++)
            {
                float dx = ring[i].x - p.x, dz = ring[i].z - p.z, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        private static float Length((float x, float z) a, List<(float x, float z)> via, (float x, float z) b)
        {
            float sum = 0f; var prev = a;
            foreach (var c in via) { sum += Dist(prev, c); prev = c; }
            return sum + Dist(prev, b);
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>A point at hull distance <paramref name="standOff"/> on the side of the hull that faces <paramref name="p"/>.</summary>
        public static (float x, float z) ApproachPoint((float x, float z) p, (float x, float z) min, (float x, float z) max, float standOff)
        {
            float cx = Math.Max(min.x, Math.Min(max.x, p.x)), cz = Math.Max(min.z, Math.Min(max.z, p.z));
            float dx = p.x - cx, dz = p.z - cz, len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f)
            {
                // Inside the box: leave by the nearest edge.
                var e = PushOut(p, min, max, standOff);
                return e;
            }
            return (cx + dx / len * standOff, cz + dz / len * standOff);
        }

        /// <summary>A returning slime flies into the ship once it is this close to the hull.</summary>
        public static bool ShouldFlyIn(float hullDistance, float launchMax) => hullDistance <= launchMax;

        /// <summary>The spots that stay clear of the grown hull box. A spot picker uses this as its filter.</summary>
        public static List<(float x, float z)> Filter(IEnumerable<(float x, float z)> spots, (float x, float z) min, (float x, float z) max, float margin)
        {
            var list = new List<(float x, float z)>();
            foreach (var s in spots) if (!Inside(s, min, max, margin)) list.Add(s);
            return list;
        }
    }
}
