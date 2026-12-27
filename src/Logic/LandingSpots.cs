using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Where the too-big slimes land when they launch at the start of the descent. All maths in ship-local XZ at the landed pose.
    /// Spots: in front of the door first, then the sides, then further out. Each slime gets its own spot, clear of the others
    /// by both radii and a margin.
    /// </summary>
    public static class LandingSpots
    {
        public const float FrontHalfAngle = 60f * (float)Math.PI / 180f;
        public const float SideHalfAngle = 120f * (float)Math.PI / 180f;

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

        /// <summary>
        /// Orders the points: the front sector (the door side) first, then the sides, then the back, nearest the hull first in each.
        /// Points beyond <paramref name="nearMax"/> from the hull come after all the near ones.
        /// </summary>
        public static List<(float x, float z)> Rank(IEnumerable<(float x, float z)> points, (float x, float z) hullMin, (float x, float z) hullMax,
            (float x, float z) laneDir, float nearMax)
        {
            float cx = (hullMin.x + hullMax.x) * 0.5f, cz = (hullMin.z + hullMax.z) * 0.5f;
            float lane = (float)Math.Atan2(laneDir.z, laneDir.x);
            var keyed = new List<(int tier, float d, float x, float z)>();
            foreach (var p in points)
            {
                float a = (float)Math.Atan2(p.z - cz, p.x - cx) - lane;
                while (a > Math.PI) a -= 2f * (float)Math.PI;
                while (a < -Math.PI) a += 2f * (float)Math.PI;
                a = Math.Abs(a);
                int sector = a <= FrontHalfAngle ? 0 : a <= SideHalfAngle ? 1 : 2;
                float d = ShipHull.Distance(p, hullMin, hullMax);
                keyed.Add(((d > nearMax ? 3 : 0) + sector, d, p.x, p.z));
            }
            keyed.Sort((a, b) =>
            {
                int c = a.tier.CompareTo(b.tier);
                if (c != 0) return c;
                c = a.d.CompareTo(b.d);
                if (c != 0) return c;
                c = a.x.CompareTo(b.x);
                return c != 0 ? c : a.z.CompareTo(b.z);
            });
            var res = new List<(float x, float z)>(keyed.Count);
            foreach (var k in keyed) res.Add((k.x, k.z));
            return res;
        }

        /// <summary>
        /// One spot per slime (null: no spot found). The biggest slime picks first. A spot must be clear of every claimed disc and
        /// every spot given before by both radii plus <paramref name="margin"/>, and <paramref name="isValid"/> (ground, water,
        /// buildings, landing path) must accept it for that radius.
        /// </summary>
        public static (float x, float z)?[] Plan(IReadOnlyList<float> radii, IReadOnlyList<(float x, float z)> ranked,
            IReadOnlyList<(float x, float z, float r)> claimed, Func<(float x, float z), float, bool> isValid, float margin)
        {
            int n = radii.Count;
            var result = new (float x, float z)?[n];
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => radii[a] != radii[b] ? radii[b].CompareTo(radii[a]) : a.CompareTo(b));
            var taken = new List<(float x, float z, float r)>(claimed ?? new List<(float x, float z, float r)>());
            var failedAt = new float[ranked.Count];
            for (int i = 0; i < failedAt.Length; i++) failedAt[i] = float.MaxValue;
            foreach (int s in order)
            {
                float r = radii[s];
                for (int i = 0; i < ranked.Count; i++)
                {
                    var c = ranked[i];
                    if (r >= failedAt[i]) continue;
                    bool clear = true;
                    foreach (var t in taken)
                    {
                        float dx = c.x - t.x, dz = c.z - t.z, need = r + t.r + margin;
                        if (dx * dx + dz * dz < need * need) { clear = false; break; }
                    }
                    if (!clear) continue;
                    if (!isValid(c, r)) { failedAt[i] = r; continue; }
                    result[s] = c;
                    taken.Add((c.x, c.z, r));
                    break;
                }
            }
            return result;
        }
    }

    /// <summary>
    /// The fallback when the planner found no spot for a slime: every slime gets its own point on rings round the hull
    /// that grow outward. Never a shared point.
    /// </summary>
    public static class FallbackSpread
    {
        public static (float x, float z)[] Points((float x, float z) hullMin, (float x, float z) hullMax, (float x, float z) laneDir,
            IReadOnlyList<float> radii, float startGap, float margin, Func<(float x, float z), float, bool>? blocked = null)
        {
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
            for (int ring = 0; ring < 400 && left > 0; ring++, gap += 2f * maxR + margin)
            {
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
                        if (!clear || (blocked != null && blocked((k.x, k.z), r))) continue;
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
        public const float LandedBeforeSeconds = 3f;

        /// <summary>Seconds left to launch and land everyone, from the descent start.</summary>
        public static float Budget(float expectedDescent, float sinceDescentStart) =>
            expectedDescent - LandedBeforeSeconds - Math.Max(0f, sinceDescentStart);

        /// <summary>
        /// A delay per slime, in launch order. The gap is the setting (at least <see cref="MinGap"/>), shrunk so that the last
        /// delay plus its flight fits in the budget. A gap of zero is allowed when the budget is tight.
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
            gap = Math.Min(want, room / (n - 1));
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
