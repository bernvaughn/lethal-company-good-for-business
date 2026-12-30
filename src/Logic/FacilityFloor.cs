using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public static class FacilityFloor
    {
        public const float SearchRadius = 1.5f;

        // Keep real support first. A nearby nav mesh must not extend the floor over a gap.
        public static float? Pick(IReadOnlyList<(float y, bool ship)> hits, float expected, float tolerance,
            float? navY = null, float navOffset = 0f)
        {
            float? best = null;
            foreach (var hit in hits)
            {
                float delta = Math.Abs(hit.y - expected);
                if (delta <= tolerance && (!best.HasValue || delta < Math.Abs(best.Value - expected))) best = hit.y;
            }
            if (best.HasValue) return best;
            if (navY.HasValue && navOffset <= 0.1f && Math.Abs(navY.Value - expected) <= Math.Min(tolerance, SearchRadius))
                return navY;
            return null;
        }
    }
}
