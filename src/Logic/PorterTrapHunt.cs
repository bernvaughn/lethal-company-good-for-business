using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>What the trap hunt needs to know about one delivered trap. No game types.</summary>
    public struct TrapFacts
    {
        public bool IsTurret;
        public float PileMeters, SlimeMeters;
        public bool GivenUp, Gone;
        /// <summary>Still coming out of the dropship: not on the ground or still moving.</summary>
        public bool Settling;
    }

    /// <summary>Rules for a too-big Porter that goes to a delivered trap on purpose and eats it before the items.</summary>
    public static class PorterTrapHunt
    {
        public const float ReachMeters = 10f;
        public const float GiveUpSeconds = 15f;

        /// <summary>The trap to go for, or -1. Turrets come first, then landmines. The nearest to the slime wins within a kind.</summary>
        public static int Pick(IReadOnlyList<TrapFacts> traps, float reach, bool includeWaiting = false)
        {
            int best = -1;
            for (int i = 0; i < traps.Count; i++)
            {
                var t = traps[i];
                if (t.Gone || t.GivenUp || (t.Settling && !(includeWaiting && t.IsTurret)) || t.PileMeters > reach) continue;
                if (best < 0) { best = i; continue; }
                var b = traps[best];
                if (t.IsTurret != b.IsTurret) { if (t.IsTurret) best = i; continue; }
                if (t.SlimeMeters < b.SlimeMeters) best = i;
            }
            return best;
        }

        public static bool GiveUp(float startedAt, float now) => now - startedAt >= GiveUpSeconds;

        /// <summary>True when the turret-fire rule does not apply: a too-big Porter goes for this very turret.</summary>
        public static bool Exempt(bool tooBig, bool huntingTurret, bool sameTurret) => tooBig && huntingTurret && sameTurret;

        private static string M(float m) => m.ToString("0.0", CultureInfo.InvariantCulture);

        public static string GoLine(string trap, float meters) => $"goes to eat a trap ({trap}), {M(meters)} m away.";

        public static string GiveUpLine(string trap, float meters) =>
            $"gave up on a trap ({trap}): not reached in {GiveUpSeconds:0} s, {M(meters)} m away; carries on with the items.";

        public static string FreedLine(int n) => $"ate the turret; {n} item(s) in its fire are free now.";
    }
}
