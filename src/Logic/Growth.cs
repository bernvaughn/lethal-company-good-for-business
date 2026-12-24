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

        public static int CostFor(SlimeType kind, int equipmentCost, int beeLoverCost)
            => kind == SlimeType.BeeLover ? beeLoverCost : equipmentCost;

        public static string ScanText(int fed, int cost, bool grown)
            => grown ? "grown" : $"fed {fed} / {cost}";

        public static string DeathMessage(SlimeType kind) => $"Your {KindName(kind)} died.";

        public static string KindName(SlimeType kind)
        {
            switch (kind)
            {
                case SlimeType.Equipment: return "Equipment Slime";
                case SlimeType.BeeLover: return "Bee Lover Slime";
                default: return "Slime";
            }
        }
    }
}
