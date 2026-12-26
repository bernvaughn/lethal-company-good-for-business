using System;

namespace GoodForBusiness.Logic
{
    /// <summary>A muffled bang: a low-passed noise burst with a fast decay. Pure samples, like <see cref="ProspectorSniff"/>.</summary>
    public static class PorterBang
    {
        public const int SampleRate = 22050;
        public const float Volume = 0.7f;
        public const float Seconds = 0.35f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            var rng = new Random(7);
            double lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double noise = rng.NextDouble() * 2 - 1;
                lp += (noise - lp) * 0.08; // a one-pole low-pass keeps it muffled
                double thump = Math.Sin(2 * Math.PI * 70 * (i / (double)SampleRate));
                double env = Math.Exp(-9 * t) * Math.Min(1.0, i / 40.0);
                data[i] = (float)((lp * 3.0 + thump * 0.5) * env * 0.6);
            }
            return data;
        }
    }
}
