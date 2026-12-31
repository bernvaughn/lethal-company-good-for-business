using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The opaque emissive core drawn inside an additive beam, so fog can shorten the beam but not remove it. Pure.</summary>
    public static class GlowCore
    {
        public const float ThinWidth = 0.15f;
        public const float WideShare = 0.35f;
        public const float MinLevel = 1f;

        /// <summary>A beam of 0.15 m or less keeps its width. A wider one gets 0.35 of it.</summary>
        public static float Width(float beamWidth)
        {
            if (beamWidth <= 0f) return 0f;
            return beamWidth <= ThinWidth ? beamWidth : beamWidth * WideShare;
        }

        /// <summary>The core never goes dark while the beam is on.</summary>
        public static float Level(float level) => Math.Max(level, MinLevel);
    }
}
