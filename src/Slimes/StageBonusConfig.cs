using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>Cached parse of the per-stage bonus lists, so per-frame callers do not parse text.</summary>
    internal static class StageBonusConfig
    {
        private static string? _lanternText, _scoutText;
        private static float[] _lantern = StageBonus.Parse(StageBonus.DefaultLanternMultipliers, StageBonus.DefaultLanternMultipliers, 0f);
        private static float[] _scout = StageBonus.Parse(StageBonus.DefaultScoutSpeedMultipliers, StageBonus.DefaultScoutSpeedMultipliers, StageBonus.ScoutSpeedMin);
        private static readonly float[] LanternDefaults = _lantern;
        private static readonly float[] ScoutDefaults = _scout;

        public static float Lantern(int stage)
        {
            var t = GoodForBusinessPlugin.ModConfig.LanternLightMultiplierPerSizeStage.Value;
            if (t != _lanternText) { _lanternText = t; _lantern = StageBonus.Parse(t, StageBonus.DefaultLanternMultipliers, 0f); }
            return StageBonus.ForStage(_lantern, LanternDefaults, stage);
        }

        /// <summary>1 at the first too-big stage, more above it. See TooBigAbility.</summary>
        public static float GiantBoost(int stage, int firstGiantStage)
        {
            Lantern(stage); // refreshes the cached list
            return TooBigAbility.GiantBoostMultiplier(_lantern, LanternDefaults, stage, firstGiantStage);
        }

        public static float ScoutSpeed(int stage)
        {
            var t = GoodForBusinessPlugin.ModConfig.ScoutSpeedMultiplierPerSizeStage.Value;
            if (t != _scoutText) { _scoutText = t; _scout = StageBonus.Parse(t, StageBonus.DefaultScoutSpeedMultipliers, StageBonus.ScoutSpeedMin); }
            return StageBonus.ForStage(_scout, ScoutDefaults, stage);
        }
    }
}
