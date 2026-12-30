using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The samples of a loud two-tone "wee-woo" siren. Pure, so a test can check it.</summary>
    public static class DistractSiren
    {
        public const int SampleRate = 22050;
        public const float HighHz = 960f;
        public const float LowHz = 640f;
        public const float CycleSeconds = 0.65f;
        public const int Cycles = 2;
        public const float Seconds = Cycles * CycleSeconds;
        public const float GlideSeconds = 0.03f;
        public const float FadeSeconds = 0.02f;
        public const float Peak = 0.85f;
        /// <summary>The host starts a new siren this often while the lure runs.</summary>
        public const float RepeatSeconds = 2.5f;

        public const float VolumeDefault = 1f;
        public const float VolumeMin = 0f;
        public const float VolumeMax = 1f;
        public const float MinDistance = 6f;
        public const float MaxDistance = 60f;
        public const float MaxDistanceTooBig = 90f;
        public const float PitchTooBig = 0.75f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0;
            double half = CycleSeconds / 2.0;
            for (int k = 0; k < n; k++)
            {
                double t = k / (double)SampleRate;
                double inCycle = t % CycleSeconds;
                bool highHalf = inCycle < half;
                double into = highHalf ? inCycle : inCycle - half;
                // glide from the other tone into this one at the start of each half
                double f = highHalf ? HighHz : LowHz;
                double from = highHalf ? LowHz : HighHz;
                if (into < GlideSeconds) f = from + (f - from) * (into / GlideSeconds);
                phase += 2.0 * Math.PI * f / SampleRate;
                float pos = k / (float)(n - 1);
                float fade = FadeSeconds / Seconds;
                float env = Math.Min(1f, Math.Min(pos / fade, (1f - pos) / fade));
                data[k] = Peak * env * (float)Math.Sin(phase);
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }

        /// <summary>The source volume for a setting. NaN and values at or below 0 give 0; the rest clamp to 1.</summary>
        public static float SourceVolume(float setting)
        {
            if (float.IsNaN(setting) || setting <= VolumeMin) return 0f;
            return Math.Min(setting, VolumeMax);
        }

        public static float MaxDistanceFor(bool tooBig) => tooBig ? MaxDistanceTooBig : MaxDistance;

        public static float PitchFor(bool tooBig) => tooBig ? PitchTooBig : 1f;

        /// <summary>The linear rolloff gain at a distance: 1 inside the min distance, 0 beyond the max.</summary>
        public static float HeardGain(float meters, bool tooBig)
        {
            float max = MaxDistanceFor(tooBig);
            if (meters <= MinDistance) return 1f;
            if (meters >= max) return 0f;
            return 1f - (meters - MinDistance) / (max - MinDistance);
        }
    }
}
