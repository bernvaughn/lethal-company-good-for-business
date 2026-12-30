using System;
using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Bugs can move nests, and several bugs can share one nest.</summary>
    public sealed class NestRollBook
    {
        private readonly HashSet<ulong> _bugs = new HashSet<ulong>();
        private readonly List<(float x, float y, float z)> _nests = new List<(float, float, float)>();

        public bool TryClaim(ulong bugId, (float x, float y, float z) nest, out bool nestTaken)
        {
            nestTaken = false;
            if (!_bugs.Add(bugId)) return false;
            foreach (var other in _nests)
            {
                float dx = other.x - nest.x, dy = other.y - nest.y, dz = other.z - nest.z;
                if (dx * dx + dy * dy + dz * dz <= NestBaby.SameNestDistance * NestBaby.SameNestDistance)
                {
                    nestTaken = true;
                    return true;
                }
            }
            _nests.Add(nest);
            return true;
        }

        public void Clear()
        {
            _bugs.Clear();
            _nests.Clear();
        }
    }

    public static class NestBaby
    {
        public const int DefaultChance = 35;
        public const float SameNestDistance = 1f;
        public const float SpotRadius = 1.5f;
        public const float OwnNestRadius = 2f;

        public static (SlimeType Kind, string Result) Decide(int chance, bool nestTaken, int roll,
            IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> kinds, int kindRoll)
        {
            if (chance <= 0) return (SlimeType.None, "chance 0");
            if (nestTaken) return (SlimeType.None, "nest already rolled");
            if (roll >= chance) return (SlimeType.None, "miss");
            var kind = EggKinds.Pick(kinds, kindRoll);
            return (kind, kind == SlimeType.None ? "no kind enabled" : "hit");
        }

        public static (float x, float y, float z)? FirstClear((float x, float y, float z) nest,
            Func<float, float, (float x, float y, float z)?> probe)
        {
            var candidates = ClearSpots.Candidates((nest.x, nest.z), ClearSpots.Step, SpotRadius,
                (nest.x - SpotRadius, nest.z - SpotRadius), (nest.x + SpotRadius, nest.z + SpotRadius),
                0f, null, 0f, ClearSpots.Step);
            foreach (var point in candidates)
            {
                if (!InRing(point.x - nest.x, point.z - nest.z)) continue;
                // Sampling the walk map can move the point back onto the pile or beyond the ring.
                if (probe(point.x, point.z) is not { } floor) continue;
                if (InRing(floor.x - nest.x, floor.z - nest.z) && Math.Abs(floor.y - nest.y) <= 1f)
                    return floor;
            }
            return null;
        }

        private static bool InRing(float dx, float dz)
        {
            float squared = dx * dx + dz * dz;
            return squared >= ClearSpots.Step * ClearSpots.Step && squared <= SpotRadius * SpotRadius;
        }

        public static string LogLine(ulong bugId, (float x, float y, float z) nest, int chance,
            string result, SlimeType kind, (float x, float y, float z)? spot)
        {
            string prefix = FormattableString.Invariant($"Nest baby: bug {bugId}, nest ({nest.x:F2}, {nest.y:F2}, {nest.z:F2}), chance {chance}%");
            if (spot is not { } p) return $"{prefix}, no baby ({result})";
            return FormattableString.Invariant($"{prefix}, {result}, {kind} at ({p.x:F2}, {p.y:F2}, {p.z:F2})");
        }
    }
}
