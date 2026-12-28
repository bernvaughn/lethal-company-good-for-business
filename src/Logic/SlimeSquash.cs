using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Where a slime is in a hop, for the squash and stretch.</summary>
    public enum HopPhase
    {
        None,
        TakeOff,
        Air,
        /// <summary>A deep crouch while squeezing through the ship door.</summary>
        Squeeze,
    }

    /// <summary>
    /// Squash and stretch maths. One factor s drives the body: height scales by s, width and depth by 1/sqrt(s).
    /// The volume stays constant. Visual only.
    /// </summary>
    public static class SlimeSquash
    {
        public const float BobAmount = 0.10f;
        public const float HopAmount = 0.25f;
        public const float TakeOffDepth = 0.2f;
        public const float TakeOffSeconds = 0.12f;
        public const float SqueezeDepth = 0.45f;
        public const float SqueezeSeconds = 0.4f;
        public const float SettleSeconds = 0.4f;
        public const float WobbleAmount = 0.06f;
        private const float LandSeconds = 0.16f;
        private const float BobRate = 1.5f * (float)Math.PI;
        private const float MinS = 0.5f;
        private const float MaxS = 1.5f;

        /// <summary>Width and depth factor, and height factor, for stretch s. Volume is constant.</summary>
        public static (float xz, float y) Scale(float s)
        {
            s = Math.Max(MinS, Math.Min(MaxS, s));
            return (1f / (float)Math.Sqrt(s), s);
        }

        /// <summary>Body height offset that keeps the flat bottom on the floor line. baseY is the unscaled offset.</summary>
        public static float BodyLift(float baseY, float s) => baseY * Math.Max(MinS, Math.Min(MaxS, s));

        /// <summary>Resting bob. Tall at the top of the bob, short at the bottom.</summary>
        public static float Bob(float time, float phase) =>
            1f + BobAmount * (float)Math.Sin(time * BobRate + phase);

        /// <summary>Stretch factor for a hop. t is 0..1 within the phase. secondsSinceLanding is used when the phase is None.</summary>
        public static float Hop(HopPhase phase, float t, float secondsSinceLanding)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            switch (phase)
            {
                case HopPhase.TakeOff:
                    return 1f - TakeOffDepth * Smooth(t);
                case HopPhase.Squeeze:
                    return 1f - SqueezeDepth * Smooth(t);
                case HopPhase.Air:
                    if (t < 0.2f) return Lerp(1f - TakeOffDepth, 1f + HopAmount, Smooth(t / 0.2f));
                    if (t < 0.5f) return Lerp(1f + HopAmount, 1.05f, Smooth((t - 0.2f) / 0.3f));
                    return Lerp(1.05f, 1f, Smooth((t - 0.5f) / 0.5f));
                default:
                    return Landing(secondsSinceLanding);
            }
        }

        private static float Landing(float tau)
        {
            if (tau < 0f || tau >= SettleSeconds) return 1f;
            if (tau < LandSeconds) return 1f - HopAmount * (float)Math.Sin(Math.PI * tau / LandSeconds);
            return 1f + WobbleAmount * (float)Math.Sin(Math.PI * (tau - LandSeconds) / (SettleSeconds - LandSeconds));
        }

        public const float BounceSeconds = 0.7f;
        private const float BounceDownSeconds = 0.08f;

        /// <summary>Stretch factor for a player bounce. A quick squash, then a decaying jelly wobble. 1 outside 0..BounceSeconds.</summary>
        public static float Bounce(float t, float strength)
        {
            if (t < 0f || t >= BounceSeconds) return 1f;
            strength = Math.Max(0f, Math.Min(1f, strength));
            float depth = 0.35f * strength;
            if (t < BounceDownSeconds) return 1f - depth * Smooth(t / BounceDownSeconds);
            float u = (t - BounceDownSeconds) / (BounceSeconds - BounceDownSeconds);
            float w = 1f - depth * (float)(Math.Exp(-4.0 * u) * Math.Cos(2.0 * Math.PI * 3 * u)) * (1f - u);
            return w;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
