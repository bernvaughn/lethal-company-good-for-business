using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Rules for a hurt slime regrowing with the day clock. Pure logic, no game types.</summary>
    public static class SlimeRegrow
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

        /// <summary>The new health. Keeps the part of a point that is not yet whole in <paramref name="carry"/>.</summary>
        public static int Step(int health, int max, float perDay, float fraction, ref float carry)
        {
            if (health < 0) health = 0;
            if (perDay <= 0f || health >= max || fraction <= 0f) { carry = 0f; return health; }
            carry += perDay * max * fraction;
            int whole = (int)Math.Floor(carry);
            carry -= whole;
            long next = (long)health + whole;
            if (next >= max) { carry = 0f; return max; }
            return (int)next;
        }
    }
}
