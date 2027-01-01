using System;

namespace GoodForBusiness.Logic
{
    /// <summary>How a napping slime looks when it wakes. The host picks it from the wake reason and syncs it as an int.</summary>
    public enum WakeShow { None = 0, Short = 1, Full = 2 }

    /// <summary>Which face a waking slime shows. Own means its normal emotion face.</summary>
    public enum WakeFace { Own = 0, Asleep = 1, Yawn = 2 }

    /// <summary>
    /// The wake-up look, as numbers. Pure. Look only: the host never waits for it. Times are seconds after the wake edge.
    /// Full is a yawn and stretch (about 1 s). Short is the small stretch and one blink. None goes straight to the own face.
    /// </summary>
    public static class NapWake
    {
        public const float YawnSeconds = 0.75f, OpenSeconds = 0.10f, BlinkSeconds = 0.12f;
        public const float FullSeconds = YawnSeconds + OpenSeconds + BlinkSeconds;
        public const float ShortSeconds = NapPose.StretchSeconds + NapPose.BlinkSeconds;
        public const float Stretch = NapPose.StretchHeight;
        public const float FullDelayMax = 0.25f, ShortDelayMax = 0.4f;

        /// <summary>The wake show for a reason. No default branch: a test walks every reason.</summary>
        public static WakeShow ShowFor(WakeReason reason)
        {
            switch (reason)
            {
                case WakeReason.Job:
                case WakeReason.Backstop:
                case WakeReason.Rested:
                case WakeReason.Player:
                case WakeReason.Look:
                    return WakeShow.Full;
                case WakeReason.Danger: // the small wake-up, then the scared face. Never a yawn.
                case WakeReason.Recall:
                case WakeReason.TakeOff:
                case WakeReason.Landing:
                case WakeReason.Feed:
                case WakeReason.LandedOn:
                case WakeReason.Overlap:
                case WakeReason.KeepClear:
                case WakeReason.StateChanged:
                    return WakeShow.Short;
                case WakeReason.Hit:
                case WakeReason.Hold:
                case WakeReason.Despawn:
                    return WakeShow.None;
            }
            return WakeShow.None;
        }

        /// <summary>True when the reason is a danger wake: the host rests 0 s and shows the scared face at once.</summary>
        public static bool IsDanger(WakeReason reason) => reason == WakeReason.Danger || reason == WakeReason.Hit;

        /// <summary>A per-slime wait before the show starts, from the id, so a herd does not move in step. Danger waits 0.</summary>
        public static float DelaySeconds(ulong id, WakeShow show, bool danger = false)
        {
            if (danger || show == WakeShow.None) return 0f;
            ulong h = id * 0x9E3779B97F4A7C15UL;
            h ^= h >> 29;
            float f = (h & 0xFFFF) / 65536f;
            return f * (show == WakeShow.Full ? FullDelayMax : ShortDelayMax);
        }

        public static float Length(WakeShow show) => show == WakeShow.Full ? FullSeconds : show == WakeShow.Short ? ShortSeconds : 0f;

        /// <summary>Body height factor t seconds after the show started (delay already removed). 1 outside the stretch.</summary>
        public static float Height(WakeShow show, float t)
        {
            float len = show == WakeShow.Full ? YawnSeconds : show == WakeShow.Short ? NapPose.StretchSeconds : 0f;
            if (len <= 0f || t <= 0f || t >= len) return 1f;
            return 1f + (Stretch - 1f) * (float)Math.Sin(Math.PI * t / len);
        }

        /// <summary>Face t seconds after the wake edge. Before the show starts (t below 0) the slime still looks asleep.</summary>
        public static WakeFace Face(WakeShow show, float t)
        {
            if (show == WakeShow.None) return WakeFace.Own;
            if (t < 0f) return WakeFace.Asleep;
            if (show == WakeShow.Full)
            {
                if (t < YawnSeconds) return WakeFace.Yawn;
                if (t < YawnSeconds + OpenSeconds) return WakeFace.Own;
                return t < FullSeconds ? WakeFace.Asleep : WakeFace.Own; // the one blink
            }
            return t >= NapPose.StretchSeconds && t < ShortSeconds ? WakeFace.Asleep : WakeFace.Own; // the small stretch, then one blink
        }

        /// <summary>True once the show is over, so the normal look takes back.</summary>
        public static bool Done(WakeShow show, float t) => show == WakeShow.None || t >= Length(show);

        /// <summary>Only a Full show makes a sound.</summary>
        public static bool HasSound(WakeShow show) => show == WakeShow.Full;

        /// <summary>A scared or hurt face ends any yawn at once.</summary>
        public static bool Cancels(SlimeEmotion e) => e == SlimeEmotion.Scared || e == SlimeEmotion.Hurt;

        /// <summary>A slime does show work only when it is drawn and within the Zzz range of the camera.</summary>
        public static bool Shows(bool rendererVisible, float metersToCamera) => rendererVisible && metersToCamera <= NapZzz.Range;
    }

    /// <summary>The yawn sound: a soft "aah" that rises and falls. Mono, about 0.7 s. Pure.</summary>
    public static class NapYawn
    {
        public const int SampleRate = NapSnore.SampleRate;
        public const float Seconds = 0.7f, Peak = 0.8f;
        public const int Variants = 3;

        public static float[] Samples(int variant)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0.0;
            float max = 0f;
            for (int k = 0; k < n; k++)
            {
                double pos = k / (double)n;
                double env = Math.Pow(Math.Sin(Math.PI * pos), 2.0);
                double f = (300.0 + 18.0 * variant) * (1.0 + 0.35 * Math.Sin(Math.PI * pos)); // the pitch lifts then falls
                phase += 2.0 * Math.PI * f / SampleRate;
                double v = (Math.Sin(phase) + 0.35 * Math.Sin(2.0 * phase) + 0.1 * Math.Sin(3.0 * phase)) * env;
                data[k] = (float)v;
                max = Math.Max(max, Math.Abs(data[k]));
            }
            if (max > 0f) for (int k = 0; k < n; k++) data[k] *= Peak / max;
            data[0] = 0f; data[n - 1] = 0f;
            return data;
        }
    }
}
