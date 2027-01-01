using System;

namespace GoodForBusiness.Logic
{
    /// <summary>A soft, slow breath for a napping slime: an airy inhale glides up, a soft falling "hoo" follows. Mono, loopable. Pure.</summary>
    public static class NapSnore
    {
        public const int SampleRate = 22050;
        public const float Seconds = 4f;
        public const float Peak = 0.8f;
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
            // Soft and cute: an airy inhale that glides up, then a falling "hoo" with a light flutter, then a short rest.
            double inLo = 0.0, inBand = 0.0;
            float aHi = 0.04f + 0.005f * variant, aLo = 0.012f + 0.002f * variant;
            double inStart = 520.0 + 25.0 * variant, inEnd = 680.0 + 25.0 * variant;
            double outStart = 340.0 + 12.0 * variant, outEnd = 250.0 + 10.0 * variant;
            double phaseIn = 0.0, phaseOut = 0.0;
            for (int k = 0; k < n; k++)
            {
                double pos = k / (double)n;
                double inhale = pos < 0.5 ? Math.Pow(Math.Sin(Math.PI * pos * 2.0), 2.0) : 0.0;
                double exhalePos = (pos - 0.5) / 0.4; // the last 0.1 of the loop is a rest
                double exhale = exhalePos >= 0.0 && exhalePos <= 1.0 ? Math.Pow(Math.Sin(Math.PI * exhalePos), 2.0) : 0.0;
                double noise = rng.NextDouble() * 2.0 - 1.0;
                inLo += aHi * (noise - inLo);
                inBand += aLo * (inLo - inBand);
                double air = (inLo - inBand) * 9.0 * inhale; // a band near the middle of the voice range
                double fin = inStart + (inEnd - inStart) * Math.Min(1.0, pos * 2.0);
                phaseIn += 2.0 * Math.PI * fin / SampleRate;
                double fout = (outStart + (outEnd - outStart) * Math.Max(0.0, Math.Min(1.0, exhalePos))) * (1.0 + 0.02 * Math.Sin(2.0 * Math.PI * 5.5 * k / SampleRate));
                phaseOut += 2.0 * Math.PI * fout / SampleRate;
                double voice = (Math.Sin(phaseOut) + 0.3 * Math.Sin(2.0 * phaseOut)) * 0.8 * exhale;
                double whistle = Math.Sin(phaseIn) * 0.25 * inhale;
                data[k] = (float)(air + whistle + voice);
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
        public const float Range = 12f;
        public const float Hysteresis = 1f;
        /// <summary>Source volume, and the 3D sound range: full up to MinMeters, linear to nothing at AudibleMeters.</summary>
        public const float Volume = 0.45f, MinMeters = 2f, AudibleMeters = 10f;

        /// <summary>Linear rolloff gain at a distance, as Unity does it.</summary>
        public static float Gain(float distance)
        {
            if (distance <= MinMeters) return 1f;
            if (distance >= AudibleMeters) return 0f;
            return 1f - (distance - MinMeters) / (AudibleMeters - MinMeters);
        }

        public static string LogText(ulong id, float distance, float volume)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Nap voice on #{0}, distance {1:0.0}, volume {2:0.00}", id, distance, volume);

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
