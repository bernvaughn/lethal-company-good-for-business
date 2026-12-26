using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The samples of a loud two-tone "wee-woo" siren. Pure, so a test can check it.</summary>
    public static class DistractSiren
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.6f;
        public const float Volume = 0.8f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                // a pitch that rises 500 -> 900 Hz in the first half and falls in the second
                float f = pos < 0.5f ? 500f + 800f * pos : 500f + 800f * (1f - pos);
                phase += 2.0 * Math.PI * f / SampleRate;
                float env = Math.Min(1f, Math.Min(pos / 0.05f, (1f - pos) / 0.05f));
                data[k] = 0.85f * env * (float)Math.Sin(phase);
            }
            data[n - 1] = 0f;
            return data;
        }
    }
}
