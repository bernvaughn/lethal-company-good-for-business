using System;
using System.Collections.Generic;
using System.Globalization;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>What the rules need to know about one item on the ground. No game types.</summary>
    public struct PorterItemFacts
    {
        public string Name;
        public bool Held, HeldByEnemy, Pocketed, Deactivated, HasParent, InContainer, InShipRoom, InFactory;
        public bool HasBeenHeld, FromDropship;
        /// <summary>Metres from the item to the ship. Only the pile line reads it.</summary>
        public float ShipMeters;
        /// <summary>The item's own ship flags are set. The rule ignores this: position decides "in the ship".</summary>
        public bool FlaggedInShip;
        /// <summary>The item lies on or near the Company counter.</summary>
        public bool OnCompanyCounter;
        public bool IsBody, IsSlime, IsEgg;
        /// <summary>Forager rule only: a Porter dropped this cargo.</summary>
        public bool PorterDropped;
        /// <summary>Forager rule only: the item lies within the Forager's range of the ship.</summary>
        public bool InRange;
        /// <summary>Forager rule only: the item has lain still for a while.</summary>
        public bool AtRest;
        /// <summary>A slime already spat it into the ship or left it on the deck this landing. It is never taken again.</summary>
        public bool Finished;
    }

    /// <summary>Where a pile item came from. The pick-up log names it.</summary>
    public enum PorterItemSource { Dropship, Porter, Player }

    /// <summary>What a Porter Slime does next.</summary>
    public enum PorterAction { None, GoToPile, Load, GoToShip, Drop, DropAll, Eat, Refuse, HoldBack }

    public struct PorterInput
    {
        public bool Enabled, ShipOpen, RecallActive, MonsterNear, Fleeing, TooBig;
        /// <summary>The slime was hit since the last step. It drops the load.</summary>
        public bool Hit;
        /// <summary>The slime is inside the ship, or the hold gave up. Neither holds back again.</summary>
        public bool Aboard, GaveUp;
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
        /// The facility flag does not count for a delivered item that nobody has held: it lies at the dropship, outside,
        /// and the game may leave the flag at its default for a fresh spawn.
        /// </summary>
        /// <summary>Seconds a Porter leaves an item that lies in a turret's fire.</summary>
        public const float TurretDeferSeconds = 15f;

        /// <summary>True while the item is still deferred.</summary>
        public static bool Deferred(float until, float now) => now < until;

        public static string TurretLine(string item) => "Porter leaves " + item + " in a turret's fire; takes it later.";

        public static bool MayCarry(PorterItemFacts f) => LeftOutWhy(f) == null;

        /// <summary>Why an item may not be carried, or null when it may.</summary>
        public static string? LeftOutWhy(PorterItemFacts f)
        {
            if (f.Finished) return "finished this landing";
            if (f.Held) return "held";
            if (f.HeldByEnemy) return "held by a monster";
            if (f.Pocketed) return "pocketed";
            if (f.Deactivated) return "deactivated";
            // A fresh delivery that nobody has held may carry a parent link or sit under a modded container (seeds, tools); that is not a reason to leave it.
            bool fresh = f.FromDropship && !f.HasBeenHeld;
            if (f.HasParent && !fresh) return "on a parent";
            if (f.InContainer && !fresh) return "in a container";
            if (f.InShipRoom) return "in the ship (" + F(f.ShipMeters) + " m from the ship)";
            if (f.OnCompanyCounter) return "on the Company counter";
            if (f.InFactory && !(f.FromDropship && !f.HasBeenHeld)) return "in the facility";
            if (f.IsBody) return "body";
            if (f.IsSlime) return "slime";
            if (f.IsEgg) return "egg";
            if (IsNeverCarried(f.Name)) return "never carried (" + f.Name + ")";
            if (!(f.HasBeenHeld || f.FromDropship)) return "never held";
            return null;
        }

        /// <summary>The log line for one dropship item: in the pile, or the reason it is not.</summary>
        public static string PileLine(string name, string? why)
            => "Porter pile: " + name + " - " + (why == null ? "in the pile" : why.StartsWith("waits:") ? why : "not carried: " + why);

        public static string SourceText(PorterItemSource s)
            => s == PorterItemSource.Dropship ? "the dropship" : s == PorterItemSource.Porter ? "a Porter" : "a player";

        /// <summary>
        /// True for an item a player dropped outdoors: untouched for <paramref name="wait"/> seconds and no player within
        /// <paramref name="clear"/> metres. The location rules are in <see cref="LeftOutWhy"/>.
        /// </summary>
        public static bool PlayerDropReady(float untouchedSeconds, float wait, float nearestPlayerMeters, float clear)
            => untouchedSeconds >= wait && nearestPlayerMeters >= clear;

        public static bool IsNeverCarried(string? name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return string.Equals(name, "Hive", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Slimed Beehive", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, CartName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Items for one trip at a size stage. A bad list gives the default. Clamped to 1..30.</summary>
        public static int CarryCountFor(string? text, int stage) => CarryCountFor(text, stage, DefaultCarryCounts);

        /// <summary>Like the two-argument rule, with the default list of the kind that asks.</summary>
        public static int CarryCountFor(string? text, int stage, string defaultList)
        {
            var table = StageBonus.Parse(text, defaultList, 1f, MaxCarry);
            var defaults = StageBonus.Parse(defaultList, defaultList, 1f, MaxCarry);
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

        public const float TimeoutBase = 30f, TimeoutPerMeter = 4f, TimeoutMin = 150f, TimeoutMax = 600f;

        /// <summary>
        /// True when this monster interrupts a run: alive, inside the turn-back distance, and able to hurt the Porter at its size
        /// (not harmless, not ignoring it). The Stegosaurus is always feared.
        /// </summary>
        public static bool Interrupts(string? name, bool dead, float distance, float turnBack, bool tooBig, ISet<string> ignored, ISet<string> ignoredTooBig, ISet<string> harmless)
            => !dead && distance < turnBack && SlimeCombat.Threatens(name, SlimeType.Porter, tooBig, ignored, ignoredTooBig, harmless);

        /// <summary>Seconds a run may take. It grows with the route (pile and home) and is clamped.</summary>
        public static float RunTimeoutSeconds(float routeMeters)
            => Math.Max(TimeoutMin, Math.Min(TimeoutMax, TimeoutBase + TimeoutPerMeter * Math.Max(0f, routeMeters)));

        /// <summary>
        /// True when the run is past its limit and the slime did not get at least <see cref="JobCourage.ProgressMeters"/> closer to its goal
        /// in the last 12 s. A run does not time out while it still gets closer. <paramref name="activeSeconds"/> leaves out waits, flees and hops.
        /// </summary>
        public static bool TimedOut(float activeSeconds, float limit, float metersCloserLast12s)
            => activeSeconds > limit && metersCloserLast12s < JobCourage.ProgressMeters;

        /// <summary>Why a run is stuck, for the time-out log.</summary>
        public static string TimeoutBlocker(bool pathComplete, float movedLast10s, bool hopping, string refusal = "", string blockerObject = "")
        {
            if (hopping) return "hopping";
            if (!pathComplete) return "no nav path to the goal";
            if (movedLast10s < 1f) return "stuck (moved " + F(movedLast10s) + " m in 10 s)" + StuckWhy(refusal, blockerObject);
            return "slow route";
        }

        /// <summary>The named blocker of a stuck slime: ", last refusal X by Y". Empty when no refusal is known.</summary>
        public static string StuckWhy(string refusal, string blockerObject)
        {
            if (string.IsNullOrEmpty(refusal) || refusal == "None") return "";
            return ", last refusal " + refusal + (string.IsNullOrEmpty(blockerObject) ? "" : " by " + blockerObject);
        }

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        public static string HoldLine(string monster, float distance, float turnBack, int carried)
            => "holds back for " + monster + " " + F(distance) + " m away (turn-back " + F(turnBack) + " m), keeps " + carried + " item(s).";

        public static string HitLine(string attacker, int count)
            => "was hit by " + attacker + ", dropped " + count + " item(s); they go back on the pile.";

        public static string TimeoutLine(float elapsed, float limit, float route, float x, float z, string phase, float goalX, float goalZ, float goalDist, string blocker)
            => "run ended (run timed out after " + F(elapsed) + " s, limit " + F(limit) + " s, route " + F(route) + " m): at (" + F(x) + ", " + F(z) + "), " + phase
               + ", goal (" + F(goalX) + ", " + F(goalZ) + ") " + F(goalDist) + " m away, blocker: " + blocker + ".";

        public static string DeliveredLine(int count) => "delivered " + count + " item(s) to the ship.";

        /// <summary>The next step. A hit drops the load. A monster holds the run back and keeps the load. A recall or a closed door ends it.</summary>
        public static PorterAction Decide(PorterInput i)
        {
            if (i.Hit && i.CarriedCount > 0) return PorterAction.DropAll;
            if (i.CarriedCount > 0 && (i.RecallActive || !i.ShipOpen)) return PorterAction.DropAll;
            if (!i.Enabled || i.RecallActive || !i.ShipOpen) return PorterAction.None;
            if (i.MonsterNear && !i.Aboard && !i.GaveUp) return PorterAction.HoldBack;
            if (i.CarriedCount > 0 && i.AtShip && !i.AtPile) return PorterAction.Drop;
            if (i.TrapNear)
                return i.TooBig ? PorterAction.Eat : PorterAction.Refuse;
            bool full = i.CarriedCount >= i.CarryLimit;
            if (i.CarriedCount > 0 && (full || i.PileCount == 0 || i.PileGone || i.GaveUp)) return PorterAction.GoToShip;
            if (i.PileCount == 0) return PorterAction.None;
            if (i.AtPile) return PorterAction.Load;
            return PorterAction.GoToPile;
        }
    }
}
