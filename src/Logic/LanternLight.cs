using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure maths for the light of a Lantern Slime. A bigger slime has a brighter, longer light.</summary>
    public static class LanternLight
    {
        /// <summary>
        /// Intensity and range for a slime. <paramref name="fill"/> is 0 for a baby and 1 for a grown slime.
        /// <paramref name="personalSize"/> scales both. <paramref name="grownMultiplier"/> scales the grown lumen and range before the blend. The results are never negative.
        /// </summary>
        public static (float Intensity, float Range) For(float fill, float personalSize,
            float babyIntensity, float grownIntensity, float babyRange, float grownRange, float grownMultiplier = 1f)
        {
            float m = float.IsNaN(grownMultiplier) || float.IsInfinity(grownMultiplier) ? 1f : Math.Max(0f, grownMultiplier);
            grownIntensity *= m;
            grownRange *= m;
            float f = float.IsNaN(fill) ? 0f : Math.Max(0f, Math.Min(1f, fill));
            float s = SlimeSize.Sanitize(personalSize);
            float intensity = (babyIntensity + (grownIntensity - babyIntensity) * f) * s;
            float range = (babyRange + (grownRange - babyRange) * f) * s;
            return (Math.Max(0f, intensity), Math.Max(0f, range));
        }
    }
}
