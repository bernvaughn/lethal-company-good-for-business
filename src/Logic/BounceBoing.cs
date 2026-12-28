using System;

namespace GoodForBusiness.Logic
{
    /// <summary>A soft boing for a bounce. The pitch swoops up, then down, with a light vibrato. Lower for a big slime. Pure.</summary>
    public static class BounceBoing
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.3f;
        public const float Peak = 0.8f;
        public const float AttackSeconds = 0.008f;
        public const float MinDistance = 3f;
        public const float MaxDistance = 28f;
        public const float SmallHz = 260f;
        public const float LargeHz = 150f;

        public static float BaseHz(int stage, int maxStage)
        {
            if (maxStage <= 0) return SmallHz;
            int s = Math.Min(Math.Max(0, stage), maxStage);
            return SmallHz * (float)Math.Pow(LargeHz / SmallHz, s / (double)maxStage);
        }

        /// <summary>The volume: the setting times 0.4 (soft landing) to 1 (hard landing).</summary>
        public static float Volume(float setting, float strength)
        {
            float s = Math.Max(0f, Math.Min(1f, strength));
            return Math.Max(0f, Math.Min(1f, setting)) * (0.4f + 0.6f * s);
        }

        public static float[] Samples(float baseHz)
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            int attack = Math.Max(1, (int)(AttackSeconds * SampleRate));
            double phase = 0.0;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                double swoop = 1.0 + 0.9 * Math.Sin(Math.PI * Math.Min(1.0, pos * 1.6)) * (1.0 - pos);
                double vib = 1.0 + 0.03 * Math.Sin(2.0 * Math.PI * 28.0 * pos * Seconds);
                phase += 2.0 * Math.PI * baseHz * swoop * vib / SampleRate;
                double fade = Math.Cos(Math.PI / 2.0 * pos);
                float env = (float)(fade * fade);
                if (k < attack) env *= (float)(0.5 * (1.0 - Math.Cos(Math.PI * k / attack)));
                data[k] = Peak * env * (float)(Math.Sin(phase) + 0.25 * Math.Sin(2.0 * phase)) / 1.25f;
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }
    }
}
