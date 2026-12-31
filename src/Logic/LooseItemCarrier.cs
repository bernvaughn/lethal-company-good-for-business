using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>The slime kind that carries a loose item home. None means no carrier takes it.</summary>
    public enum ItemCarrier { None, Forager, Scavenger, Porter }

    /// <summary>
    /// The one rule that gives every loose item on the surface exactly one carrier. The Forager, the Porter and the Scavenger all use it,
    /// so an item that sits in two groups (a sample that is scrap, seeds that are store equipment) cannot fall between them.
    /// Order: made by a slime (Forager); a Sell Bodies body, a Dead Slime or a player body (Scavenger);
    /// held by a player before, from the dropship or a Porter's cargo (Porter); anything else (Forager).
    /// A Porter takes a loose Slime Egg a player held or the dropship brought. A Forager takes an untouched surface egg.
    /// No carrier takes an egg inside the facility.
    /// </summary>
    public static class LooseItemCarrier
    {
        /// <summary>Applies even to fresh deliveries and gear a Scavenger collects at a death.</summary>
        public static string? NeverCarryWhy(PorterItemFacts f)
        {
            if (f.InCart) return "in a shopping cart";
            return PorterRules.IsNeverCarried(f.Name) ? "never carried (" + f.Name + ")" : null;
        }

        /// <summary>The place and state checks. Null when the item is a loose item on the surface. Otherwise the reason it is not.</summary>
        public static string? NotLooseWhy(PorterItemFacts f)
        {
            if (f.Finished) return "finished this landing";
            if (f.Held) return "held";
            if (f.HeldByEnemy) return "held by a monster";
            if (f.Pocketed) return "pocketed";
            if (f.Deactivated) return "deactivated";
            var never = NeverCarryWhy(f);
            if (never != null) return never;
            // A fresh delivery that nobody has held may carry a parent link or sit under a modded container (seeds, tools); that is not a reason to leave it.
            bool fresh = f.FromDropship && !f.HasBeenHeld;
            if (f.HasParent && !fresh) return "on a parent";
            if (f.InContainer && !fresh) return "in a container";
            if (f.InShipRoom) return "in the ship (" + F(f.ShipMeters) + " m from the ship)";
            if (f.OnCompanyCounter) return "on the Company counter";
            if (f.InFactory && !fresh) return "in the facility";
            if (f.IsSlime) return "slime";
            return null;
        }

        /// <summary>True for what only the Scavenger takes: a Sell Bodies body, a Dead Slime or a player body that no slime made.</summary>
        public static bool IsScavengerKind(PorterItemFacts f) => !f.MadeBySlime && (f.IsBody || f.IsDeadSlime);

        /// <summary>The carrier of an item, and the fact that decided it. None gives the reason it is not a loose item.</summary>
        public static ItemCarrier For(PorterItemFacts f, out string why)
        {
            var not = NotLooseWhy(f);
            if (not != null) { why = not; return ItemCarrier.None; }
            if (f.MadeBySlime) { why = "made by a slime"; return ItemCarrier.Forager; }
            if (IsScavengerKind(f)) { why = "body"; return ItemCarrier.Scavenger; }
            if (f.HasBeenHeld) { why = "a player held it"; return ItemCarrier.Porter; }
            if (f.FromDropship) { why = "from the dropship"; return ItemCarrier.Porter; }
            if (f.PorterDropped) { why = "a Porter's cargo"; return ItemCarrier.Porter; }
            why = "loose item";
            return ItemCarrier.Forager;
        }

        public static ItemCarrier For(PorterItemFacts f) => For(f, out _);

        public static string Text(ItemCarrier c)
            => c == ItemCarrier.Forager ? "Forager" : c == ItemCarrier.Scavenger ? "Scavenger" : c == ItemCarrier.Porter ? "Porter" : "nobody";

        /// <summary>The reason a carrier leaves an item that belongs to another carrier.</summary>
        public static string OtherCarrierWhy(ItemCarrier owner, string why) => Text(owner) + "'s (" + why + ")";

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
