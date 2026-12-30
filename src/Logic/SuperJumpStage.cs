using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A trip to a door past the jump limit goes in stages: jump to a point on the route, walk, jump again from nearer.</summary>
    public static class SuperJumpStage
    {
        public const float Margin = 20f;

        private static float Flat((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The farthest route point within maxMeters minus the margin of the start, on a route segment. Null when none is at least 1 m away.</summary>
        public static (float x, float y, float z)? Waypoint((float x, float y, float z) from, IReadOnlyList<(float x, float y, float z)> route, float maxMeters)
        {
            float limit = maxMeters - Margin;
            if (limit < 1f || route == null) return null;
            (float x, float y, float z)? best = null;
            var prev = from;
            foreach (var c in route)
            {
                const int Pieces = 20;
                for (int k = 1; k <= Pieces; k++)
                {
                    float m = k / (float)Pieces;
                    var p = (prev.x + (c.x - prev.x) * m, prev.y + (c.y - prev.y) * m, prev.z + (c.z - prev.z) * m);
                    float f = Flat(from, p);
                    if (f <= limit && f >= 1f) best = p;
                }
                prev = c;
            }
            return best;
        }
    }
}
