using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The four phases of a Bee Lover trip. The host writes it, every peer reads it.</summary>
    public enum BeeTripPhase { Home = 0, Leaving = 1, Away = 2, Returning = 3 }

    /// <summary>Pure rules for the Bee Lover trip: what is shown, what is off, where it flies and what the crew is told.</summary>
    public static class BeeTrip
    {
        public const string TipHeader = "Bee Lover Slime";
        public const string LeaveTip = "The Bee Lover Slime has gone after a hive.";
        public const float AwayMeters = 30f;
        public const float AwayLift = 12f;

        public static bool IsAway(BeeTripPhase phase) => phase != BeeTripPhase.Home;
        public static bool Hidden(BeeTripPhase phase) => phase == BeeTripPhase.Away;
        public static bool PromptOn(BeeTripPhase phase) => phase == BeeTripPhase.Home;
        public static bool CollidersOn(BeeTripPhase phase) => phase == BeeTripPhase.Home;

        /// <summary>The trip must end now: the ship is leaving, or it is not on the ground.</summary>
        public static bool EarlyReturn(bool shipIsLeaving, bool shipHasLanded) => shipIsLeaving || !shipHasLanded;

        /// <summary>
        /// A point <see cref="AwayMeters"/> from the origin along the flat hive direction, lifted so it reads as flying off.
        /// A zero direction uses the fallback (the lane out from the door).
        /// </summary>
        public static (float x, float y, float z) AwayPoint((float x, float y, float z) origin, (float x, float z) hiveDir,
            (float x, float z) fallbackDir, float distance = AwayMeters, float lift = AwayLift)
        {
            var d = Normalize(hiveDir);
            if (d.x == 0f && d.z == 0f) d = Normalize(fallbackDir);
            if (d.x == 0f && d.z == 0f) d = (1f, 0f);
            return (origin.x + d.x * distance, origin.y + lift, origin.z + d.z * distance);
        }

        private static (float x, float z) Normalize((float x, float z) v)
        {
            float len = (float)Math.Sqrt(v.x * v.x + v.z * v.z);
            return len < 1e-4f ? (0f, 0f) : (v.x / len, v.z / len);
        }

        /// <summary>The HUD tip for a trip event, or null when <paramref name="showTripTips"/> is off.</summary>
        public static string? TipFor(bool leaving, int spat, bool showTripTips)
        {
            if (!showTripTips) return null;
            return leaving ? LeaveTip : ReturnTip(spat);
        }

        public static string ReturnTip(int spat)
        {
            if (spat <= 0) return "The Bee Lover Slime is back without a beehive.";
            return spat == 1 ? "The Bee Lover Slime is back with a Slimed Beehive." : $"The Bee Lover Slime is back with {spat} Slimed Beehives.";
        }
    }
}
