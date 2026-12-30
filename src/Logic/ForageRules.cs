using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules for the Forager Slime. It gathers loose items on the surface that belong to neither the Porter
    /// (items a player held or the dropship brought) nor the Scavenger (bodies and Dead Slimes).
    /// </summary>
    public static class ForageRules
    {
        public const string DefaultCarryCounts = "1,1,3,6";
        public const float DefaultRangeMeters = 350f;
        public const float DefaultRangeMetersTooBig = 500f;
        public const int MaxCarry = PorterRules.MaxCarry;
        /// <summary>Seconds an item must lie still before it counts as at rest.</summary>
        public const float SettleSeconds = 2f;
        /// <summary>Item names the Forager never takes unless the owner changes the list.</summary>
        public const string DefaultNeverTakes = "Beer, Chips, Pipe";
        /// <summary>The Forager skips an item worth 0 unless the owner turns this off.</summary>
        public const bool DefaultIgnoreZeroValueItems = true;

        /// <summary>Why an item is not a forage item, or null when it is. The first reason that applies wins.</summary>
        public static string? LeftOutWhy(PorterItemFacts f, ISet<string>? never, bool ignoreZero = false)
        {
            var not = LooseItemCarrier.NotLooseWhy(f);
            if (not != null) return not;
            var owner = LooseItemCarrier.For(f, out string why);
            if (owner != ItemCarrier.Forager) return LooseItemCarrier.OtherCarrierWhy(owner, why);
            var notLoot = NotLootWhy(f, never);
            if (notLoot != null) return notLoot;
            if (!f.InRange) return "out of range";
            if (!f.AtRest) return "not at rest";
            if (ZeroValueSkips(f, ignoreZero)) return "worth 0";
            return null;
        }

        /// <summary>True when the setting is on and the item is worth 0. Items the mod makes for the Forager to bring home (slime-made items, Slime Eggs) are still taken.</summary>
        public static bool ZeroValueSkips(PorterItemFacts f, bool on) => on && f.ScrapValue <= 0 && !f.MadeBySlime && !f.IsEgg;

        /// <summary>The facts for rule 3 other than the roof hold. The host casts the roof ray only then.</summary>
        public static bool NeedsRoofCheck(PorterItemFacts f) => !f.MadeBySlime && !f.IsScrap && !f.HasBeenHeld && !f.FromDropship && !f.PorterDropped;

        /// <summary>Why an item is not loose loot, or null. Order: untouched non-scrap under a roof, NeverTakes.</summary>
        public static string? NotLootWhy(PorterItemFacts f, ISet<string>? never)
        {
            if (!f.InCasino && f.UnderRoof && NeedsRoofCheck(f)) return "not loose loot (never held, not scrap, under a roof)";
            if (never != null && never.Contains((f.Name ?? "").Trim())) return "on NeverTakes";
            return null;
        }

        /// <summary>True for a reason that <see cref="NotLootWhy"/> gives.</summary>
        public static bool IsNotLootReason(string? why)
            => why != null && (why.StartsWith("not loose loot") || why == "on NeverTakes" || why == "worth 0");

        public static string SkipLine(string item, string reason) => "skips " + item + ": " + reason + ".";

        /// <summary>The search range for a size.</summary>
        public static float RangeFor(bool tooBig, float range, float rangeTooBig) => tooBig ? rangeTooBig : range;

        /// <summary>Items for one trip. A grown Forager takes one. A too-big one follows the list (a bad list gives the default), 1..30.</summary>
        public static int CarryCountFor(string? text, int stage, bool tooBig)
        {
            if (!tooBig) return 1;
            return PorterRules.CarryCountFor(string.IsNullOrWhiteSpace(text) ? DefaultCarryCounts : text, stage, DefaultCarryCounts);
        }

        /// <summary>True when an item has lain still for <see cref="SettleSeconds"/>.</summary>
        public static bool AtRest(float stillSeconds) => stillSeconds >= SettleSeconds;

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        public static string InRangeLine(int count, IReadOnlyCollection<string> leftOut)
            => count + " forage item(s) in range" + (leftOut.Count > 0 ? "; left: " + string.Join(", ", leftOut) : "");

        public static string TakesLine(string item, float meters) => "takes " + item + ", " + F(meters) + " m from the ship";

        public static string BroughtLine(string item) => "brought " + item + " to the ship";
    }
}
