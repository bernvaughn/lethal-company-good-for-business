using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum BiteVerdict { Ok, NotMedic, NotGrown, FullHealth, TooSmall, Dead }

    /// <summary>
    /// Rules for the Medic Slime. A bite heals a player and takes one step off the slime's health.
    /// The shown size follows the health, so a bite makes the slime smaller. Pure logic, no game types.
    /// </summary>
    public static class MedicBites
    {
        public const int HealDefault = 20;
        public const int StepsDefault = 3;
        public const int MaxPlayerHealth = 100;

        /// <summary>Can this player take a bite now? The bite may never take the slime to 0 health.</summary>
        public static BiteVerdict Check(SlimeType kind, bool grown, int slimeHealth, int step, int health, int maxHealth, bool dead)
        {
            if (kind != SlimeType.Medic) return BiteVerdict.NotMedic;
            if (!grown) return BiteVerdict.NotGrown;
            if (dead) return BiteVerdict.Dead;
            if (health >= maxHealth) return BiteVerdict.FullHealth;
            if (slimeHealth - step < 1) return BiteVerdict.TooSmall;
            return BiteVerdict.Ok;
        }

        /// <summary>
        /// Health that one bite takes: the smallest grown size's full health divided by the steps, rounded down.
        /// At least 1. It is the same for every size, so a bigger Medic gives more bites.
        /// </summary>
        public static int HealthStep(int baseFull, int steps)
        {
            if (steps < 1) steps = 1;
            int step = baseFull / steps;
            return step < 1 ? 1 : step;
        }

        public static int HealedHealth(int health, int heal, int max = MaxPlayerHealth)
        {
            long sum = (long)health + (heal < 0 ? 0 : heal);
            return sum > max ? max : (int)sum;
        }

        public static string TipFor(BiteVerdict verdict)
            => verdict == BiteVerdict.Ok ? "Eat a bite: [E]"
             : verdict == BiteVerdict.FullHealth ? "Full health"
             : verdict == BiteVerdict.TooSmall ? "Too small to bite"
             : "Cannot bite";
    }
}
