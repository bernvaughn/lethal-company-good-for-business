using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Landing spots for the too-big slimes, all round the ship (ship-local XZ). The circle round the hull is cut into sectors.
    /// Slimes take the sectors in turn, spread over the whole circle, and each takes the spot nearest the hull in its sector.
    /// When the sectors run out of room the search widens in steps, and then the spacing between slimes shrinks to a small gap.
    /// A slime that still has no spot gets null: it waits above the roof.
    /// </summary>
    public static class RingSpots
    {
        public const int DefaultSectors = 12;
        public const float CramGap = 0.2f;
        public const int CramSteps = 4;

        /// <summary>Why a search ended: every slime has a spot, the search reached its limit, or the caller's stop cut it short.</summary>
        public enum SearchEnd { AllPlaced, Limit, Budget }

        public sealed class Result
        {
            public (float x, float z)?[] Spots = Array.Empty<(float x, float z)?>();
            public int Sectors;
            public int SectorsUsed;
            public int Leftover;
            /// <summary>The widest band (metres from the hull) that a placed slime needed.</summary>
            public float BandReached;
            /// <summary>The widest band (metres from the hull) the search looked in, whether or not a slime was placed there.</summary>
            public float BandSearched;
            /// <summary>The widest band (metres from the hull) searched to the end, not cut short by the budget.</summary>
            public float BandCompleted;
            /// <summary>The smallest spacing between slimes that a placed slime needed.</summary>
            public float SpacingUsed;
            /// <summary>Bands added: the first one and each widening.</summary>
            public int Rings;
            /// <summary>Calls to the spot check (a point is tried again for each slime radius that reaches it).</summary>
            public int PointsTried;
            /// <summary>The real distance from the hull of the farthest spot placed (0 when none).</summary>
            public float FarthestPlaced;
            /// <summary>The farthest wanted distance (metres from the hull) for this herd size.</summary>
            public float Reach;
            public SearchEnd End;
        }

        /// <summary>The sector (0 is centred on the lane direction) of a point round the hull centre.</summary>
        public static int SectorOf((float x, float z) p, (float x, float z) centre, float laneAngle, int sectors)
        {
            double a = Math.Atan2(p.z - centre.z, p.x - centre.x) - laneAngle;
            double tau = Math.PI * 2.0;
            a %= tau;
            if (a < 0) a += tau;
            return (int)Math.Floor(a / (tau / sectors) + 0.5) % sectors;
        }

        /// <summary>The order the sectors are visited in: a stride that is coprime with the count, so neighbours come late.</summary>
        public static int[] SectorOrder(int sectors)
        {
            int stride = Math.Max(1, (int)Math.Round(sectors * 0.4));
            while (Gcd(stride, sectors) != 1) stride++;
            var order = new int[sectors];
            for (int i = 0; i < sectors; i++) order[i] = i * stride % sectors;
            return order;
        }

        /// <summary>The sectors in the order a slime with an aim visits them: the aim's own sector, then its neighbours, outward.</summary>
        public static int NearestFirst(int aimSector, int sectors, int k)
        {
            int step = (k + 1) / 2;
            int sign = k % 2 == 1 ? 1 : -1;
            return ((aimSector + sign * step) % sectors + sectors) % sectors;
        }

        private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

        public static Result Plan(IReadOnlyList<float> radii, (float x, float z) hullMin, (float x, float z) hullMax, (float x, float z) laneDir,
            IReadOnlyList<(float x, float z, float r)> claimed, Func<(float x, float z), float, bool> isValid,
            float minGap, float firstMax, float maxGap, float widenStep, float margin, float cramGap, float step = 2f, int sectors = DefaultSectors, Func<bool>? stop = null, float startBand = 0f, IReadOnlyList<(float x, float z)?>? aims = null, int seed = 0)
        {
            int n = radii.Count;
            var res = new Result { Spots = new (float x, float z)?[n], Sectors = sectors, SpacingUsed = margin };
            if (n == 0) return res;
            maxGap = Math.Max(maxGap, firstMax);
            // Each slime wants its own distance from the hull, drawn from a range that grows with the herd (never above the first band).
            float reach = LandingScatter.Reach(n, minGap, Math.Min(firstMax, maxGap));
            res.Reach = reach;
            var want = new float[n];
            for (int i = 0; i < n; i++) want[i] = LandingScatter.Want(new Random(LandingScatter.Seed(seed, i)), minGap, reach);
            var ranked = new List<(float score, float d, float x, float z, int id)>();
            widenStep = Math.Max(1f, widenStep);
            cramGap = Math.Min(cramGap, margin);
            var centre = ((hullMin.x + hullMax.x) * 0.5f, (hullMin.z + hullMax.z) * 0.5f);
            float lane = (float)Math.Atan2(laneDir.z, laneDir.x);
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => radii[a] != radii[b] ? radii[b].CompareTo(radii[a]) : a.CompareTo(b));
            var sectorOrder = SectorOrder(sectors);
            var perSector = new List<(float d, float x, float z, int id)>[sectors];
            for (int s = 0; s < sectors; s++) perSector[s] = new List<(float, float, float, int)>();
            var failedAt = new List<float>();
            var taken = new List<(float x, float z, float r)>(claimed ?? new List<(float x, float z, float r)>());
            var usedSectors = new HashSet<int>();
            int cursor = 0, left = n;
            bool cut = false;
            bool Stopped() { if (stop?.Invoke() != true) return false; cut = true; return true; }

            void AddBand(float lo, float hi, float st)
            {
                res.Rings++;
                foreach (var c in LandingRing.Candidates(hullMin, hullMax, lo, hi, st))
                {
                    float d = ShipHull.Distance(c, hullMin, hullMax);
                    perSector[SectorOf(c, centre, lane, sectors)].Add((d, c.x, c.z, failedAt.Count));
                    failedAt.Add(float.MaxValue);
                }
                foreach (var l in perSector) l.Sort((a, b) => { int k = a.d.CompareTo(b.d); if (k != 0) return k; k = a.x.CompareTo(b.x); return k != 0 ? k : a.z.CompareTo(b.z); });
            }

            void Round(float band, float gap)
            {
                // The cram rounds pack tight, so they go nearest-first as before. Every other round scatters.
                bool scatter = gap >= margin;
                foreach (int s in order)
                {
                    if (res.Spots[s].HasValue) continue;
                    float r = radii[s];
                    int aimSector = aims != null && s < aims.Count && aims[s].HasValue ? SectorOf(aims[s]!.Value, centre, lane, sectors) : -1;
                    for (int k = 0; k < sectors; k++)
                    {
                        int sec = aimSector >= 0 ? NearestFirst(aimSector, sectors, k) : sectorOrder[(cursor + k) % sectors];
                        // Near the wanted distance first, with a small seeded jitter so the angle varies inside the sector.
                        ranked.Clear();
                        foreach (var c0 in perSector[sec])
                        {
                            if (c0.d > band) break;
                            ranked.Add((scatter ? Math.Abs(c0.d - want[s]) + LandingScatter.Jitter(seed, c0.id) * LandingScatter.JitterMeters : c0.d, c0.d, c0.x, c0.z, c0.id));
                        }
                        ranked.Sort((a, b) => { int q = a.score.CompareTo(b.score); return q != 0 ? q : a.id.CompareTo(b.id); });
                        foreach (var c in ranked)
                        {
                            if (r >= failedAt[c.id]) continue;
                            bool clear = true;
                            foreach (var t in taken)
                            {
                                float dx = c.x - t.x, dz = c.z - t.z, need = r + t.r + gap;
                                if (dx * dx + dz * dz < need * need) { clear = false; break; }
                            }
                            if (!clear) continue;
                            if (Stopped()) return;
                            res.PointsTried++;
                            if (!isValid((c.x, c.z), r)) { failedAt[c.id] = r; continue; }
                            res.Spots[s] = (c.x, c.z);
                            taken.Add((c.x, c.z, r));
                            usedSectors.Add(sec);
                            res.BandReached = Math.Max(res.BandReached, band);
                            res.FarthestPlaced = Math.Max(res.FarthestPlaced, c.d);
                            res.SpacingUsed = Math.Min(res.SpacingUsed, gap);
                            cursor = (cursor + k + 1) % sectors;
                            left--;
                            goto placed;
                        }
                    }
                placed:;
                }
            }

            float prev = minGap, bandMax = Math.Min(firstMax, maxGap);
            AddBand(prev, bandMax, step);
            Round(bandMax, margin);
            if (!Stopped()) res.BandCompleted = bandMax;
            if (startBand > bandMax)
            {
                // A retry: the bands already searched are skipped, so their ground is not probed again. Only bands beyond them are added.
                bandMax = Math.Min(maxGap, startBand);
            }
            while (left > 0 && bandMax < maxGap && !Stopped())
            {
                prev = bandMax;
                bandMax = Math.Min(maxGap, bandMax + widenStep);
                AddBand(prev + 0.01f, bandMax, step * 1.5f);
                Round(bandMax, margin);
                if (!Stopped()) res.BandCompleted = bandMax;
            }
            for (int i = 1; i <= CramSteps && left > 0 && cramGap < margin && !Stopped(); i++)
                Round(bandMax, margin + (cramGap - margin) * i / CramSteps);

            res.BandSearched = bandMax;
            res.SectorsUsed = usedSectors.Count;
            res.Leftover = left;
            res.End = left == 0 ? SearchEnd.AllPlaced : cut ? SearchEnd.Budget : SearchEnd.Limit;
            return res;
        }

        public sealed class TwoPassResult
        {
            public (float x, float z)?[] Spots = Array.Empty<(float x, float z)?>();
            /// <summary>True for a slime that got its spot only in the probe-only pass.</summary>
            public bool[] Loose = Array.Empty<bool>();
            public Result Strict = new Result();
            /// <summary>The probe-only pass, or null when the strict pass placed every slime.</summary>
            public Result? LoosePass;
            public int LooseCount;
            /// <summary>How the two passes ended together: Budget when either was cut short, else Limit or AllPlaced.</summary>
            public SearchEnd End;
            public int Left;
        }

        /// <summary>
        /// The first plan for the landing and for a roof retry: a strict pass over every slime, then a probe-only pass for the
        /// ones left over (they keep clear of the spots the strict pass took). A slime with no spot in either pass stays null.
        /// </summary>
        public static TwoPassResult PlanTwoPass(IReadOnlyList<float> radii, (float x, float z) hullMin, (float x, float z) hullMax, (float x, float z) laneDir,
            IReadOnlyList<(float x, float z, float r)> claimed, Func<(float x, float z), float, bool> strictValid, Func<(float x, float z), float, bool> looseValid,
            float minGap, float firstMax, float maxGap, float widenStep, float margin, float cramGap, float step = 2f, int sectors = DefaultSectors, Func<bool>? stop = null, float startBand = 0f, IReadOnlyList<(float x, float z)?>? aims = null, int seed = 0)
        {
            int n = radii.Count;
            var strict = Plan(radii, hullMin, hullMax, laneDir, claimed, strictValid, minGap, firstMax, maxGap, widenStep, margin, cramGap, step, sectors, stop, startBand, aims, seed);
            var res = new TwoPassResult { Spots = new (float x, float z)?[n], Loose = new bool[n], Strict = strict };
            var left = new List<int>();
            var claims2 = new List<(float x, float z, float r)>(claimed);
            for (int i = 0; i < n; i++)
            {
                res.Spots[i] = strict.Spots[i];
                if (strict.Spots[i].HasValue) claims2.Add((strict.Spots[i]!.Value.x, strict.Spots[i]!.Value.z, radii[i]));
                else left.Add(i);
            }
            res.Left = left.Count;
            res.End = strict.End;
            if (left.Count == 0 || stop?.Invoke() == true)
            {
                if (left.Count > 0) res.End = SearchEnd.Budget;
                return res;
            }
            var rr = new float[left.Count];
            for (int k = 0; k < rr.Length; k++) rr[k] = radii[left[k]];
            var aims2 = new (float x, float z)?[left.Count];
            for (int k = 0; k < aims2.Length; k++) aims2[k] = aims != null && left[k] < aims.Count ? aims[left[k]] : null;
            var second = Plan(rr, hullMin, hullMax, laneDir, claims2, looseValid, minGap, firstMax, maxGap, widenStep, margin, cramGap, step, sectors, stop, startBand, aims2, LandingScatter.Seed(seed, 1));
            res.LoosePass = second;
            for (int k = 0; k < left.Count; k++)
                if (second.Spots[k].HasValue) { res.Spots[left[k]] = second.Spots[k]; res.Loose[left[k]] = true; res.LooseCount++; }
            res.Left = second.Leftover;
            res.End = second.End;
            return res;
        }
    }
}
