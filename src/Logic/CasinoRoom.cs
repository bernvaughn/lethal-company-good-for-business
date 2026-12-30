using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Finds a room too small for the slime and the doorway to watch it from. Pure.</summary>
    public static class CasinoRoom
    {
        public const float OpeningFactor = 1.5f;
        public const float BackMin = 1f;
        public const float BackMax = 2f;

        public sealed class Shape
        {
            public float RoomRadius;
            /// <summary>The middle of the opening on the wall line.</summary>
            public (float x, float z) Threshold;
            /// <summary>Unit vector from the game out through the opening.</summary>
            public (float x, float z) Out;
            public float OpeningWidth;
            public bool HasOpening;
        }

        /// <summary>
        /// Reads the room from horizontal rays round the game. A hit is (angle in degrees, 0 along +z, distance); a ray that hits nothing has
        /// distance infinity. The wall is the median hit distance. An opening is the longest run of rays past 1.5 times the wall.
        /// </summary>
        public static Shape Read((float x, float z) game, IReadOnlyList<(float angle, float dist)> hits)
        {
            var s = new Shape();
            int n = hits?.Count ?? 0;
            if (n < 8) return s;
            var d = new List<float>();
            foreach (var h in hits!) d.Add(float.IsInfinity(h.dist) ? float.MaxValue : h.dist);
            var sorted = new List<float>(d);
            sorted.Sort();
            float median = sorted[n / 2];
            if (median == float.MaxValue) return s;
            s.RoomRadius = median;
            // Longest circular run of open rays.
            int bestStart = -1, bestLen = 0;
            for (int i = 0; i < n; i++)
            {
                if (d[i] <= median * OpeningFactor) continue;
                int len = 0;
                while (len < n && d[(i + len) % n] > median * OpeningFactor) len++;
                if (len >= n) return s;
                int before = d[(i - 1 + n) % n] > median * OpeningFactor ? 1 : 0;
                if (before == 1) continue; // not the start of a run
                if (len > bestLen) { bestLen = len; bestStart = i; }
            }
            if (bestLen == 0) return s;
            double stepDeg = 360.0 / n;
            // Mean direction of the run.
            double sx = 0, sz = 0;
            for (int k = 0; k < bestLen; k++)
            {
                double a = hits![(bestStart + k) % n].angle * Math.PI / 180.0;
                sx += Math.Sin(a); sz += Math.Cos(a);
            }
            double len2 = Math.Sqrt(sx * sx + sz * sz);
            if (len2 < 1e-6) return s;
            s.Out = ((float)(sx / len2), (float)(sz / len2));
            s.Threshold = (game.x + s.Out.x * median, game.z + s.Out.z * median);
            s.OpeningWidth = (float)(2.0 * median * Math.Tan(Math.Min(bestLen * stepDeg, 170.0) * 0.5 * Math.PI / 180.0));
            s.HasOpening = true;
            return s;
        }

        /// <summary>True when the body does not fit beside the game, or the opening is narrower than the body.</summary>
        public static bool TooSmall(float roomRadius, float doorWidth, float bodyRadius)
            => roomRadius < 2f * bodyRadius + 1.5f || doorWidth < 2f * bodyRadius;

        /// <summary>
        /// Spots in the hall in front of the opening: the first 1 to 2 m back on the centre line, the next ones to either side, clear of the
        /// opening width plus the body radius.
        /// </summary>
        public static List<(float x, float z)> DoorSpots((float x, float z) threshold, (float x, float z) outward, float width, float bodyRadius, int count)
        {
            var list = new List<(float x, float z)>();
            float back = Math.Max(BackMin, Math.Min(BackMax, bodyRadius + 0.5f));
            float side = width * 0.5f + bodyRadius + 0.5f;
            float px = -outward.z, pz = outward.x;
            for (int i = 0; i < count; i++)
            {
                if (i == 0) { list.Add((threshold.x + outward.x * back, threshold.z + outward.z * back)); continue; }
                float sign = i % 2 == 1 ? 1f : -1f;
                float k = (i + 1) / 2;
                float off = side + (k - 1f) * (2f * bodyRadius + 0.5f);
                list.Add((threshold.x + outward.x * (back + 0.5f) + px * sign * off, threshold.z + outward.z * (back + 0.5f) + pz * sign * off));
            }
            return list;
        }
    }
}
