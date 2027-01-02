namespace GoodForBusiness.Logic
{
    public enum FeedVerdict { Ok, NothingHeld, Egg, Body, SlimedBeehive, NeverEat, AlreadyGrown, StoreTool, TooSmall }

    /// <summary>Which held items a slime may eat. Pure logic. The game code fills in the flags.</summary>
    public static class FeedRules
    {
        public const string SlimedBeehiveName = "Slimed Beehive";
        public const string TooBigWarning = " - it will be too big for the ship";
        /// <summary>The refusal a baby slime shows for a creature it is too small to eat (clinging snake or flea, baby Maneater).</summary>
        public const string TooSmallText = "Too small to eat that";
        public const string EmptyHandsText = "Hold an item to feed";

        /// <summary>Any held item is food unless a hard rule refuses it (egg, body, never-eat, store tool). Worthless scrap feeds 0.</summary>
        public static FeedVerdict Check(
            bool slimeGrown,
            bool isEgg,
            bool isBody,
            string? itemName,
            bool allowSlimedBeehive,
            bool neverEat = false,
            bool storeTool = false,
            bool lucky = false)
        {
            if (slimeGrown && !lucky) return FeedVerdict.AlreadyGrown;
            if (isEgg) return FeedVerdict.Egg;
            if (isBody) return FeedVerdict.Body;
            if (neverEat) return FeedVerdict.NeverEat;
            if (storeTool) return FeedVerdict.StoreTool;
            if (itemName == SlimedBeehiveName)
                return allowSlimedBeehive ? FeedVerdict.Ok : FeedVerdict.SlimedBeehive;
            return FeedVerdict.Ok;
        }

        /// <summary>A store tool is an item that is not scrap and not a key. Slimes refuse it.</summary>
        public static bool IsStoreTool(bool isScrap, bool isKey) => !isScrap && !isKey;

        /// <summary>Growth value of a held item before the food bonus. 0 for non-scrap, deactivated or worthless items.</summary>
        public static int FeedValue(bool isScrap, int scrapValue, bool deactivated)
            => !isScrap || deactivated || scrapValue <= 0 ? 0 : scrapValue;

        /// <summary>Whether the feed collider is on. A creature always offers it. A baby only while an item is held.</summary>
        public static bool TriggerOn(bool isCreature, bool holdingItem, bool isHeld, bool captured, bool away = false, bool clinger = false)
            => !isHeld && !captured && !away && (isCreature || holdingItem || clinger);

        public static string TipFor(FeedVerdict verdict, int feedValue, bool isFood, int multiplier, bool tooBigNext = false, bool heals = false, bool lucky = false)
        {
            switch (verdict)
            {
                case FeedVerdict.Ok:
                    if (lucky) return CasinoRules.LuckyTip;
                    if (feedValue <= 0) return "Eat worthless item: Hold [E]";
                    string verb = heals ? "Heal" : "Feed";
                    string tip = FoodRules.BonusApplies(isFood, multiplier) ? $"{verb} (food x{multiplier}): [E]" : $"{verb}: [E]";
                    return tooBigNext ? tip + TooBigWarning : tip;
                case FeedVerdict.AlreadyGrown: return "Fully grown";
                case FeedVerdict.TooSmall: return ManeaterMeal.TooSmallTip;
                case FeedVerdict.NothingHeld: return EmptyHandsText;
                default: return "Slime won't eat this";
            }
        }

        /// <summary>Whether the prompt needs E held: a worthless item is eaten only on a hold, so a tap can still grab.</summary>
        public static bool NeedsHold(bool holdingItem, FeedVerdict verdict, int feedValue)
            => holdingItem && verdict == FeedVerdict.Ok && feedValue <= 0;

        /// <summary>Change a trailing ": [E]" to ": Hold [E]" when the prompt needs a hold.</summary>
        public static string WithHold(string tip, bool hold)
        {
            const string tail = ": [E]";
            if (!hold || string.IsNullOrEmpty(tip) || !tip.EndsWith(tail, System.StringComparison.Ordinal)) return tip;
            return tip.Substring(0, tip.Length - tail.Length) + ": Hold [E]";
        }

        /// <summary>Log note for a feed.</summary>
        public static string FedNote(int value, bool foodBonus, int multiplier)
            => value <= 0 ? " (no value)" : foodBonus ? $" (food x{multiplier})" : "";
    }
}
