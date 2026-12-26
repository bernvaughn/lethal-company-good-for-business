using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Rules for a bitten Medic Slime regrowing with the day clock. Pure logic, no game types.</summary>
    public static class MedicRegrow
    {
        /// <summary>Part of a full day that passed since the last check. 0 in orbit.</summary>
        public static float DayFraction(bool landed, bool clockRuns, float lastNorm, float nowNorm,
            float dt, float speed, float totalTime)
        {
            if (!landed || totalTime <= 0f) return 0f;
            if (clockRuns)
            {
                float d = nowNorm - lastNorm;
                return d <= 0f ? 0f : (d > 1f ? 1f : d);
            }
            float f = dt * speed / totalTime;
            return f <= 0f ? 0f : (f > 1f ? 1f : f);
        }

        /// <summary>The new fed total. Keeps the part of a point that is not yet whole in <paramref name="carry"/>.</summary>
        public static int Step(int fed, int cost, float perDay, float fraction, ref float carry)
        {
            if (fed < 0) fed = 0;
            if (perDay <= 0f || fed >= cost || fraction <= 0f) { carry = 0f; return fed; }
            carry += perDay * cost * fraction;
            int whole = (int)Math.Floor(carry);
            carry -= whole;
            long next = (long)fed + whole;
            if (next >= cost) { carry = 0f; return cost; }
            return (int)next;
        }
    }
}
