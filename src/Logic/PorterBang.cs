using System;

namespace GoodForBusiness.Logic
{
    /// <summary>A short bang: a sharp crack over a low-passed noise body and a falling thump. Pure samples.</summary>
    public static class PorterBang
    {
        public const int SampleRate = 22050;
        public const float Volume = 1f;
        public const float MinDistance = 4f;
        public const float MaxDistance = 40f;
        public const float Seconds = 0.35f;

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            var rng = new Random(7);
            double lp = 0;
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double noise = rng.NextDouble() * 2 - 1;
                lp += (noise - lp) * 0.25;
                // a thump that falls from 160 Hz to 70 Hz
                phase += 2 * Math.PI * (70 + 90 * Math.Exp(-12 * t)) / SampleRate;
                double crack = noise * Math.Exp(-60 * t); // a sharp click that speakers can show
                double env = Math.Exp(-9 * t) * Math.Min(1.0, i / 40.0);
                data[i] = (float)Math.Max(-0.95, Math.Min(0.95, (lp * 2.5 + Math.Sin(phase) * 0.9) * env * 0.7 + crack * 0.5));
            }
            return data;
        }
    }
}
