using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A comma-separated list of numbers, one per size stage, for the ability bonuses.
    /// A bigger slime does its job better. Pure logic, no game types.
    /// </summary>
    public static class StageBonus
    {
        public const string DefaultPriceWeightFactors = "1,0.7,0.4,0.1";
        public const string DefaultBeehiveValues = "175,225,275,325";
        public const string DefaultLanternMultipliers = "1,1.4,1.4,1.4";
        public const string DefaultScoutSpeedMultipliers = "1,1.4,1.4,1.4";
        public const string DefaultBatteryCharge = "100,150,200,250";
        public const string DefaultForageCounts = "0,0,2,4";
        public const int TopStage = 3;
        public const float ScoutSpeedMin = 0.01f;

        private static bool TryOne(string part, float min, float max, out float f) =>
            float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f)
            && !float.IsNaN(f) && !float.IsInfinity(f) && f >= min && f <= max;

        /// <summary>Good entries only. No good entry gives the default list.</summary>
        public static float[] Parse(string? text, string defaultText, float min, float max = float.MaxValue)
        {
            var list = new List<float>();
            if (text != null)
                foreach (var part in text.Split(','))
                    if (TryOne(part, min, max, out var f)) list.Add(f);
            if (list.Count > 0) return list.ToArray();
            return text == defaultText ? new[] { Math.Max(min, 1f) } : Parse(defaultText, defaultText, min, max);
        }

        /// <summary>True when the text has at least one entry and every entry is a good number.</summary>
        public static bool IsValid(string? text, float min, float max = float.MaxValue)
        {
            if (text == null) return false;
            foreach (var part in text.Split(','))
                if (!TryOne(part, min, max, out _)) return false;
            return true;
        }

        /// <summary>True when the list has fewer entries than the default list.</summary>
        public static bool IsShort(string? text, string defaultText)
            => text != null && text.Split(',').Length < defaultText.Split(',').Length;

        /// <summary>
        /// Value for a stage. The stage is clamped to 0..3. A stage past the end of a short table
        /// takes the default list's value for that stage.
        /// </summary>
        public static float ForStage(float[] table, float[] defaults, int stage)
        {
            int s = Math.Max(0, Math.Min(stage, TopStage));
            if (table != null && s < table.Length) return table[s];
            if (defaults == null || defaults.Length == 0) return table != null && table.Length > 0 ? table[table.Length - 1] : 1f;
            return defaults[Math.Min(s, defaults.Length - 1)];
        }

        /// <summary>Price factor for the Equipment Slime. A blank list gives the old single factor.</summary>
        public static float PriceFactorFor(string? text, float singleFactor, int stage)
            => string.IsNullOrWhiteSpace(text)
                ? singleFactor
                : ForStage(Parse(text, DefaultPriceWeightFactors, 0f, 10f), Parse(DefaultPriceWeightFactors, DefaultPriceWeightFactors, 0f, 10f), stage);

        /// <summary>Slimed Beehive value. A blank list gives the old single value.</summary>
        public static int BeehiveValueFor(string? text, int singleValue, int stage)
        {
            float v = string.IsNullOrWhiteSpace(text)
                ? singleValue
                : ForStage(Parse(text, DefaultBeehiveValues, ConfigRules.BeehiveValueMin), Parse(DefaultBeehiveValues, DefaultBeehiveValues, 1f), stage);
            return Math.Max(ConfigRules.BeehiveValueMin, (int)Math.Round(v));
        }

        /// <summary>Rest between route hops for a Scout. A higher multiplier is a shorter rest.</summary>
        public static float ScoutPause(float pause, float multiplier)
            => pause / Math.Max(multiplier, ScoutSpeedMin);
    }
}
