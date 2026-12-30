namespace GoodForBusiness.Logic
{
    /// <summary>
    /// When no trip can start at the moment of death, the death is checked again a few times during the landing.
    /// A Scavenger may come free or land later.
    /// </summary>
    public static class ScavengerDeathRetry
    {
        public const float RetrySeconds = 20f;
        public const int MaxRetries = 6;

        /// <summary>The time of retry number tries+1.</summary>
        public static float NextAt(float firstReportAt, int tries) => firstReportAt + RetrySeconds * (tries + 1);

        public static bool Due(float firstReportAt, int tries, float now) =>
            tries < MaxRetries && now >= NextAt(firstReportAt, tries);
    }
}
