using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Personal size factor of one slime. Shown size is stage size times this factor, for the slime's whole life.
    /// The wander story reads <see cref="Bravery"/>. The too-big story reads <see cref="ClampForDoor"/>.
    /// </summary>
    public static class SlimeSize
    {
        public const int VariationMin = 0;
        public const int VariationMax = 50;
        public const int VariationDefault = 20;

        public const float FactorMin = 0.5f;
        public const float FactorMax = 1.5f;
        private const int MaxCode = 101;

        /// <summary>Rolls a factor from 1 - V to 1 + V. Random01 is in 0 to 1. The result is a multiple of 0.01.</summary>
        public static float Roll(int variationPercent, double random01)
        {
            int v = Math.Max(VariationMin, Math.Min(VariationMax, variationPercent));
            double r = double.IsNaN(random01) ? 0.5 : Math.Max(0.0, Math.Min(1.0, random01));
            double percent = 100 - v + 2.0 * v * r;
            return Sanitize((float)(Math.Round(percent) / 100.0));
        }

        /// <summary>Code 0 means no factor saved. Codes 1 to 101 mean 0.50 to 1.50.</summary>
        public static int Encode(float factor)
        {
            float f = Sanitize(factor);
            int code = (int)Math.Round((f - FactorMin) * 100f) + 1;
            return Math.Max(1, Math.Min(MaxCode, code));
        }

        public static float Decode(int code)
        {
            if (code <= 0) return 1f;
            if (code > MaxCode) code = MaxCode;
            return (float)Math.Round(FactorMin + (code - 1) / 100.0, 2);
        }

        /// <summary>NaN, zero and negative give 1. Anything else is clamped to the valid range.</summary>
        public static float Sanitize(float f)
        {
            if (float.IsNaN(f) || f <= 0f) return 1f;
            return Math.Max(FactorMin, Math.Min(FactorMax, f));
        }

        /// <summary>
        /// Stage bravery times the factor, never above the next stage's plain bravery
        /// and never below the previous stage's plain bravery.
        /// </summary>
        public static float Bravery(IReadOnlyList<float> stageBravery, int stage, float factor)
        {
            if (stageBravery == null || stageBravery.Count == 0) return 0f;
            int s = Math.Max(0, Math.Min(stageBravery.Count - 1, stage));
            float value = stageBravery[s] * Sanitize(factor);
            if (s + 1 < stageBravery.Count) value = Math.Min(value, stageBravery[s + 1]);
            if (s - 1 >= 0) value = Math.Max(value, stageBravery[s - 1]);
            return value;
        }

        /// <summary>
        /// Keeps the picture honest about the door. A stage that fits looks narrower than the door.
        /// The too-big stage looks wider. A door width of 0 or less means unknown.
        /// </summary>
        public static float ClampForDoor(float shownWidth, bool fitsByStage, float doorWidth, float margin = 0.05f)
        {
            if (doorWidth <= 0f) return shownWidth;
            return fitsByStage
                ? Math.Min(shownWidth, doorWidth * (1f - margin))
                : Math.Max(shownWidth, doorWidth * (1f + margin));
        }
    }
}
