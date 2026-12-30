using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Candidate landing points for the too-big slimes, in ship-local XZ at the landed pose. The ranking is in <see cref="RingSpots"/>.
    /// </summary>
    public static class LandingSpots
    {
        /// <summary>Grid points whose centre is between minGap and maxGap from the hull box.</summary>
        public static List<(float x, float z)> Candidates((float x, float z) hullMin, (float x, float z) hullMax, float minGap, float maxGap, float step)
        {
            var list = new List<(float x, float z)>();
            if (step < 0.25f || maxGap < minGap) return list;
            float x0 = hullMin.x - maxGap, x1 = hullMax.x + maxGap, z0 = hullMin.z - maxGap, z1 = hullMax.z + maxGap;
            for (float x = x0; x <= x1; x += step)
                for (float z = z0; z <= z1; z += step)
                {
                    float d = ShipHull.Distance((x, z), hullMin, hullMax);
                    if (d >= minGap && d <= maxGap) list.Add((x, z));
                }
            return list;
        }
    }

    /// <summary>Grid points of one band round the hull, with a step that grows with the distance. The cost follows the band area, not the square round it.</summary>
    public static class LandingRing
    {
        public const float StepShare = 0.04f;

        public static float StepAt(float baseStep, float distance) => Math.Max(baseStep, StepShare * Math.Max(0f, distance));

        public static List<(float x, float z)> Candidates((float x, float z) hullMin, (float x, float z) hullMax, float lo, float hi, float baseStep)
        {
            var list = new List<(float x, float z)>();
            float step = StepAt(baseStep, hi);
            if (step < 0.25f || hi < lo || float.IsNaN(hi)) return list;
            float x0 = hullMin.x - hi, x1 = hullMax.x + hi, z0 = hullMin.z - hi, z1 = hullMax.z + hi;
            // Rows inside the hull's own z extent plus lo have a hole in the middle: only the two side strips can hold a point.
            float holeX0 = hullMin.x - lo, holeX1 = hullMax.x + lo, holeZ0 = hullMin.z - lo, holeZ1 = hullMax.z + lo;
            for (float z = z0; z <= z1; z += step)
            {
                bool inner = z > holeZ0 && z < holeZ1;
                for (float x = x0; x <= x1; x += step)
                {
                    if (inner && x > holeX0 && x < holeX1) { x = (float)Math.Ceiling((holeX1 - x0) / step) * step + x0 - step; continue; }
                    float d = ShipHull.Distance((x, z), hullMin, hullMax);
                    if (d >= lo && d <= hi) list.Add((x, z));
                }
            }
            return list;
        }
    }

    /// <summary>
    /// The fallback when the planner found no spot for a slime: every slime gets its own point on rings round the hull
    /// that grow outward. Never a shared point.
    /// </summary>
    public static class FallbackSpread
    {
        /// <summary>The most rings one scan walks, and the farthest gap it tries, however long the caller's predicate says "blocked".</summary>
        public const int MaxRings = 400;
        public const float MaxGap = 150f;

        public static (float x, float z)[] Points((float x, float z) hullMin, (float x, float z) hullMax, (float x, float z) laneDir,
            IReadOnlyList<float> radii, float startGap, float margin, Func<(float x, float z), float, bool>? blocked = null) =>
            Points(hullMin, hullMax, laneDir, radii, startGap, margin, blocked, int.MaxValue, MaxGap, MaxRings, out _);

        /// <summary>
        /// The same scan with a cap: at most <paramref name="maxChecks"/> calls of <paramref name="blocked"/> (each one is a physics or nav-mesh
        /// query in the game), at most <paramref name="maxRings"/> rings, and no ring farther than <paramref name="maxGap"/>. When a cap ends the
        /// scan, <paramref name="cutShort"/> is true and the slimes still without a point get the "far out" points as always.
        /// </summary>
        public static (float x, float z)[] Points((float x, float z) hullMin, (float x, float z) hullMax, (float x, float z) laneDir,
            IReadOnlyList<float> radii, float startGap, float margin, Func<(float x, float z), float, bool>? blocked,
            int maxChecks, float maxGap, int maxRings, out bool cutShort)
        {
            cutShort = false;
            int checks = 0;
            int n = radii.Count;
            var result = new (float x, float z)[n];
            var done = new bool[n];
            var taken = new List<(float x, float z, float r)>();
            float maxR = 0f;
            foreach (float r in radii) maxR = Math.Max(maxR, r);
            float cx = (hullMin.x + hullMax.x) * 0.5f, cz = (hullMin.z + hullMax.z) * 0.5f;
            float lane = (float)Math.Atan2(laneDir.z, laneDir.x);
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => radii[a] != radii[b] ? radii[b].CompareTo(radii[a]) : a.CompareTo(b));
            int left = n;
            float gap = startGap + maxR;
            for (int ring = 0; ring < maxRings && left > 0; ring++, gap += 2f * maxR + margin)
            {
                if (gap > maxGap) { cutShort = true; break; }
                if (cutShort) break;
                float perimeter = 2f * ((hullMax.x - hullMin.x) + (hullMax.z - hullMin.z)) + 2f * (float)Math.PI * gap;
                int angles = Math.Max(16, (int)(perimeter / Math.Max(0.5f, maxR * 0.5f)));
                var pts = ShipHull.RingPoints(hullMin, hullMax, gap, gap, angles, 1);
                var keyed = new List<(float a, float x, float z)>();
                foreach (var p in pts)
                {
                    float a = (float)Math.Atan2(p.z - cz, p.x - cx) - lane;
                    while (a > Math.PI) a -= 2f * (float)Math.PI;
                    while (a < -Math.PI) a += 2f * (float)Math.PI;
                    keyed.Add((Math.Abs(a), p.x, p.z));
                }
                keyed.Sort((a, b) => a.a.CompareTo(b.a));
                foreach (int s in order)
                {
                    if (done[s]) continue;
                    float r = radii[s];
                    foreach (var k in keyed)
                    {
                        bool clear = true;
                        foreach (var t in taken)
                        {
                            float dx = k.x - t.x, dz = k.z - t.z, need = r + t.r + margin;
                            if (dx * dx + dz * dz < need * need) { clear = false; break; }
                        }
                        if (!clear) continue;
                        if (blocked != null)
                        {
                            if (checks >= maxChecks) { cutShort = true; break; }
                            checks++;
                            if (blocked((k.x, k.z), r)) continue;
                        }
                        result[s] = (k.x, k.z);
                        taken.Add((k.x, k.z, r));
                        done[s] = true;
                        left--;
                        break;
                    }
                }
            }
            // Never leave a point unset or shared: anything left goes far out on its own spot.
            float far = gap;
            for (int i = 0; i < n; i++)
                if (!done[i]) { far += 2f * maxR + margin; result[i] = (hullMax.x + far, cz); }
            return result;
        }
    }

    /// <summary>The start times of the descent launch: one after another, all landed before touchdown.</summary>
    public static class DescentLaunch
    {
        public const float MinGap = 0.25f;
        /// <summary>The last slime lands this long before the expected touchdown.</summary>
        public const float LandedBeforeSeconds = 5f;

        /// <summary>Seconds left to launch and land everyone, from the descent start.</summary>
        public static float Budget(float expectedDescent, float sinceDescentStart) =>
            expectedDescent - LandedBeforeSeconds - Math.Max(0f, sinceDescentStart);

        /// <summary>
        /// A delay per slime, in launch order. The gap is the setting (at least <see cref="MinGap"/>), shrunk so that the last
        /// delay plus its flight fits in the budget. Keep distinct departures even if the budget has already expired.
        /// </summary>
        public static float[] Schedule(IReadOnlyList<float> flightSeconds, float gapSetting, float budget, out float gap)
        {
            int n = flightSeconds.Count;
            var delays = new float[n];
            gap = 0f;
            if (n <= 1) return delays;
            float longest = 0f;
            foreach (float f in flightSeconds) longest = Math.Max(longest, f);
            float want = float.IsNaN(gapSetting) ? MinGap : Math.Max(MinGap, gapSetting);
            float room = Math.Max(0f, budget - longest);
            gap = Math.Max(MinGap, Math.Min(want, room / (n - 1)));
            for (int i = 0; i < n; i++) delays[i] = i * gap;
            return delays;
        }
    }

    /// <summary>A slime outside that is below the world.</summary>
    public static class UnderMap
    {
        public const float KillDepth = 40f;

        /// <summary>True below the kill height, or when nothing solid is under the slime but terrain is above it.</summary>
        public static bool Is(float slimeY, float killY, bool groundBelow, bool groundAbove) =>
            slimeY < killY || (!groundBelow && groundAbove);
    }
}
