namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules for the lower think rate of a slime far from every living player. The host applies it to the idle AI interval only.
    /// Jobs, danger, hits, holds and every per-frame check run as before. Every number is a code constant: there is no setting.
    /// </summary>
    public static class FarRules
    {
        public const float FarMeters = 60f, NearMeters = 55f;
        public const float CheckSeconds = 0.5f;
        /// <summary>A far idle slime runs one AI interval in this many.</summary>
        public const int ThinkEvery = 3;
        public const float MonsterBandFactor = 2f, MonsterBandExtra = 10f;

        /// <summary>
        /// True when the slime is far. It turns far past <see cref="FarMeters"/> and near again under <see cref="NearMeters"/>.
        /// A slime on the ship while a living player is aboard is never far.
        /// </summary>
        public static bool IsFar(bool wasFar, float nearestPlayerMeters, bool aboardWithPlayerAboard)
        {
            if (aboardWithPlayerAboard) return false;
            return wasFar ? nearestPlayerMeters > NearMeters : nearestPlayerMeters > FarMeters;
        }

        /// <summary>
        /// True when this AI interval is skipped. Never for a near slime, a slime whose last interval found something to do,
        /// a slime whose job signals changed, a slime with a monster in the band, or after two skips in a row.
        /// </summary>
        public static bool SkipInterval(bool far, bool lastIntervalIdle, bool signalChanged, float monsterMeters, float turnBack, int skipped)
        {
            if (!far || !lastIntervalIdle || signalChanged) return false;
            if (monsterMeters <= turnBack * MonsterBandFactor + MonsterBandExtra) return false;
            return skipped < ThinkEvery - 1;
        }

        /// <summary>The most intervals a far idle slime waits for a job that no signal shows.</summary>
        public static int WorstDelayIntervals => ThinkEvery;
    }
}
