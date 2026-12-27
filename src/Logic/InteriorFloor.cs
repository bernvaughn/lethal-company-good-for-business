using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Picks the floor of a roofed building from the hits of a ray cast down through it. Pure.</summary>
    public static class InteriorFloor
    {
        public const float Slack = 0.3f;

        /// <summary>
        /// The lowest hit at or above the bottom of the band (less a little slack) and not above its top. The roof is above the floor,
        /// and a table top is above it too, so the lowest hit is the floor. False when no hit is in the band.
        /// </summary>
        public static bool Pick(IReadOnlyList<float> hitYs, float bandMin, float bandMax, out float floorY)
        {
            floorY = 0f;
            bool found = false;
            if (hitYs == null) return false;
            foreach (var y in hitYs)
            {
                if (y < bandMin - Slack || y > bandMax) continue;
                if (!found || y < floorY) { floorY = y; found = true; }
            }
            return found;
        }
    }
}
