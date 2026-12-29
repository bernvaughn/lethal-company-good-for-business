using System;
using System.Collections.Generic;
using System.Globalization;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules for the Forager Slime. It gathers loose items on the surface that belong to neither the Porter
    /// (items a player held or the dropship brought) nor the Scavenger (bodies and Dead Slimes).
    /// </summary>
    public static class ForageRules
    {
        public const string DefaultCarryCounts = "1,1,3,6";
        public const float DefaultRangeMeters = 60f;
        public const float DefaultRangeMetersTooBig = 120f;
        public const int MaxCarry = PorterRules.MaxCarry;
        /// <summary>Seconds an item must lie still before it counts as at rest.</summary>
        public const float SettleSeconds = 2f;

        /// <summary>Why an item is not a forage item, or null when it is. The first reason that applies wins.</summary>
        public static string? LeftOutWhy(PorterItemFacts f, ISet<string>? never)
        {
            var not = LooseItemCarrier.NotLooseWhy(f);
            if (not != null) return not;
            var owner = LooseItemCarrier.For(f, out string why);
            if (owner != ItemCarrier.Forager) return LooseItemCarrier.OtherCarrierWhy(owner, why);
            if (never != null && never.Contains((f.Name ?? "").Trim())) return "on NeverForages";
            if (!f.InRange) return "out of range";
            if (!f.AtRest) return "not at rest";
            return null;
        }

        public static bool IsForageItem(PorterItemFacts f, ISet<string>? never) => LeftOutWhy(f, never) == null;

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

        public static string TurretLine(string item) => "Forager Slime leaves " + item + " in a turret's fire; takes it later.";
    }
}
