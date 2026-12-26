using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The samples of a short, soft two-tone blip. Pure, so a test can check it.</summary>
    public static class ScoutChirp
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.22f;
        public const float Volume = 0.35f;

        /// <summary>A grown Scout chirps off the ship and in the facility; aboard only when ChirpOnShip is on.</summary>
        public static bool ShouldPlay(bool isScout, bool tooBig, bool inFacility, bool aboard, bool chirpOnShip)
            => isScout && !tooBig && (inFacility || !aboard || chirpOnShip);

        public static float[] Samples()
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)SampleRate;
                float f = k < n / 2 ? 660f : 880f;
                float phase = k < n / 2 ? t : t - Seconds / 2f;
                // fade in and out so it is soft and does not click
                float pos = k / (float)(n - 1);
                float env = (float)Math.Sin(Math.PI * pos);
                data[k] = 0.6f * env * (float)Math.Sin(2.0 * Math.PI * f * phase);
            }
            data[n - 1] = 0f;
            return data;
        }
    }
}
