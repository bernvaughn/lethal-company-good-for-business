using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The samples of the short bright win chime. Level 1 is two rising notes, 2 is three, 3 is an arpeggio with a sparkle tail.</summary>
    public static class CasinoChime
    {
        public const int SampleRate = 22050;
        public const float Volume = 0.5f;

        private static readonly float[] Small = { 784f, 1047f };
        private static readonly float[] Big = { 784f, 1047f, 1319f };
        private static readonly float[] Jack = { 523f, 659f, 784f, 1047f, 1319f, 1568f };

        public static float Seconds(int level) => level <= 1 ? 0.3f : level == 2 ? 0.5f : 1.1f;

        public static float[] Samples(int level)
        {
            if (level < 1) level = 1;
            if (level > 3) level = 3;
            var notes = level == 1 ? Small : level == 2 ? Big : Jack;
            float total = Seconds(level);
            int n = (int)(SampleRate * total);
            var data = new float[n];
            float step = (level == 3 ? 0.11f : 0.12f);
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(k * step * SampleRate);
                float len = Math.Min(0.22f + (k == notes.Length - 1 ? 0.2f : 0f), total - k * step);
                int count = Math.Min((int)(len * SampleRate), n - start);
                for (int s = 0; s < count; s++)
                {
                    float t = s / (float)SampleRate;
                    float env = (float)(Math.Min(1.0, s / 100.0) * Math.Exp(-5.0 * t / len));
                    data[start + s] += 0.35f * env * (float)Math.Sin(2.0 * Math.PI * notes[k] * t);
                }
            }
            if (level == 3)
            {
                // A sparkle tail: quick high notes that fade out.
                int from = (int)(0.6f * SampleRate);
                for (int s = from; s < n; s++)
                {
                    float t = (s - from) / (float)SampleRate;
                    float fade = 1f - (s - from) / (float)(n - from);
                    float f = 2093f + 400f * (float)Math.Sin(t * 40.0);
                    data[s] += 0.12f * fade * fade * (float)Math.Sin(2.0 * Math.PI * f * t);
                }
            }
            for (int s = 0; s < n; s++)
            {
                float v = data[s] * 0.8f; // headroom: chords add up
                data[s] = v > 0.95f ? 0.95f : v < -0.95f ? -0.95f : v;
            }
            data[n - 1] = 0f;
            return data;
        }
    }
}
