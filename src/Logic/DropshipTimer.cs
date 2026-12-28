using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Reads how long a landed dropship stays from the game's own Update code. Pure: it gets a flat list of IL (opcode name, operand).</summary>
    public static class DropshipTimer
    {
        public const float FallbackSeconds = 30f;

        /// <summary>
        /// The smallest number that the code compares with <c>shipTimer</c>. Vanilla compares with 40 (wait to land) and 30 (stay landed),
        /// so the smallest is the stay time. Null when the pattern is not there.
        /// </summary>
        public static float? LeaveSeconds(IReadOnlyList<(string op, object? operand)> il)
        {
            float? best = null;
            for (int i = 0; i < il.Count; i++)
            {
                if (!il[i].op.StartsWith("ldfld") || il[i].operand == null || !(il[i].operand!.ToString() ?? "").Contains("shipTimer")) continue;
                for (int j = i + 1; j < il.Count && j <= i + 3; j++)
                {
                    if (il[j].op != "ldc.r4" || !(il[j].operand is float v) || v < 5f) continue;
                    if (!best.HasValue || v < best.Value) best = v;
                    break;
                }
            }
            return best;
        }

        /// <summary>The time to trust: a shorter observed stay beats the read one.</summary>
        public static float Effective(float? read, float? observed)
        {
            float v = read ?? FallbackSeconds;
            return observed.HasValue && observed.Value > 0f && observed.Value < v ? observed.Value : v;
        }
    }
}
