using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum TurretItemAction { Take, Hunt, Window, Risk, Wait }

    /// <summary>What a Porter knows about one item and the turret fire at it. No game types.</summary>
    public struct TurretItemFacts
    {
        /// <summary>An active turret's fire covers the item right now.</summary>
        public bool Covered;
        /// <summary>A too-big Porter, and an eatable (delivered) turret lies near the item, and this run did not give up on it.</summary>
        public bool CanHunt;
        public bool GrownPorter;
        /// <summary>The Porter or Forager that holds the risk slot for this item, or 0.</summary>
        public int RiskOwner;
        public bool RiskOwnerLive;
        /// <summary>When the last risk run for this item began. A negative value means never.</summary>
        public float LastRiskAt;
        public int Self;
    }

    public struct TurretItemVerdict
    {
        public TurretItemAction Action;
        public string Reason;
        public int Holder;
    }

    /// <summary>
    /// One verdict per item, used both when a run starts and when the Porter picks the item.
    /// So a run never starts for an item that the pick test would refuse.
    /// </summary>
    public static class TurretItemRules
    {
        public const float RiskCooldownSeconds = 180f;

        public static TurretItemVerdict Decide(TurretItemFacts f, float now)
        {
            if (!f.Covered) return new TurretItemVerdict { Action = TurretItemAction.Take, Reason = "" };
            if (f.GrownPorter) return new TurretItemVerdict { Action = TurretItemAction.Wait, Reason = "turret fire, waits for a clear pickup" };
            if (f.CanHunt) return new TurretItemVerdict { Action = TurretItemAction.Hunt, Reason = "turret fire, eats the turret first" };
            if (f.RiskOwner == f.Self && f.Self != 0) return new TurretItemVerdict { Action = TurretItemAction.Risk, Reason = "turret fire, takes the risk", Holder = f.Self };
            if (f.RiskOwner != 0 && f.RiskOwnerLive)
                return new TurretItemVerdict { Action = TurretItemAction.Wait, Holder = f.RiskOwner, Reason = "turret fire, risk held by #" + f.RiskOwner };
            if (f.LastRiskAt >= 0f && now - f.LastRiskAt < RiskCooldownSeconds)
                return new TurretItemVerdict { Action = TurretItemAction.Wait, Reason = "turret fire, risk cooling down (" + RiskCooldownSeconds.ToString("0", CultureInfo.InvariantCulture) + " s between tries)" };
            return new TurretItemVerdict { Action = TurretItemAction.Risk, Reason = "turret fire, takes the risk", Holder = f.Self };
        }

        public static string SkipLine(string item, string reason, int holder)
            => "skips " + item + ": " + reason + (holder != 0 ? " (holder #" + holder + ")" : "") + ".";

        public static string RiskLine(string item) => "takes the risk for " + item + " in a turret's fire; no other Porter tries it for " + RiskCooldownSeconds.ToString("0", CultureInfo.InvariantCulture) + " s.";
    }
}
