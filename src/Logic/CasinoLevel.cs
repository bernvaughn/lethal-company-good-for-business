using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>A place where the casino floor changes level: a foot cell on the lower floor and a top cell on the upper floor.</summary>
    public readonly struct LevelCrossing
    {
        public readonly (float x, float y, float z) Low, High;
        public LevelCrossing((float x, float y, float z) low, (float x, float y, float z) high) { Low = low; High = high; }
        public float Rise => High.y - Low.y;
    }

    /// <summary>Pure rules for moving between the floor levels inside the casino. A plain hop climbs 0.3 m at most; more is a short jump.</summary>
    public static class CasinoLevel
    {
        /// <summary>A low railing is not a wall for a hop when its top is at most this far above the start floor.</summary>
        public const float LowRailMaxMeters = 1.0f;

        /// <summary>True when a hop inside the casino may pass over this collider: it is a low railing (Railing_low) no higher than a hop clears.</summary>
        public static bool HopClearsRail(string? name, float topY, float floorY)
            => name != null && name.StartsWith("Railing_low", StringComparison.Ordinal) && topY - floorY <= LowRailMaxMeters;

        /// <summary>A height difference above this between the slime and its goal is a level change.</summary>
        public const float StepTolerance = 0.5f;
        public const float MinRise = 0.5f;
        public const float MaxRise = 1.5f;
        public const float MaxFlat = 2.5f;
        /// <summary>The slime jumps when it is within this flat distance of the foot.</summary>
        public const float JumpFromMeters = 1.2f;

        public static bool FlatFloorPiece(float height, float top, float foot)
            => height <= 0.05f && Math.Abs(top - foot) <= 0.3f;

        /// <summary>Land a body radius past the edge, on whichever side the slime is crossing to.</summary>
        public static IEnumerable<(float x, float z)> LandingCandidates((float x, float y, float z) foot,
            (float x, float y, float z) top, float radius)
        {
            float length = Flat(foot, top);
            if (length < 0.001f) yield break;
            float dx = (top.x - foot.x) / length, dz = (top.z - foot.z) / length;
            for (float d = radius + 0.2f; d <= radius + 2.5f; d += 0.5f)
                foreach (int side in new[] { 0, -1, 1 })
                    yield return (top.x + dx * d - dz * side, top.z + dz * d + dx * side);
        }

        public static bool NeedsChange(float fromY, float goalY) => Math.Abs(goalY - fromY) > StepTolerance;

        /// <summary>
        /// Every pair of floor cells where a lower and a higher floor lie within MaxFlat metres of each other and the rise is MinRise..MaxRise.
        /// Each lower cell gives its nearest such upper cell once.
        /// </summary>
        public static List<LevelCrossing> Crossings(IReadOnlyList<(float x, float y, float z)> cells)
        {
            var list = new List<LevelCrossing>();
            foreach (var lo in cells)
            {
                bool found = false;
                (float x, float y, float z) best = default;
                float bestD = float.MaxValue;
                foreach (var hi in cells)
                {
                    float rise = hi.y - lo.y;
                    if (rise < MinRise || rise > MaxRise) continue;
                    float d = Flat(lo, hi);
                    if (d > MaxFlat || d >= bestD) continue;
                    bestD = d; best = hi; found = true;
                }
                if (found) list.Add(new LevelCrossing(lo, best));
            }
            return list;
        }

        /// <summary>
        /// The best crossing index: the least walk to the foot plus the least walk from the top to the goal. The foot is the cell on the slime's side.
        /// Skips refused indexes. Returns -1 when none is left.
        /// </summary>
        public static int Choose(IReadOnlyList<LevelCrossing> crossings, (float x, float y, float z) pos, (float x, float y, float z) goal, ISet<int>? refused = null,
            CasinoStallMemory? stalls = null, float radius = 0f)
        {
            bool up = goal.y > pos.y;
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < crossings.Count; i++)
            {
                if (refused != null && refused.Contains(i)) continue;
                var foot = up ? crossings[i].Low : crossings[i].High;
                var top = up ? crossings[i].High : crossings[i].Low;
                if (stalls != null && (stalls.RoutesThrough((pos.x, pos.z), (foot.x, foot.z), radius)
                    || stalls.RoutesThrough((top.x, top.z), (goal.x, goal.z), radius))) continue;
                float cost = Flat(pos, foot) + Flat(top, goal);
                if (cost < bestCost) { bestCost = cost; best = i; }
            }
            return best;
        }

        public static string UsedLine((float x, float y, float z) from, (float x, float y, float z) to, float rise, int index, int count) =>
            string.Format(CultureInfo.InvariantCulture, "level change by jump from ({0:0.0}, {1:0.0}, {2:0.0}) to ({3:0.0}, {4:0.0}, {5:0.0}), rise {6:0.0} m, crossing {7} of {8}",
                from.x, from.y, from.z, to.x, to.y, to.z, rise, index + 1, count);

        private static float Flat((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>One place to watch a game from, for the line-of-sight fallback.</summary>
    public readonly struct SightCand
    {
        public readonly float X, Z, FromGame;
        public readonly bool Sight;
        public SightCand(float x, float z, float fromGame, bool sight) { X = x; Z = z; FromGame = fromGame; Sight = sight; }
    }

    /// <summary>Pure rules for the fallback watch spot when the slime cannot reach the player's game.</summary>
    public static class CasinoSight
    {
        /// <summary>After this long without reaching the spot the slime watches from where it can see the game.</summary>
        public const float FallbackSeconds = 15f;

        /// <summary>The nearest-to-game candidate with sight, first inside the watch distance, else any. -1 when none has sight.</summary>
        public static int Choose(IReadOnlyList<SightCand> cands, float watchMeters)
        {
            int best = -1, bestIn = -1;
            for (int i = 0; i < cands.Count; i++)
            {
                if (!cands[i].Sight) continue;
                if (best < 0 || cands[i].FromGame < cands[best].FromGame) best = i;
                if (cands[i].FromGame <= watchMeters && (bestIn < 0 || cands[i].FromGame < cands[bestIn].FromGame)) bestIn = i;
            }
            return bestIn >= 0 ? bestIn : best;
        }
    }
}
