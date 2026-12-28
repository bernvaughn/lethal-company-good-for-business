using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure maths for the cloud of motes around a too-big Scout Slime. Same input gives the same output on every peer.</summary>
    public static class ScoutMoteCloud
    {
        public const int SmallCount = 12;
        public const int BigCount = 18;
        public const int MaxMotes = 18;
        public const float FadeSeconds = 1f;
        public const float SpinRadPerSecond = 0.35f;

        /// <summary>18 motes above the first too-big stage, else 12.</summary>
        public static int Count(int stage, int firstTooBig) => stage > firstTooBig ? BigCount : SmallCount;

        /// <summary>Offset of mote i from the body centre. Every part scales with radius. The length is above 1.25 radius.</summary>
        public static (float x, float y, float z) Offset(int i, int count, float time, float radius)
        {
            if (count < 1) count = 1;
            double frac = i * 0.618033988749895;
            frac -= Math.Floor(frac);
            double angle = 2.0 * Math.PI * i / count + frac * 2.0 * Math.PI * 0.25 + time * SpinRadPerSecond;
            // Per-mote ring distance 1.3 .. 1.6 and height -0.4 .. 0.7 radius, with a small bob.
            float ring = 1.3f + 0.3f * (float)frac;
            float bob = 0.1f * (float)Math.Sin(time * 0.9 + i * 1.7);
            float h = -0.4f + 1.1f * (float)((frac * 3.0) % 1.0) + bob;
            h = Math.Max(-0.4f, Math.Min(0.7f, h));
            float d = ring * radius;
            return ((float)Math.Cos(angle) * d, h * radius, (float)Math.Sin(angle) * d);
        }

        /// <summary>Cloud strength with no active trail.</summary>
        public const float NoTrailStrength = 0.4f;

        /// <summary>0 when not wanted, else 1 with a trail and 0.4 without.</summary>
        public static float Target(bool want, bool trailActive) => !want ? 0f : (trailActive ? 1f : NoTrailStrength);

        /// <summary>Moves alpha toward target at 1 / FadeSeconds per second, without overshoot.</summary>
        public static float Step(float alpha, float dt, float target)
        {
            float d = dt / FadeSeconds;
            if (alpha < target) return Math.Min(target, alpha + d);
            if (alpha > target) return Math.Max(target, alpha - d);
            return alpha;
        }

        /// <summary>How many of count motes show at this strength.</summary>
        public static int Shown(int count, float strength)
        {
            int n = (int)Math.Ceiling(count * (double)strength - 1e-6);
            return n < 0 ? 0 : (n > count ? count : n);
        }

        /// <summary>Mote size factor: full size from the faint level up, shrinking only in a fade below it.</summary>
        public static float MoteScale(float strength)
        {
            float v = strength / NoTrailStrength;
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }
    }
}
