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

        /// <summary>The effective table: strictly increasing, one entry per stage.</summary>
        public static float[] Scales
        {
            get
            {
                var t = GoodForBusinessPlugin.ModConfig.SizePerSizeStage.Value;
                int max = MaxStage;
                if (t != _scaleText || _scales.Length != max + 1) { _scaleText = t; _scales = SizeStages.Effective(SizeStages.ParseScales(t), max); }
                return _scales;
            }
        }

        public static int MaxStage => SizeStages.MaxStage(Costs);
        public static int DoorLimit => GoodForBusinessPlugin.ModConfig.DoorLimitStage.Value;
        public static bool IsTooBig(int stage) => SizeStages.IsTooBig(stage, DoorLimit, MaxStage);

        /// <summary>Scale in baby sizes for a creature stage, before the personal factor and the door clamp.</summary>
        public static float StageScale(int stage) => SizeStages.ScaleFor(Scales, stage);

        /// <summary>The draw scale of a full-size slime at a stage.</summary>
        public static float DrawScale(int stage, float personal) => SlimeBody.DrawScale(StageScale(stage), personal);

        /// <summary>The world body radius of a full-size slime at a stage, in metres.</summary>
        public static float WorldRadius(int stage, float personal) => SlimeBody.WorldRadius(StageScale(stage), personal);
    }
}
