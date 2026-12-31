namespace GoodForBusiness.Logic
{
    public enum TurretItemAction { Take, Hunt, Wait }

    /// <summary>What a Porter, Forager or Scavenger knows about one target and the turret fire at it. No game types.</summary>
    public struct TurretItemFacts
    {
        /// <summary>An active turret's whole sweep covers the target (see <see cref="TurretCone.JobZone"/>).</summary>
        public bool Covered;
        /// <summary>A too-big Porter, and an eatable (delivered) turret lies near the item, and this run did not give up on it.</summary>
        public bool CanHunt;
        /// <summary>A too-big Porter, and a present, active, unheld delivered turret lies within hunt reach of the item.</summary>
        public bool LiveTrapNear;
    }

    public struct TurretItemVerdict
    {
        public TurretItemAction Action;
        public string Reason;
        public int Holder;
    }

    /// <summary>
    /// One verdict per target, used both when a run starts and when the target is picked.
    /// A target in an active turret's fire is never taken. The wait ends when the turret is off.
    /// </summary>
    public static class TurretItemRules
    {
        public const string WaitReason = "turret fire, waits until the turret is off";

        public const string LiveTrapReason = "a live delivered turret near, eats the turrets first";

        public static TurretItemVerdict Decide(TurretItemFacts f)
        {
            if (f.LiveTrapNear) return new TurretItemVerdict { Action = TurretItemAction.Hunt, Reason = LiveTrapReason };
            if (!f.Covered) return new TurretItemVerdict { Action = TurretItemAction.Take, Reason = "" };
            if (f.CanHunt) return new TurretItemVerdict { Action = TurretItemAction.Hunt, Reason = "turret fire, eats the turret first" };
            return new TurretItemVerdict { Action = TurretItemAction.Wait, Reason = WaitReason };
        }

        public static string SkipLine(string item, string reason, int holder)
            => "skips " + item + ": " + reason + (holder != 0 ? " (holder #" + holder + ")" : "") + ".";
    }
}
