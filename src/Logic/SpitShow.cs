using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Timing and height of the arc an item flies when an Equipment Slime spits it out.</summary>
    public static class SpitArc
    {
        public const float MinSeconds = 0.5f;
        public const float MaxSeconds = 0.9f;

        /// <summary>Flight time: slow enough to see from a few metres.</summary>
        public static float Duration(float distance)
        {
            if (float.IsNaN(distance) || distance < 0f) distance = 0f;
            float s = 0.45f + 0.1f * distance;
            return Math.Max(MinSeconds, Math.Min(MaxSeconds, s));
        }

        /// <summary>Height of the arc above the straight line. Bigger bodies get a higher arc.</summary>
        public static float Peak(float distance, float bodyHeight)
        {
            if (float.IsNaN(distance) || distance < 0f) distance = 0f;
            if (float.IsNaN(bodyHeight) || bodyHeight < 0f) bodyHeight = 0f;
            float p = 0.4f + 0.15f * distance + 0.1f * bodyHeight;
            return Math.Max(0.5f, Math.Min(0.9f, p));
        }
    }

    /// <summary>The samples of a short falling "bloop". Pure, so a test can check it.</summary>
    public static class SpitBloop
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.18f;
        public const float Volume = 0.7f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0.0;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                double f = 700.0 + (250.0 - 700.0) * pos;
                phase += 2.0 * Math.PI * f / SampleRate;
                float env = (float)Math.Sin(Math.PI * Math.Pow(pos, 0.6));
                data[k] = 0.8f * env * (float)Math.Sin(phase);
            }
            data[n - 1] = 0f;
            return data;
        }
    }

    /// <summary>A short two-note falling "uh-oh", for a Cooking Slime that finds no recipe. Pure, so a test can check it.</summary>
    public static class NoRecipeSound
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.45f;
        public const float Volume = 0.6f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0.0;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)SampleRate;
                bool first = t < 0.18f;
                bool second = t >= 0.23f && t < 0.43f;
                if (!first && !second) continue;
                float local = first ? t / 0.18f : (t - 0.23f) / 0.20f;
                double f = first ? 330.0 : 220.0;
                phase += 2.0 * Math.PI * f / SampleRate;
                float env = (float)Math.Sin(Math.PI * local);
                double s = Math.Sin(phase);
                data[k] = 0.5f * env * (float)Math.Sign(s) * 0.6f + 0.4f * env * (float)s;
            }
            data[n - 1] = 0f;
            return data;
        }
    }

    /// <summary>One soft low note for a refused item: a sine with a soft attack and a fade. Pure, so a test can check it.</summary>
    public static class RefuseNote
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.2f;
        public const float Hz = 196f;
        public const float Peak = 0.35f;
        public const float AttackSeconds = 0.02f;
        public const float MinDistance = 2f;
        public const float MaxDistance = 15f;
        public const float VolumeDefault = 0.25f;
        public const float VolumeMin = 0f;
        public const float VolumeMax = 1f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            int attack = (int)(AttackSeconds * SampleRate);
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                double fade = Math.Cos(Math.PI / 2.0 * pos);
                float env = (float)(fade * fade);
                if (k < attack) env *= (float)(0.5 * (1.0 - Math.Cos(Math.PI * k / attack)));
                data[k] = Peak * env * (float)Math.Sin(2.0 * Math.PI * Hz * k / SampleRate);
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }
    }

    /// <summary>A short dry crunch for a chew: three noise clicks with a fixed seed. Pure, so a test can check it.</summary>
    public static class CrunchSound
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.12f;
        public const float Volume = 0.7f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            var rng = new Random(1234);
            float[] starts = { 0f, 0.04f, 0.08f };
            foreach (var st in starts)
            {
                int from = (int)(st * SampleRate);
                int len = (int)(0.03f * SampleRate);
                for (int k = 0; k < len && from + k < n; k++)
                {
                    float env = (float)Math.Exp(-6.0 * k / len);
                    data[from + k] += 0.6f * env * (float)(rng.NextDouble() * 2.0 - 1.0);
                }
            }
            for (int k = 0; k < n; k++) data[k] = Math.Max(-1f, Math.Min(1f, data[k]));
            data[n - 1] = 0f;
            return data;
        }
    }

    /// <summary>The small happy dance after a drop: squash and stretch plus a wiggle.</summary>
    public static class SlimeDance
    {
        public const float Seconds = 6f;
        public const float Ease = 0.3f;
        public const float Hz = 2.5f;
        public const float StretchAmount = 0.18f;
        public const float WiggleAmount = 12f;

        private static float Envelope(float t, float seconds)
        {
            if (t <= 0f || t >= seconds) return 0f;
            float a = Math.Min(1f, t / Ease);
            float b = Math.Min(1f, (seconds - t) / Ease);
            return Math.Min(a, b);
        }

        /// <summary>Vertical scale factor. 1 is rest.</summary>
        public static float Stretch(float t, float seconds = Seconds)
        {
            return 1f + StretchAmount * Envelope(t, seconds) * (float)Math.Sin(2.0 * Math.PI * Hz * t);
        }

        /// <summary>Yaw wiggle in degrees. 0 is rest.</summary>
        public static float WiggleDegrees(float t, float seconds = Seconds)
        {
            return WiggleAmount * Envelope(t, seconds) * (float)Math.Sin(2.0 * Math.PI * Hz * 0.5 * t);
        }

        /// <summary>Open-ended envelope: ramps in over Ease, holds, ramps out over Ease after the stop. sinceStop is null while it runs.</summary>
        public static float OpenEnvelope(float sinceStart, float? sinceStop)
        {
            if (sinceStart <= 0f) return 0f;
            float a = Math.Min(1f, sinceStart / Ease);
            if (!sinceStop.HasValue) return a;
            float b = Math.Max(0f, 1f - sinceStop.Value / Ease);
            return Math.Min(a, b);
        }

        public static float StretchOpen(float t, float envelope)
        {
            return 1f + StretchAmount * envelope * (float)Math.Sin(2.0 * Math.PI * Hz * t);
        }

        /// <summary>The Distraction Slime's show-off dance: a little faster and bigger than the happy dance.</summary>
        public const float ShowOffHz = 3.2f;
        public const float ShowOffStretch = 0.24f;
        public const float ShowOffWiggle = 18f;

        public static float StretchShowOff(float t, float envelope)
        {
            return 1f + ShowOffStretch * envelope * (float)Math.Sin(2.0 * Math.PI * ShowOffHz * t);
        }

        public static float WiggleShowOff(float t, float envelope)
        {
            return ShowOffWiggle * envelope * (float)Math.Sin(2.0 * Math.PI * ShowOffHz * 0.5 * t);
        }

        public static float WiggleOpen(float t, float envelope)
        {
            return WiggleAmount * envelope * (float)Math.Sin(2.0 * Math.PI * Hz * 0.5 * t);
        }
    }
}
