namespace GoodForBusiness.Logic
{
    /// <summary>Why a slime did the happy dance. The numbers match the public API enum.</summary>
    public enum DanceReason
    {
        ItemMade = 0,
        // 1 was ProspectorDone. Never reuse it.
        MedicBite = 2,
        ScoutReachedMain = 3,
        BeehiveFound = 4,
        LanternInside = 5,
        GrewStage = 6,
        BecameGrown = 7,
        Rescued = 8,
        CasinoJackpot = 9,
        AteFromMedic = 10,
        Distracting = 11,
        LandedOnMoon = 12,
        ScoutUnlockedDoor = 13
    }

    /// <summary>Rules for the happy dance on an ability. Pure logic, no Unity types.</summary>
    public static class Celebration
    {
        public const float SoundGapSeconds = 10f;

        /// <summary>The scared and hurt faces win: no dance starts while one shows.</summary>
        public static bool CanStart(SlimeEmotion current) => current != SlimeEmotion.Scared && current != SlimeEmotion.Hurt;

        /// <summary>A new trigger restarts the timer. Dances do not stack.</summary>
        public static float Until(float now, float seconds) => now + seconds;

        /// <summary>True when the slime sound may play again.</summary>
        public static bool SoundDue(float now, float lastPlayed, float gap = SoundGapSeconds) => now - lastPlayed >= gap;

        public static string LogLine(string kindName, DanceReason reason, float seconds) =>
            $"{kindName} happy dance ({reason}, {seconds:0} s).";
    }
}
