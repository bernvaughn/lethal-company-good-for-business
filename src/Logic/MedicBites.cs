using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum BiteVerdict { Ok, NotMedic, NotGrown, FullHealth, TooSmall, Dead }

    /// <summary>
    /// Rules for the Medic Slime. A bite heals a player and takes one step off the slime's fed total.
    /// The shown size follows the fed total, so a bite makes the slime smaller. Pure logic, no game types.
    /// </summary>
    public static class MedicBites
    {
        public const int HealDefault = 20;
        public const int StepsDefault = 3;
        public const int MaxPlayerHealth = 100;

        /// <summary>Can this player take a bite now? Fed above 0 means the slime is above baby size.</summary>
        public static BiteVerdict Check(SlimeType kind, bool grown, int fed, int health, int maxHealth, bool dead, int minFed = 1)
        {
            if (kind != SlimeType.Medic) return BiteVerdict.NotMedic;
            if (!grown) return BiteVerdict.NotGrown;
            if (dead) return BiteVerdict.Dead;
            if (health >= maxHealth) return BiteVerdict.FullHealth;
            if (fed < minFed || fed <= 0) return BiteVerdict.TooSmall;
            return BiteVerdict.Ok;
        }

        /// <summary>Fed total that one bite removes. At least 1.</summary>
        public static int StepCost(int cost, int steps)
        {
            if (cost < 1) cost = 1;
            if (steps < 1) steps = 1;
            int step = (int)(((long)cost + steps - 1) / steps);
            return step < 1 ? 1 : step;
        }

        /// <summary>Smallest fed total that can bite: what stepping down from full reaches. At least 1.</summary>
        public static int MinBiteFed(int cost, int steps)
        {
            if (cost < 1) cost = 1;
            if (steps < 1) steps = 1;
            int min = cost - (steps - 1) * StepCost(cost, steps);
            return min < 1 ? 1 : min;
        }

        /// <summary>The fed total after a bite. An overfed slime is clamped to its cost first. Never below 0.</summary>
        public static int FedAfterBite(int fed, int cost, int steps)
        {
            if (cost < 1) cost = 1;
            int clamped = fed > cost ? cost : fed;
            int next = clamped - StepCost(cost, steps);
            return next < 0 ? 0 : next;
        }

        /// <summary>How big the slime looks, 0 (baby size) to 1 (full grown size).</summary>
        public static float Fill(SlimeType kind, bool grown, int fed, int cost)
        {
            if (!grown) return 0f;
            if (kind != SlimeType.Medic) return 1f;
            if (cost < 1) cost = 1;
            if (fed <= 0) return 0f;
            return fed >= cost ? 1f : fed / (float)cost;
        }

        /// <summary>True when food is welcome: a baby, or a grown Medic that is below its cost.</summary>
        public static bool AcceptsFood(SlimeType kind, bool grown, int fed, int cost)
        {
            if (!grown) return true;
            return kind == SlimeType.Medic && !Growth.IsGrown(fed, cost);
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
