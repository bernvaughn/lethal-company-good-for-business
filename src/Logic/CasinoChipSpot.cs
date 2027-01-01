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
        public int NoGround, LowGround, Slime, Item, Other;
        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "no ground {0}, low ground {1}, slime {2}, item {3}, other {4}", NoGround, LowGround, Slime, Item, Other);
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

        /// <summary>Half the width of a bag (the 0.3 m sphere the spot check tests).</summary>
        public const float BagRadius = 0.3f;
        /// <summary>The gap between the edges of two bags.</summary>
        public const float BagGap = 0.5f;
        /// <summary>The distance between the centres of two bags.</summary>
        public const float Spacing = 2f * BagRadius + BagGap;
        private const int SlotsPerSide = 4;

        private static readonly float[] InsideDepths = { 1.0f, 1.5f, 2.0f };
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
            float laneHalf = Math.Max(1f, doorWidth / 2f);
            foreach (float d in InsideDepths)
                for (int i = 0; i < SlotsPerSide; i++)
                {
                    float lat = laneHalf + BagRadius + i * Spacing;
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? side : -side;
                        list.Add(new ChipCandidate(center.x - nx * d + lx * lat * s, center.z - nz * d + lz * lat * s, ChipSpotRule.Inside));
                    }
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

        /// <summary>The point keeps a bag gap from the edge of every taken spot (an item or a bag).</summary>
        public static bool ClearOfItems((float x, float z) p, IEnumerable<(float x, float z, float r)>? taken)
        {
            if (taken == null) return true;
            foreach (var t in taken)
            {
                float dx = p.x - t.x, dz = p.z - t.z;
                if (Math.Sqrt(dx * dx + dz * dz) < t.r + BagRadius + BagGap - 1e-4f) return false;
            }
            return true;
        }

        /// <summary>Nearest distance from the point to the edge of a taken spot. Infinity with none.</summary>
        public static float NearestItem((float x, float z) p, IEnumerable<(float x, float z, float r)>? taken)
            => taken == null ? float.PositiveInfinity : NearestSlime(p, taken);

        /// <summary>
        /// Fallback slots, in order: the door inside point, then left and right of it along the door, then a second row deeper inside.
        /// Any index gives a slot, so any number of bags get their own place, a gap apart.
        /// </summary>
        public static List<(float x, float z)> FallbackSlots((float x, float z) inside, (float x, float z) normal, int count)
        {
            var list = new List<(float x, float z)>();
            float nx = normal.x, nz = normal.z;
            float len = (float)Math.Sqrt(nx * nx + nz * nz);
            if (len < 1e-4f) { nx = 1f; nz = 0f; len = 1f; }
            nx /= len; nz /= len;
            float lx = -nz, lz = nx;
            const int perRow = 2 * SlotsPerSide + 1;
            for (int i = 0; i < count; i++)
            {
                int row = i / perRow, col = i % perRow;
                int step = (col + 1) / 2 * (col % 2 == 1 ? 1 : -1); // 0, 1, -1, 2, -2 ...
                float lat = step * Spacing, depth = row * Spacing;
                list.Add((inside.x - nx * depth + lx * lat, inside.z - nz * depth + lz * lat));
            }
            return list;
        }

        /// <summary>
        /// The first fallback slot with ground at the door height that is clear of every taken spot. With none, the slot numbered by how many
        /// bags are already placed, so bags stay apart. Returns the slot index.
        /// </summary>
        public static int ChooseFallback(IList<(float x, float z)> slots, Func<(float x, float z), float?> groundY, float doorFloorY,
            IReadOnlyCollection<(float x, float z, float r)> taken, int reserved, out float pickY)
        {
            pickY = doorFloorY;
            for (int i = 0; i < slots.Count; i++)
            {
                var y = groundY(slots[i]);
                if (!y.HasValue || Math.Abs(y.Value - doorFloorY) > HeightTolerance) continue;
                if (!ClearOfItems(slots[i], taken)) continue;
                pickY = y.Value;
                return i;
            }
            return Math.Min(Math.Max(0, reserved), slots.Count - 1);
        }

        /// <summary>
        /// The first candidate with ground at the height of the door floor that is clear of every slime. Ground below the door floor is always
        /// refused. Returns false (rule None) when none passes.
        /// </summary>
        public static bool Choose(IList<ChipCandidate> cands, Func<ChipCandidate, float?> groundY, float doorFloorY,
            IReadOnlyCollection<(float x, float z, float r)> slimes, out ChipCandidate pick, out float pickY, out ChipTally tally,
            Func<ChipCandidate, bool>? accept = null, IReadOnlyCollection<(float x, float z, float r)>? taken = null)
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
                if (!ClearOfItems((c.X, c.Z), taken)) { tally.Item++; continue; }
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

        public static string LogLine(ChipSpotRule rule, (float x, float y, float z) p, float nearestSlime, float nearestItem = float.PositiveInfinity)
            => string.Format(CultureInfo.InvariantCulture, "chips bag spot ({0}): ({1:0.0}, {2:0.0}, {3:0.0}), nearest slime {4}, nearest item {5}",
                RuleName(rule), p.x, p.y, p.z, Meters(nearestSlime), Meters(nearestItem));

        private static string Meters(float m) => float.IsInfinity(m) ? "none" : m.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        public static string TipText(ChipSpotRule rule) => rule == ChipSpotRule.TopStep
            ? "Your Casino Slime left a bag of chips on the top step of the casino entrance."
            : "Your Casino Slime left a bag of chips inside the casino entrance.";
    }
}
