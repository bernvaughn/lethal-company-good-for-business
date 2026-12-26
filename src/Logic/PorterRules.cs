using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What the rules need to know about one item on the ground. No game types.</summary>
    public struct PorterItemFacts
    {
        public string Name;
        public bool Held, HeldByEnemy, Pocketed, Deactivated, HasParent, InContainer, InShipRoom, InFactory;
        public bool HasBeenHeld, FromDropship;
        public bool IsBody, IsSlime, IsEgg;
    }

    /// <summary>What a Porter Slime does next.</summary>
    public enum PorterAction { None, GoToPile, Load, GoToShip, Drop, DropAll, Eat, Refuse }

    public struct PorterInput
    {
        public bool Enabled, ShipOpen, RecallActive, MonsterNear, Fleeing, TooBig;
        public int CarriedCount, CarryLimit, PileCount;
        public bool AtPile, AtShip, TrapAtPile, TrapNear;
        public bool PileGone;
    }

    /// <summary>Pure rules for the Porter Slime: what it may carry, how many, the cart room and the next step.</summary>
    public static class PorterRules
    {
        public const string DefaultCarryCounts = "2,3,5,8";
        public const float DefaultPickupMeters = 8f;
        public const int MaxCarry = 30;
        public const float LoadMeters = 1.5f;
        public const float ScaredMeters = 2.5f;
        public const float TrapFallbackMeters = 6f;
        public const string CartName = "Shopping Cart";

        /// <summary>
        /// Yes only for an item that a player has held before, or that came from the dropship, and that nobody holds now.
        /// Untouched scrap, beehives, bodies, slimes, eggs and the cart itself are never carried.
        /// </summary>
        public static bool MayCarry(PorterItemFacts f)
        {
            if (f.Held || f.HeldByEnemy || f.Pocketed || f.Deactivated || f.HasParent || f.InContainer || f.InShipRoom || f.InFactory) return false;
            if (f.IsBody || f.IsSlime || f.IsEgg) return false;
            if (IsNeverCarried(f.Name)) return false;
            return f.HasBeenHeld || f.FromDropship;
        }

        public static bool IsNeverCarried(string? name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return string.Equals(name, "Hive", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Slimed Beehive", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, CartName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Items for one trip at a size stage. A bad list gives the default. Clamped to 1..30.</summary>
        public static int CarryCountFor(string? text, int stage)
        {
            var table = StageBonus.Parse(text, DefaultCarryCounts, 1f, MaxCarry);
            var defaults = StageBonus.Parse(DefaultCarryCounts, DefaultCarryCounts, 1f, MaxCarry);
            int n = (int)Math.Round(StageBonus.ForStage(table, defaults, stage));
            return Math.Max(1, Math.Min(MaxCarry, n));
        }

        /// <summary>How many more items a cart takes. Limits less than 0 are off. A missing limit set is "none".</summary>
        public static int CartRoom(int stored, int maxItems, float weight, float maxWeight, float nextItemWeight, bool useCount, bool useWeight, int hardCap = MaxCarry)
        {
            int room = Math.Max(0, hardCap - stored);
            if (useCount) room = Math.Min(room, Math.Max(0, maxItems - stored));
            if (useWeight)
            {
                if (nextItemWeight <= 0f) return room;
                int byWeight = (int)Math.Floor(Math.Max(0f, maxWeight - weight) / nextItemWeight + 1e-4f);
                room = Math.Min(room, byWeight);
            }
            return room;
        }

        /// <summary>
        /// A carry slot inside the body, as a share of the body radius (x, z) and of its height (y).
        /// The slots fill a ring that grows with the count, high in the body so the items show.
        /// </summary>
        public static (float x, float y, float z) CarrySlot(int index, int count)
        {
            if (count <= 1) return (0f, 0.55f, 0f);
            int ring = Math.Min(count, 6);
            if (index >= ring) return (0f, 0.55f + 0.18f * (index - ring + 1), 0f);
            double a = 2 * Math.PI * index / ring;
            return ((float)(Math.Sin(a) * 0.4), 0.5f + 0.05f * (index % 2), (float)(Math.Cos(a) * 0.4));
        }

        /// <summary>The next step. A monster, a flee, a recall or a closed door ends the run at once.</summary>
        public static PorterAction Decide(PorterInput i)
        {
            if (i.Fleeing || (i.CarriedCount > 0 && (i.MonsterNear || i.RecallActive || !i.ShipOpen))) return i.CarriedCount > 0 ? PorterAction.DropAll : PorterAction.None;
            if (!i.Enabled || i.MonsterNear || i.RecallActive || !i.ShipOpen) return PorterAction.None;
            if (i.CarriedCount > 0 && i.AtShip && !i.AtPile) return PorterAction.Drop;
            if (i.TrapNear)
                return i.TooBig ? PorterAction.Eat : PorterAction.Refuse;
            bool full = i.CarriedCount >= i.CarryLimit;
            if (i.CarriedCount > 0 && (full || i.PileCount == 0 || i.PileGone)) return PorterAction.GoToShip;
            if (i.PileCount == 0) return PorterAction.None;
            if (i.AtPile) return PorterAction.Load;
            return PorterAction.GoToPile;
        }
    }
}
