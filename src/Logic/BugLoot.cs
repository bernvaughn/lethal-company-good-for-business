namespace GoodForBusiness.Logic
{
    /// <summary>When a hoarding bug may take a baby slime as loot.</summary>
    public static class BugLoot
    {
        public const float AlarmPitch = 1.4f;
        public const float AlarmVolume = 1f;

        // Keep nest loot visible to theft checks, but out of the bugs' search list.
        public static (bool GrabbableToEnemies, bool InSearchList) State(bool enabled, bool ship,
            bool elevator, bool grown, bool captured, bool inOwnNest)
        {
            bool eligible = CanTake(enabled || inOwnNest, ship, elevator, grown, captured);
            return (eligible, eligible && !inOwnNest);
        }

        /// <summary>
        /// A baby is loot only when the option is on and it is not on the ship, not grown and not captured.
        /// A grown slime is a creature, never an item, so it is never taken.
        /// </summary>
        public static bool CanTake(bool enabled, bool inShipRoom, bool inElevator, bool grown, bool captured)
            => enabled && !inShipRoom && !inElevator && !grown && !captured;
    }
}
