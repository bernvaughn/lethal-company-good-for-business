using System;

namespace GoodForBusiness.Logic
{
    /// <summary>A soft, slow breath for a napping slime: filtered noise swells in, a low hum fades out. Mono, loopable. Pure.</summary>
    public static class NapSnore
    {
        public const int SampleRate = 22050;
        public const float Seconds = 4f;
        public const float Peak = 0.5f;
        public const int Variants = 3;

        public static float Pitch(ulong id)
        {
            ulong h = id * 0xD6E8FEB86659FD93UL;
            h ^= h >> 32;
            return 0.85f + 0.30f * ((h & 0xFFFF) / 65535f);
        }

        /// <summary>Start offset into the loop, so two slimes do not breathe in step. 0 up to 1.</summary>
        public static float StartFraction(ulong id)
        {
            ulong h = id * 0x9E3779B97F4A7C15UL;
            h ^= h >> 27;
            return (h & 0xFFFF) / 65536f;
        }

        public static int VariantFor(ulong id) => (int)(id % Variants);

        public static float[] Samples(int variant)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            var rng = new Random(9100 + variant);
            double hum = 78.0 + 9.0 * variant;
            double low = 0.0, low2 = 0.0;
            float alpha = 0.08f + 0.02f * variant;
            for (int k = 0; k < n; k++)
            {
                double pos = k / (double)n;
                double breathIn = Math.Pow(Math.Sin(Math.PI * Math.Min(1.0, pos * 2.0)), 2.0) * (pos < 0.5 ? 1.0 : 0.0);
                double breathOut = (pos >= 0.5 ? Math.Pow(Math.Sin(Math.PI * (pos - 0.5) * 2.0), 2.0) : 0.0);
                double noise = rng.NextDouble() * 2.0 - 1.0;
                low += alpha * (noise - low);
                low2 += alpha * (low - low2);
                double hiss = low2 * 3.0 * breathIn;
                double tone = Math.Sin(2.0 * Math.PI * hum * k / SampleRate) * 0.5 * breathOut;
                data[k] = (float)(hiss + tone);
            }
            // a zero at both ends and the same slope: the envelopes are zero there, so the loop has no click.
            float peak = 0f;
            for (int k = 0; k < n; k++) peak = Math.Max(peak, Math.Abs(data[k]));
            float scale = peak > 0f ? Peak * 0.95f / peak : 0f;
            for (int k = 0; k < n; k++) data[k] *= scale;
            int fade = 64;
            for (int k = 0; k < fade; k++)
            {
                float f = k / (float)fade;
                data[k] *= f;
                data[n - 1 - k] *= f;
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }
    }

    /// <summary>Which nappers make a sound: the nearest few to the listener. A playing voice keeps its slot unless another is 1 m nearer.</summary>
    public static class NapVoices
    {
        public const int Max = 4;
        public const float Range = 8f;
        public const float Hysteresis = 1f;

        /// <summary>
        /// Returns the indexes into <paramref name="distances"/> that play, at most <paramref name="max"/>, nearest first.
        /// A voice that plays now (<paramref name="playing"/>) counts as <see cref="Hysteresis"/> nearer, so it keeps its slot
        /// unless another slime is that much nearer.
        /// </summary>
        public static int[] Pick(float[] distances, int max, float range, int[]? playing)
        {
            var list = new System.Collections.Generic.List<(int i, float score)>();
            for (int i = 0; i < distances.Length; i++)
            {
                if (distances[i] > range) continue;
                bool on = playing != null && Array.IndexOf(playing, i) >= 0;
                list.Add((i, distances[i] - (on ? Hysteresis : 0f)));
            }
            list.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : a.i.CompareTo(b.i));
            int n = Math.Min(max, list.Count);
            var result = new int[n];
            for (int k = 0; k < n; k++) result[k] = list[k].i;
            return result;
        }
    }
}
