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
            if (f.Finished) return "finished this landing";
            if (f.Held) return "held";
            if (f.HeldByEnemy) return "held by a monster";
            if (f.Pocketed) return "pocketed";
            if (f.Deactivated) return "deactivated";
            if (f.HasParent) return "on a parent";
            if (f.InContainer) return "in a container";
            if (f.InShipRoom) return "in the ship";
            if (f.OnCompanyCounter) return "on the Company counter";
            if (f.InFactory) return "in the facility";
            if (f.IsBody) return "body";
            if (f.IsSlime) return "slime";
            if (f.IsEgg) return "egg";
            if (PorterRules.IsNeverCarried(f.Name)) return "never carried (" + f.Name + ")";
            if (never != null && never.Contains((f.Name ?? "").Trim())) return "on NeverForages";
            if (f.HasBeenHeld) return "a player held it";
            if (f.FromDropship) return "from the dropship";
            if (f.PorterDropped) return "a Porter's cargo";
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
