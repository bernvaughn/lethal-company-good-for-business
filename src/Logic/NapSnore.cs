using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Renders one soft sine bubble into a clip. A rising tone with a soft envelope and no noise. Pure.</summary>
    internal static class NapBubbles
    {
        public static void Render(float[] data, DistractCall.Bubble b, float attackSeconds)
        {
            int start = (int)(b.Start * NapSnore.SampleRate);
            int len = (int)(b.Length * NapSnore.SampleRate);
            if (len < 2) return;
            double phase = 0.0;
            for (int i = 0; i < len; i++)
            {
                int k = start + i;
                if (k < 0 || k >= data.Length) break;
                double t = i / (double)len;
                double hz = b.FromHz + (b.ToHz - b.FromHz) * t * t;
                phase += 2.0 * Math.PI * hz / NapSnore.SampleRate;
                double attack = Math.Min(1.0, t * b.Length / attackSeconds);
                double env = attack * (1.0 - t) * (1.0 - t);
                data[k] += (float)((Math.Sin(phase) + 0.15 * Math.Sin(2.0 * phase)) * env * b.Gain);
            }
        }

        public static float[] Clip(float seconds, DistractCall.Bubble[] bubbles, float attackSeconds, float peak)
        {
            var data = new float[(int)(NapSnore.SampleRate * seconds)];
            foreach (var b in bubbles) Render(data, b, attackSeconds);
            float max = 0f;
            foreach (var x in data) max = Math.Max(max, Math.Abs(x));
            if (max > 0f) for (int k = 0; k < data.Length; k++) data[k] *= peak / max;
            data[0] = 0f;
            data[data.Length - 1] = 0f;
            return data;
        }
    }

    /// <summary>A soft, slow sleep sound for a napping slime: two to four low round bubbles that rise and pop, then a long rest. Mono, loopable. Pure.</summary>
    public static class NapSnore
    {
        public const int SampleRate = 22050;
        public const float Seconds = 6f;
        public const float Peak = 0.5f;
        public const int Variants = 6;
        public const int MinBubbles = 2, MaxBubbles = 4;
        public const int LowHz = 170, HighHz = 300;
        /// <summary>The bubbles sit in the first part of the loop. The rest is silent.</summary>
        public const float ActiveFraction = 0.58f;
        public const float AttackSeconds = 0.025f;

        public static DistractCall.Bubble[] Bubbles(int variant)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            var rng = new Random(9100 + variant);
            int count = MinBubbles + variant % (MaxBubbles - MinBubbles + 1);
            float slot = Seconds * ActiveFraction / count;
            var list = new DistractCall.Bubble[count];
            for (int i = 0; i < count; i++)
            {
                float length = 0.18f + 0.12f * (float)rng.NextDouble();
                float start = slot * i + (slot - length) * (float)rng.NextDouble();
                float from = LowHz + (float)rng.NextDouble() * (HighHz - LowHz - 90);
                float to = Math.Min(HighHz, from + 40f + 50f * (float)rng.NextDouble());
                float gain = 0.6f + 0.4f * (float)rng.NextDouble();
                list[i] = new DistractCall.Bubble(start, length, from, to, gain);
            }
            return list;
        }

        public static float[] Samples(int variant)
            => NapBubbles.Clip(Seconds, Bubbles(variant), AttackSeconds, Peak);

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
    }

    /// <summary>Which nappers make a sound: the nearest few to the listener. A playing voice keeps its slot unless another is 1 m nearer.</summary>
    public static class NapVoices
    {
        public const int Max = 4;
        public const float Range = 12f;
        public const float Hysteresis = 1f;
        /// <summary>The 3D sound range: full up to MinMeters, linear to nothing at AudibleMeters.</summary>
        public const float MinMeters = 2f, AudibleMeters = 10f;
        /// <summary>The <c>[Napping] NapSoundVolume</c> setting: default and range.</summary>
        public const float VolumeDefault = 0.35f, VolumeMin = 0f, VolumeMax = 1f;

        /// <summary>The source volume for a setting. NaN and values at or below 0 give 0; the rest clamp to 1.</summary>
        public static float SourceVolume(float setting)
        {
            if (float.IsNaN(setting) || setting <= VolumeMin) return 0f;
            return Math.Min(setting, VolumeMax);
        }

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
