using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure curves of the casino win dance. Level 1 small win, 2 big win, 3 jackpot. The dance is a whole number of hops that fill
    /// the time exactly, so every curve is 0 at the start and at the end.
    /// </summary>
    public static class CasinoDance
    {
        public static float HopHeight(int level) => level >= 3 ? 0.55f : level == 2 ? 0.4f : 0.28f;
        public static float HopsPerSecond(int level) => level >= 3 ? 2.2f : level == 2 ? 1.8f : 1.5f;

        /// <summary>The number of hops in the dance, at least 1.</summary>
        public static int Hops(float seconds, int level) => Math.Max(1, (int)Math.Round(seconds * HopsPerSecond(level)));

        // The hop number and the 0..1 position inside the hop. False outside the dance.
        private static bool Cycle(float t, float seconds, int level, out int hop, out float p)
        {
            hop = 0; p = 0f;
            if (seconds <= 0f || t <= 0f || t >= seconds) return false;
            int n = Hops(seconds, level);
            float x = t / seconds * n;
            hop = (int)Math.Floor(x);
            p = x - hop;
            return true;
        }

        /// <summary>Height above the floor in metres: repeated hops.</summary>
        public static float HopLift(float t, float seconds, int level)
            => Cycle(t, seconds, level, out _, out float p) ? HopHeight(level) * (float)Math.Sin(Math.PI * p) : 0f;

        /// <summary>Yaw in degrees. A small win twists left and right on each hop. A big win or jackpot spins a full turn per hop.</summary>
        public static float SpinDegrees(float t, float seconds, int level)
        {
            if (!Cycle(t, seconds, level, out _, out float p)) return 0f;
            if (level >= 2) return 360f * (p * p * (3f - 2f * p));
            return 35f * (float)Math.Sin(2.0 * Math.PI * p);
        }

        /// <summary>Squash 0..1 as the slime lands: at the start of each hop.</summary>
        public static float Squash(float t, float seconds, int level = 1)
        {
            if (!Cycle(t, seconds, level, out _, out float p)) return 0f;
            return p < 0.2f ? (float)Math.Sin(Math.PI * p / 0.2f) : 0f;
        }
    }
}
