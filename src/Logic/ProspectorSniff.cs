using System;

namespace GoodForBusiness.Logic
{
    /// <summary>A short rising sniff. Pure samples, like <see cref="ScoutChirp"/>.</summary>
    public static class ProspectorSniff
    {
        public const int SampleRate = 22050;
        public const float Volume = 0.6f;
        public const float Seconds = 0.28f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double freq = 500 + 900 * t;
                phase += 2 * Math.PI * freq / SampleRate;
                double env = Math.Sin(Math.PI * t);
                // Two quick pulses: sniff, sniff.
                double pulse = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 2 * t * 2 - Math.PI / 2);
                data[i] = (float)(Math.Sin(phase) * env * pulse * 0.5);
            }
            return data;
        }
    }
}
