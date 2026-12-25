using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Candidate landing spots around a slime for a spat-out item. No Unity types.</summary>
    public static class DropSpots
    {
        public static readonly float[] DefaultRadii = { 0.9f, 1.3f, 1.8f };
        public const int DefaultPerRing = 8;

        /// <summary>(x, z) offsets, nearest ring first. Each ring is spread evenly from the start angle.</summary>
        public static List<(float x, float z)> Candidates(float startAngleDeg, float[]? radii = null, int perRing = DefaultPerRing)
        {
            radii ??= DefaultRadii;
            var list = new List<(float x, float z)>();
            if (perRing <= 0) return list;
            foreach (var r in radii)
            {
                for (int i = 0; i < perRing; i++)
                {
                    double a = (startAngleDeg + 360.0 * i / perRing) * Math.PI / 180.0;
                    list.Add(((float)(Math.Sin(a) * r), (float)(Math.Cos(a) * r)));
                }
            }
            return list;
        }

        public const float Margin = 0.5f;

        /// <summary>Rings that clear a body of this radius: radius + margin, then two wider rings.</summary>
        public static float[] RadiiFor(float bodyRadius)
        {
            float r = Math.Max(0f, bodyRadius) + Margin;
            return new[] { r, r + 0.4f, r + 0.9f };
        }

        /// <summary>True when a floor hit is on the slime's level, not a deck above or below.</summary>
        public static bool IsSameLevel(float floorY, float slimeY, float tolerance = 0.6f)
            => Math.Abs(floorY - slimeY) <= tolerance;
    }
}
