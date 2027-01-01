using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The look of a nap, as numbers. Pure. A body height factor below 1 is flatter.</summary>
    public static class NapPose
    {
        public const float SettleSeconds = 0.6f, NapHeight = 0.80f, BreathHz = 0.22f, BreathAmount = 0.07f;
        public const float StretchSeconds = 0.3f, StretchHeight = 1.12f, BlinkSeconds = 0.12f;

        /// <summary>0 at the start of the nap, 1 once settled. Smooth.</summary>
        public static float Settle(float secondsAsleep)
        {
            float t = Math.Max(0f, Math.Min(1f, secondsAsleep / SettleSeconds));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Height factor while asleep: settles to 0.80, then breathes plus or minus 7 % at 0.22 Hz (the squash keeps the volume, so the body widens as it sinks). Phase comes from the slime id.</summary>
        public static float Height(float secondsAsleep, float time, float phase)
        {
            float k = Settle(secondsAsleep);
            float breath = BreathAmount * (float)Math.Sin(2.0 * Math.PI * BreathHz * time + phase) * k;
            return 1f + (NapHeight - 1f) * k + breath;
        }

        /// <summary>Height factor while waking: a short stretch up, then back to 1. Zero time gives 1.</summary>
        public static float WakeHeight(float secondsSinceWake)
        {
            if (secondsSinceWake <= 0f || secondsSinceWake >= StretchSeconds) return 1f;
            return 1f + (StretchHeight - 1f) * (float)Math.Sin(Math.PI * secondsSinceWake / StretchSeconds);
        }

        /// <summary>True for the one blink after the stretch: the Asleep face for 0.12 s.</summary>
        public static bool Blinking(float secondsSinceWake)
            => secondsSinceWake >= StretchSeconds && secondsSinceWake < StretchSeconds + BlinkSeconds;

        /// <summary>The face shows Asleep while napping and during the blink.</summary>
        public static bool ShowAsleep(bool napping, float secondsSinceWake) => napping || Blinking(secondsSinceWake);

        public static float Phase(ulong id) => (id * 0.6180339f % 1f) * (float)(2.0 * Math.PI);
    }
}
