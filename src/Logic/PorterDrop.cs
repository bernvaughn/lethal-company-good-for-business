using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for where let-go Porter cargo lands. It always falls to real ground and is never left at the carry height.</summary>
    public static class PorterDrop
    {
        /// <summary>A spot more than this above the ground under the slime is not trusted (a ledge of the hull). The ground under the slime is used.</summary>
        public const float LedgeMeters = 0.6f;
        /// <summary>A dropped item more than this above its floor is still in the air.</summary>
        public const float AirMeters = 0.4f;
        /// <summary>Seconds the host waits before it checks that dropped items reached the ground.</summary>
        public const float SafetyNetSeconds = 3f;

        /// <summary>The Y the item rests at: the floor, a small lift, and the item's own vertical offset.</summary>
        public static float RestY(float floorY, float verticalOffset) => floorY + 0.04f + verticalOffset;

        /// <summary>
        /// The fall start and the fall target (heights). The start is the height the item has now (the carry point);
        /// the target is always on the floor, never the carry height.
        /// </summary>
        public static (float startY, float targetY) Target(float carryY, float spotY, float floorY, float verticalOffset)
        {
            _ = spotY;
            return (carryY, RestY(floorY, verticalOffset));
        }

        /// <summary>The floor to use: the ground under the spot, or the ground under the slime when the spot sits on a ledge above it.</summary>
        public static float FloorFor(float spotFloorY, float slimeFloorY) => spotFloorY - slimeFloorY > LedgeMeters ? slimeFloorY : spotFloorY;

        /// <summary>True when a dropped item is still in the air and not held.</summary>
        public static bool StillInAir(float itemY, float floorY, bool held) => !held && itemY - floorY > AirMeters;
    }
}
