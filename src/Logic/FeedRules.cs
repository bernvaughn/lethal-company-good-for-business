namespace GoodForBusiness.Logic
{
    public enum FeedVerdict { Ok, NotScrap, Egg, Body, SlimedBeehive, NeverEat, AlreadyGrown }

    /// <summary>Which held items a slime may eat. Pure logic. The game code fills in the flags.</summary>
    public static class FeedRules
    {
        public const string SlimedBeehiveName = "Slimed Beehive";

        public static FeedVerdict Check(
            bool slimeGrown,
            bool isScrap,
            int scrapValue,
            bool deactivated,
            bool isEgg,
            bool isBody,
            string? itemName,
            bool allowSlimedBeehive,
            bool neverEat = false)
        {
            if (slimeGrown) return FeedVerdict.AlreadyGrown;
            if (!isScrap || scrapValue <= 0 || deactivated) return FeedVerdict.NotScrap;
            if (isEgg) return FeedVerdict.Egg;
            if (isBody) return FeedVerdict.Body;
            if (neverEat) return FeedVerdict.NeverEat;
            if (itemName == SlimedBeehiveName)
                return allowSlimedBeehive ? FeedVerdict.Ok : FeedVerdict.SlimedBeehive;
            return FeedVerdict.Ok;
        }

        public static string TipFor(FeedVerdict verdict, bool isFood, int multiplier)
            => verdict == FeedVerdict.Ok && FoodRules.BonusApplies(isFood, multiplier)
                ? $"Feed (food x{multiplier}): [E]"
                : TipFor(verdict);

        public const string EmptyHandsText = "Hold an item to feed";

        public static string EmptyHandsTip(bool full)
            => full ? TipFor(FeedVerdict.AlreadyGrown) : EmptyHandsText;

        /// <summary>Whether the feed collider is on. A creature always offers it. A baby only while scrap is held.</summary>
        public static bool TriggerOn(bool isCreature, bool holdingScrap, bool isHeld, bool captured)
            => !isHeld && !captured && (isCreature || holdingScrap);

        public static string TipFor(FeedVerdict verdict)
            => verdict == FeedVerdict.Ok ? "Feed: [E]"
             : verdict == FeedVerdict.AlreadyGrown ? "Fully grown"
             : "Hold scrap to feed";
    }
}
