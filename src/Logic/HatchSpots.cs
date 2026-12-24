using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure spot math for slimes that hatch from eggs held by one player.</summary>
    public static class HatchSpots
    {
        public const float Step = 0.4f;
        public const float MinDistance = 0.3f;

        /// <summary>Index 0 is the centre. Ring r holds 6*r spots at radius r*step.</summary>
        public static (float X, float Z) Offset(int index, float step)
        {
            if (index <= 0) return (0f, 0f);
            int ring = 1;
            int start = 1;
            while (index >= start + 6 * ring)
            {
                start += 6 * ring;
                ring++;
            }
            int count = 6 * ring;
            double angle = 2.0 * Math.PI * (index - start) / count;
            float radius = ring * step;
            return ((float)(Math.Cos(angle) * radius), (float)(Math.Sin(angle) * radius));
        }

        public static bool IsFarEnough((float X, float Z) spot, IEnumerable<(float X, float Z)> used, float minDist)
        {
            foreach (var u in used)
            {
                float dx = u.X - spot.X, dz = u.Z - spot.Z;
                if (dx * dx + dz * dz < minDist * minDist) return false;
            }
            return true;
        }
    }
}
