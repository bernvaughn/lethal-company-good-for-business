using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A slime may jump down from an upper floor to the floor below, over the rail, instead of using the stairs.
    /// This picks the landing. The game supplies the checks that need physics (players, slimes, furniture, the arc). No Unity types.
    /// Jumping up is not done: a rise of 5 m does not fit the hop animation.
    /// </summary>
    public static class FloorJump
    {
        public const float MinDrop = 2f;
        public const float MinFlat = 1f;
        public const float MaxFlat = 4f;
        public const int MaxChecks = 24;

        /// <summary>True when the route ends well below the slime, so the stairs would take a long walk.</summary>
        public static bool RouteLeadsDown(float fromY, float routeEndY) => routeEndY <= fromY - MinDrop;

        /// <summary>
        /// The landing nearest the goal (flat) among the candidates that are far enough below and near enough across, and that the check accepts.
        /// Returns -1 when none. At most MaxChecks candidates go to the check.
        /// </summary>
        public static int Pick(IReadOnlyList<(float x, float y, float z)> candidates, (float x, float y, float z) from, (float x, float z) goal,
            Func<(float x, float y, float z), bool> accept)
        {
            var order = new List<(float d, int i)>();
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (from.y - c.y < MinDrop) continue;
                float fx = c.x - from.x, fz = c.z - from.z;
                float flat = (float)Math.Sqrt(fx * fx + fz * fz);
                if (flat < MinFlat || flat > MaxFlat) continue;
                float gx = c.x - goal.x, gz = c.z - goal.z;
                order.Add(((float)Math.Sqrt(gx * gx + gz * gz), i));
            }
            order.Sort((a, b) => a.d.CompareTo(b.d));
            for (int k = 0; k < order.Count && k < MaxChecks; k++)
                if (accept(candidates[order[k].i])) return order[k].i;
            return -1;
        }

        /// <summary>The top of the arc above the higher end: enough to clear a rail.</summary>
        public static float Peak(float drop) => 1.6f + Math.Min(1f, drop * 0.1f);

        public static float Duration(float flat, float drop) => 0.7f + 0.08f * flat + 0.03f * drop;

        /// <summary>The height of the arc at t (0..1) above the straight line from start to landing. Matches the hop arc.</summary>
        public static float ArcHeight(float t, float peak) => 4f * t * (1f - t) * peak;
    }
}
