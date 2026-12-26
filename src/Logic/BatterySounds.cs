using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The samples of the Battery Slime sounds. Pure, so a test can check them.</summary>
    public static class BatterySounds
    {
        public const int SampleRate = 22050;
        public const float ZapVolume = 0.7f;
        public const float StrikeVolume = 1f;
        /// <summary>Hearing range in metres of a charge zap.</summary>
        public const float ZapRange = 15f;

        /// <summary>A short rising zap, about a third of a second.</summary>
        public static float[] ZapSamples()
        {
            int n = (int)(SampleRate * 0.3f);
            var data = new float[n];
            double phase = 0.0;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                double f = 300.0 + 1500.0 * pos * pos;
                phase += 2.0 * Math.PI * f / SampleRate;
                float env = (float)Math.Sin(Math.PI * Math.Pow(pos, 0.5));
                float buzz = (float)Math.Sign(Math.Sin(phase)) * 0.25f + (float)Math.Sin(phase) * 0.6f;
                data[k] = 0.8f * env * buzz;
            }
            data[n - 1] = 0f;
            return data;
        }

        /// <summary>A crackle and sizzle: noise bursts that fade out, about one second.</summary>
        public static float[] CrackleSamples()
        {
            int n = SampleRate;
            var data = new float[n];
            var rng = new Random(7);
            float gate = 0f;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                if (k % 400 == 0) gate = rng.NextDouble() < 0.6 ? 1f : 0.15f;
                gate *= 0.9985f;
                float env = (float)Math.Pow(1f - pos, 1.5);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[k] = 0.9f * env * gate * noise;
            }
            data[n - 1] = 0f;
            return data;
        }
    }
}
