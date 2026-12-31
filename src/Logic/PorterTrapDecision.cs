using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>What a too-big Porter needs to decide on one delivered trap. No game types.</summary>
    public struct TrapDecisionInput
    {
        public bool TooBig, Forager, Listed, Spawned, GivenUp;
        /// <summary>A landmine that has already gone off.</summary>
        public bool Spent;
        /// <summary>The trap is a turret (a landmine is not).</summary>
        public bool IsTurret;
        /// <summary>Another live run already hunts this trap.</summary>
        public bool ClaimedByOther;
        /// <summary>This Porter carries items or is on its way to the ship or the cart.</summary>
        public bool BusyCarrying;
        /// <summary>A Distraction Slime holds the turret. It never blocks: a held turret is the safest to eat.</summary>
        public bool Held;
        /// <summary>The turret fires. It never blocks.</summary>
        public bool Active;
        /// <summary>The trap lies still on the ground.</summary>
        public bool Settled;
        /// <summary>Nearest of: the pile, a delivered item and the slime.</summary>
        public float NearMeters;
        public float Reach;
    }

    /// <summary>
    /// The one rule for "does this Porter go for this trap". It returns null for go, or the reason it does not.
    /// A held turret, an active turret and an empty fire zone never block the hunt.
    /// </summary>
    public static class PorterTrapDecision
    {
        public static string? Decide(TrapDecisionInput i)
        {
            if (!i.TooBig) return "not too big";
            if (i.Forager) return "a forager does not eat traps";
            if (!i.Listed) return "not listed yet";
            if (!i.Spawned) return "not spawned";
            if (i.Spent) return MineKeepClear.SpentReason;
            if (i.GivenUp) return "given up";
            if (i.ClaimedByOther) return "another Porter goes for it";
            if (i.BusyCarrying) return "busy carrying";
            if (i.NearMeters > i.Reach) return "too far (" + M(i.NearMeters) + " m)";
            if (!i.Settled) return SettlingReason;
            return null;
        }

        public const string SettlingReason = "still coming out of the dropship";

        /// <summary>True when a trap is the only thing in the way and it is still deploying: the Porter stays near and waits.</summary>
        public static bool WaitsNear(TrapDecisionInput i)
        {
            var r = Decide(i);
            if (r == SettlingReason) return true;
            // A trap found near the delivery but not listed yet: stay near until it is listed, then decide.
            if (r != "not listed yet") return false;
            i.Listed = true;
            var next = Decide(i);
            return next == SettlingReason || next == null;
        }

        private static string M(float m) => m.ToString("0.0", CultureInfo.InvariantCulture);

        public static string GoLine(string trap, float meters, bool held) =>
            "goes for the " + trap + " (" + M(meters) + " m away)" + (held ? " (held: the safest moment)." : ".");

        public static string WhyNotLine(string trap, string reason, float meters) =>
            "does not go for the " + trap + " (" + M(meters) + " m away): " + reason + ".";

        public static string ReasonEndedLine(string trap, string reason, float meters) =>
            "goes for the " + trap + " now (" + M(meters) + " m away): '" + reason + "' ended.";
    }

    /// <summary>Remembers the last decision per Porter and trap, so each change logs once.</summary>
    public sealed class TrapDecisionLog
    {
        private readonly Dictionary<(int, int), string> _last = new Dictionary<(int, int), string>();

        public void Reset() => _last.Clear();

        /// <summary>The line to log for this decision, or null when it is the same as the last one.</summary>
        public string? Note(int porter, int trap, string kind, string? reason, float meters, bool held)
        {
            var key = (porter, trap);
            string now = reason ?? "";
            if (_last.TryGetValue(key, out var old))
            {
                if (old == now) return null;
                _last[key] = now;
                if (now.Length == 0) return PorterTrapDecision.ReasonEndedLine(kind, old, meters);
                return PorterTrapDecision.WhyNotLine(kind, now, meters);
            }
            _last[key] = now;
            return now.Length == 0 ? PorterTrapDecision.GoLine(kind, meters, held) : PorterTrapDecision.WhyNotLine(kind, now, meters);
        }
    }
}
