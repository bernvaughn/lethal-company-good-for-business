using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>Which rule picked the place of the Casino Slime's chips bag.</summary>
    public enum ChipSpotRule { None = 0, Inside = 1, TopStep = 2, DoorPoint = 3 }

    /// <summary>One place to try for the chips bag.</summary>
    public readonly struct ChipCandidate
    {
        public readonly float X, Z;
        public readonly ChipSpotRule Rule;
        public ChipCandidate(float x, float z, ChipSpotRule rule) { X = x; Z = z; Rule = rule; }
    }

    /// <summary>Why candidates were refused. For the log.</summary>
    public sealed class ChipTally
    {
        public int NoGround, LowGround, Slime, Other;
        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "no ground {0}, low ground {1}, slime {2}, other {3}", NoGround, LowGround, Slime, Other);
    }

    /// <summary>
    /// Where a too-big Casino Slime's chips bag lands: on the casino floor just inside the door, else on the top step at the door.
    /// Never on the lower ground in front of the steps, never under a slime, never under a floor. No Unity types.
    /// </summary>
    public static class CasinoChipSpot
    {
        public const float SlimeMargin = 0.5f;
        public const float HeightTolerance = 0.4f;
        public const float WalkableNormalY = 0.7f;
        public const float SettleTolerance = 0.1f;

        private static readonly float[] InsideDepths = { 1.0f, 1.5f, 2.0f };
        private static readonly float[] InsideSides = { 0.9f, 1.3f };
        private static readonly float[] StepDepths = { 0.4f, 0.8f };

        /// <summary>
        /// Ordered places to try. The normal points out of the door. Inside points come first (nearer before further, the slime's side first),
        /// then top-step points.
        /// </summary>
        public static List<ChipCandidate> Candidates((float x, float z) center, (float x, float z) normal, float doorWidth, (float x, float z) slime)
        {
            var list = new List<ChipCandidate>();
            float nx = normal.x, nz = normal.z;
            float len = (float)Math.Sqrt(nx * nx + nz * nz);
            if (len < 1e-4f) return list;
            nx /= len; nz /= len;
            float lx = -nz, lz = nx;
            float side = (slime.x - center.x) * lx + (slime.z - center.z) * lz >= 0f ? 1f : -1f;
            foreach (float d in InsideDepths)
                foreach (float lat in InsideSides)
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? side : -side;
                        list.Add(new ChipCandidate(center.x - nx * d + lx * lat * s, center.z - nz * d + lz * lat * s, ChipSpotRule.Inside));
                    }
            float stepLat = Math.Max(0.3f, Math.Min(0.9f, doorWidth / 2f - 0.3f));
            foreach (float d in StepDepths)
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? side : -side;
                    list.Add(new ChipCandidate(center.x + nx * d + lx * stepLat * s, center.z + nz * d + lz * stepLat * s, ChipSpotRule.TopStep));
                }
            return list;
        }

        /// <summary>Distance from the point to the nearest slime body edge. Infinity with no slimes.</summary>
        public static float NearestSlime((float x, float z) p, IEnumerable<(float x, float z, float r)> slimes)
        {
            float best = float.PositiveInfinity;
            foreach (var s in slimes)
            {
                float dx = p.x - s.x, dz = p.z - s.z;
                best = Math.Min(best, (float)Math.Sqrt(dx * dx + dz * dz) - s.r);
            }
            return best;
        }

        /// <summary>The point is at least radius + margin from every slime centre.</summary>
        public static bool ClearOfSlimes((float x, float z) p, IEnumerable<(float x, float z, float r)> slimes, float margin = SlimeMargin)
            => NearestSlime(p, slimes) >= margin - 1e-4f;

        /// <summary>
        /// The first candidate with ground at the height of the door floor that is clear of every slime. Ground below the door floor is always
        /// refused. Returns false (rule None) when none passes.
        /// </summary>
        public static bool Choose(IList<ChipCandidate> cands, Func<ChipCandidate, float?> groundY, float doorFloorY,
            IReadOnlyCollection<(float x, float z, float r)> slimes, out ChipCandidate pick, out float pickY, out ChipTally tally,
            Func<ChipCandidate, bool>? accept = null)
        {
            tally = new ChipTally();
            pick = default;
            pickY = 0f;
            foreach (var c in cands)
            {
                var y = groundY(c);
                if (!y.HasValue) { tally.NoGround++; continue; }
                if (y.Value < doorFloorY - HeightTolerance) { tally.LowGround++; continue; }
                if (y.Value > doorFloorY + HeightTolerance) { tally.Other++; continue; }
                if (!ClearOfSlimes((c.X, c.Z), slimes)) { tally.Slime++; continue; }
                if (accept != null && !accept(c)) { tally.Other++; continue; }
                pick = c;
                pickY = y.Value;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The visible surface of a column. Hits are every solid hit (a ray down from startY plus a ray up). A walkable hit faces up and lies under
        /// startY. A hit with any other hit within 2 m above it is under a floor or step and is refused. The highest walkable surface wins.
        /// </summary>
        public static bool PickSurface(IReadOnlyList<(float y, float normalY)> hits, float startY, out float y, float clearAbove = 2f)
        {
            y = 0f;
            bool found = false;
            for (int i = 0; i < hits.Count; i++)
            {
                var h = hits[i];
                if (h.normalY <= WalkableNormalY || h.y >= startY) continue;
                bool covered = false;
                for (int j = 0; j < hits.Count && !covered; j++)
                {
                    if (j == i) continue;
                    float above = hits[j].y - h.y;
                    covered = above > 0.05f && above <= clearAbove;
                }
                if (covered) continue;
                if (!found || h.y > y) { y = h.y; found = true; }
            }
            return found;
        }

        /// <summary>The bag sits more than 0.1 m under the visible surface, or it is still falling.</summary>
        public static bool SettledWrong(float bagY, float surfaceY, bool stillFalling)
            => stillFalling || bagY < surfaceY - SettleTolerance;

        public static string RuleName(ChipSpotRule rule) => rule switch
        {
            ChipSpotRule.Inside => "inside",
            ChipSpotRule.TopStep => "top step",
            ChipSpotRule.DoorPoint => "door point",
            _ => "none",
        };

        public static string LogLine(ChipSpotRule rule, (float x, float y, float z) p, float nearestSlime)
            => string.Format(CultureInfo.InvariantCulture, "chips bag spot ({0}): ({1:0.0}, {2:0.0}, {3:0.0}), nearest slime {4}",
                RuleName(rule), p.x, p.y, p.z, float.IsInfinity(nearestSlime) ? "none" : nearestSlime.ToString("0.0", CultureInfo.InvariantCulture) + " m");

        public static string TipText(ChipSpotRule rule) => rule == ChipSpotRule.TopStep
            ? "Your Casino Slime left a bag of chips on the top step of the casino entrance."
            : "Your Casino Slime left a bag of chips inside the casino entrance.";
    }
}
