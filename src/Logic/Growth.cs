using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Growth maths. A slime keeps a whole total of scrap fed, so a config change never loses progress.</summary>
    public static class Growth
    {
        /// <summary>Adds scrap value to the total fed. Ignores zero and negative scrap. Clamps at int.MaxValue.</summary>
        public static int AddFed(int fed, int scrapValue)
        {
            if (fed < 0) fed = 0;
            if (scrapValue <= 0) return fed;
            long sum = (long)fed + scrapValue;
            return sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        /// <summary>True when the total fed reaches the cost. A cost below 1 counts as 1.</summary>
        public static bool IsGrown(int fed, int cost)
        {
            if (cost < 1) cost = 1;
            return fed >= cost;
        }

        public static int CostFor(SlimeType kind, int equipmentCost, int beeLoverCost, int medicCost, int lanternCost = 300, int scoutCost = 300, int prospectorCost = 300, int batteryCost = 300, int rescueCost = 300, int porterCost = 300, int distractionCost = 300)
            => kind == SlimeType.Distraction ? distractionCost : kind == SlimeType.Porter ? porterCost : kind == SlimeType.Rescue ? rescueCost : kind == SlimeType.Battery ? batteryCost : kind == SlimeType.Prospector ? prospectorCost : kind == SlimeType.Scout ? scoutCost : kind == SlimeType.BeeLover ? beeLoverCost : kind == SlimeType.Medic ? medicCost : kind == SlimeType.Lantern ? lanternCost : equipmentCost;

        public static string ScanText(int fed, int cost, bool grown)
            => grown ? "grown" : $"fed {fed} / {cost}";

        /// <summary>Scan text for a creature. A Medic below its cost shows how much it has, so players see the bite room.</summary>
        public static string ScanText(SlimeType kind, int fed, int cost, bool grown)
            => grown && kind == SlimeType.Medic && !IsGrown(fed, cost) ? $"fed {fed} / {cost}" : ScanText(fed, cost, grown);

        public static string DeathMessage(SlimeType kind) => $"Your {KindName(kind)} died.";

        public static string LeftBehindMessage(SlimeType kind) => $"Your {KindName(kind)} was left behind.";

        public static string KindName(SlimeType kind)
        {
            switch (kind)
            {
                case SlimeType.Equipment: return "Equipment Slime";
                case SlimeType.BeeLover: return "Bee Lover Slime";
                case SlimeType.Medic: return "Medic Slime";
                case SlimeType.Lantern: return "Lantern Slime";
                case SlimeType.Scout: return "Scout Slime";
                case SlimeType.Banana: return "Banana Slime";
                case SlimeType.Prospector: return "Prospector Slime";
                case SlimeType.Battery: return "Battery Slime";
                case SlimeType.Rescue: return "Rescue Slime";
                case SlimeType.Porter: return "Porter Slime";
                case SlimeType.Scavenger: return "Scavenger Slime";
                case SlimeType.Casino: return "Casino Slime";
                case SlimeType.Distraction: return "Distraction Slime";
                case SlimeType.Cooking: return "Cooking Slime";
                default: return "Slime";
            }
        }
    }
}
