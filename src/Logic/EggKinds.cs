using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the slime kind inside an egg, and its scrap value.</summary>
    public static class EggKinds
    {
        /// <summary>The game multiplies scrap values by this (vanilla default).</summary>
        public const float VanillaScrapValueMultiplier = 0.4f;

        /// <summary>Pick a kind. <paramref name="roll"/> is any non-negative random number.</summary>
        public static SlimeType Pick(bool equipmentEnabled, bool beeLoverEnabled, int roll)
        {
            if (equipmentEnabled && beeLoverEnabled)
                return (roll & 1) == 0 ? SlimeType.Equipment : SlimeType.BeeLover;
            if (beeLoverEnabled) return SlimeType.BeeLover;
            return SlimeType.Equipment;
        }

        /// <summary>
        /// Pick a kind by weight. A disabled kind, or a weight of 0 or less, is never picked.
        /// When nothing can be picked the result is None. <paramref name="roll"/> is any non-negative random number.
        /// </summary>
        public static SlimeType Pick(IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> kinds, int roll)
        {
            long total = 0;
            foreach (var k in kinds)
                if (k.Enabled && k.Weight > 0) total += k.Weight;
            if (total <= 0) return SlimeType.None;
            long point = (roll < 0 ? -(long)roll : roll) % total;
            foreach (var k in kinds)
            {
                if (!k.Enabled || k.Weight <= 0) continue;
                if (point < k.Weight) return k.Kind;
                point -= k.Weight;
            }
            return SlimeType.None;
        }

        /// <summary>Kinds an egg can hatch into: enabled with a weight above 0, in table order.</summary>
        public static List<SlimeType> Hatchable(IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> kinds)
        {
            var list = new List<SlimeType>();
            foreach (var k in kinds)
                if (k.Enabled && k.Weight > 0) list.Add(k.Kind);
            return list;
        }

        /// <summary>Pick a hatchable kind with equal chance, ignoring weights. Nothing hatchable gives None.</summary>
        public static SlimeType PickEqual(IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> kinds, int roll)
        {
            var list = Hatchable(kinds);
            if (list.Count == 0) return SlimeType.None;
            long r = roll < 0 ? -(long)roll : roll;
            return list[(int)(r % list.Count)];
        }

        /// <summary>Read a saved value. Returns None for an unknown value.</summary>
        public static SlimeType FromSave(int data)
        {
            switch (data)
            {
                case (int)SlimeType.Equipment: return SlimeType.Equipment;
                case (int)SlimeType.BeeLover: return SlimeType.BeeLover;
                case (int)SlimeType.Medic: return SlimeType.Medic;
                case (int)SlimeType.Lantern: return SlimeType.Lantern;
                case (int)SlimeType.Scout: return SlimeType.Scout;
                case (int)SlimeType.Prospector: return SlimeType.Prospector;
                case (int)SlimeType.Battery: return SlimeType.Battery;
                case (int)SlimeType.Rescue: return SlimeType.Rescue;
                case (int)SlimeType.Porter: return SlimeType.Porter;
                case (int)SlimeType.Scavenger: return SlimeType.Scavenger;
                case (int)SlimeType.Casino: return SlimeType.Casino;
                case (int)SlimeType.Distraction: return SlimeType.Distraction;
                case (int)SlimeType.Cooking: return SlimeType.Cooking;
                case (int)SlimeType.Forager: return SlimeType.Forager;
                default: return SlimeType.None;
            }
        }

        /// <summary>
        /// The raw item min/max value that makes the game show about <paramref name="wanted"/>,
        /// after it applies its scrap value multiplier.
        /// </summary>
        public static int RawScrapValue(int wanted, float multiplier = VanillaScrapValueMultiplier)
        {
            if (wanted < ConfigRules.EggValueMin) wanted = ConfigRules.EggValueMin;
            if (multiplier <= 0f) multiplier = VanillaScrapValueMultiplier;
            int raw = (int)System.Math.Round(wanted / (double)multiplier + 1e-6, System.MidpointRounding.AwayFromZero);
            return raw < 1 ? 1 : raw;
        }
    }
}
