using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>Cached parse of the size stage config, so per-frame callers do not parse text.</summary>
    internal static class SizeConfig
    {
        private static string? _costText, _scaleText;
        private static int[] _costs = SizeStages.ParseCosts(null);
        private static float[] _scales = SizeStages.ParseScales(null);

        public static int[] Costs
        {
            get
            {
                var t = GoodForBusinessPlugin.ModConfig.StageGrowthCosts.Value;
                if (!ReferenceEquals(t, _costText) && t != _costText) { _costText = t; _costs = SizeStages.ParseCosts(t); }
                return _costs;
            }
        }

        public static float[] Scales
        {
            get
            {
                var t = GoodForBusinessPlugin.ModConfig.SizePerSizeStage.Value;
                if (t != _scaleText) { _scaleText = t; _scales = SizeStages.ParseScales(t); }
                return _scales;
            }
        }

        public static int MaxStage => SizeStages.MaxStage(Costs);
        public static int DoorLimit => GoodForBusinessPlugin.ModConfig.DoorLimitStage.Value;
        public static bool IsTooBig(int stage) => SizeStages.IsTooBig(stage, DoorLimit, MaxStage);

        /// <summary>Scale in baby sizes for a creature stage, before the personal factor and the door clamp.</summary>
        public static float StageScale(int stage) => SizeStages.ScaleFor(Scales, stage);
    }
}
