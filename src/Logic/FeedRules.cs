namespace GoodForBusiness.Logic
{
    public enum FeedVerdict { Ok, NotScrap, Egg, Body, SlimedBeehive, ForeignItem, AlreadyGrown }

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
            bool fromGameAssembly)
        {
            if (slimeGrown) return FeedVerdict.AlreadyGrown;
            if (!isScrap || scrapValue <= 0 || deactivated) return FeedVerdict.NotScrap;
            if (isEgg) return FeedVerdict.Egg;
            if (isBody) return FeedVerdict.Body;
            // The beehive check runs before the foreign check, so the toggle wins.
            if (itemName == SlimedBeehiveName)
                return allowSlimedBeehive ? FeedVerdict.Ok : FeedVerdict.SlimedBeehive;
            if (!fromGameAssembly) return FeedVerdict.ForeignItem;
            return FeedVerdict.Ok;
        }

        public static string TipFor(FeedVerdict verdict)
            => verdict == FeedVerdict.Ok ? "Feed: [E]"
             : verdict == FeedVerdict.AlreadyGrown ? "Fully grown"
             : "Hold scrap to feed";
    }
}
