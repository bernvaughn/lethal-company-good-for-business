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
                var t = Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.StageGrowthCosts);
                if (!ReferenceEquals(t, _costText) && t != _costText) { _costText = t; _costs = SizeStages.ParseCosts(t); }
                return _costs;
            }
        }

        private static string? _kindAllText;
        private static readonly System.Collections.Generic.Dictionary<Core.SlimeType, (string? Text, int[] Costs)> _kindCosts
            = new System.Collections.Generic.Dictionary<Core.SlimeType, (string?, int[])>();

        /// <summary>Stage costs for a kind: its own list, else the all-slimes list. Cached per text.</summary>
        public static int[] CostsFor(Core.SlimeType kind)
        {
            var all = Costs;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (!_kindAllText?.Equals(_costText) ?? true) { _kindCosts.Clear(); _kindAllText = _costText; }
            var own = cfg.KindStageCostText(kind);
            if (_kindCosts.TryGetValue(kind, out var hit) && hit.Text == own) return hit.Costs;
            var res = GrowthCostRules.ResolveStages(own, all, out _);
            _kindCosts[kind] = (own, res);
            return res;
        }

        /// <summary>The effective table: strictly increasing, one entry per stage.</summary>
        public static float[] Scales
        {
            get
            {
                var t = Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.SizePerSizeStage);
                int max = MaxStage;
                if (t != _scaleText || _scales.Length != max + 1) { _scaleText = t; _scales = SizeStages.Effective(SizeStages.ParseScales(t), max); }
                return _scales;
            }
        }

        public static int MaxStage => SizeStages.MaxStage(Costs);
        public static int DoorLimit => Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.DoorLimitStage);
        public static bool IsTooBig(int stage) => SizeStages.IsTooBig(stage, DoorLimit, MaxStage);

        /// <summary>Scale in baby sizes for a creature stage, before the personal factor and the door clamp.</summary>
        public static float StageScale(int stage) => SizeStages.ScaleFor(Scales, stage);

        /// <summary>The draw scale of a full-size slime at a stage.</summary>
        public static float DrawScale(int stage, float personal) => SlimeBody.DrawScale(StageScale(stage), personal);

        /// <summary>The world body radius of a full-size slime at a stage, in metres.</summary>
        public static float WorldRadius(int stage, float personal) => SlimeBody.WorldRadius(StageScale(stage), personal);
    }
}
