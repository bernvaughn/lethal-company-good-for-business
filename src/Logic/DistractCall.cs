using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Seeded bubbling-water clips for the Distraction Slime's player audio.</summary>
    public static class DistractCall
    {
        public const int SampleRate = 22050;
        public const float Seconds = 1.2f;
        public const float RepeatSeconds = 5f;
        public const int Variants = 4;
        public const int MinBubbles = 5, MaxBubbles = 8;
        public const int LowHz = 300, HighHz = 900;
        public const int MinSweepHz = 150, MaxSweepHz = 400;
        public const float Peak = 0.6f;

        public const float VolumeDefault = 0.5f;
        public const float VolumeMin = 0f;
        public const float VolumeMax = 1f;
        public const float MinDistance = 6f;
        public const float MaxDistance = 35f;
        public const float MaxDistanceTooBig = 50f;
        public const float PitchTooBig = 0.75f;

        public readonly struct Bubble
        {
            public readonly float Start, Length, FromHz, ToHz, Gain;

            public Bubble(float start, float length, float fromHz, float toHz, float gain)
            {
                Start = start;
                Length = length;
                FromHz = fromHz;
                ToHz = toHz;
                Gain = gain;
            }
        }

        public static Bubble[] Bubbles(int seed) => Bubbles(new Random(seed));

        private static Bubble[] Bubbles(Random random)
        {
            var bubbles = new Bubble[random.Next(MinBubbles, MaxBubbles + 1)];
            // Jitter each start within its slot. Leave room for the last bubble's tail.
            const float maxLength = 0.12f;
            float spacing = (Seconds - maxLength - 0.06f) / (bubbles.Length - 1);
            float jitter = Math.Min(0.05f, spacing - maxLength);
            for (int i = 0; i < bubbles.Length; i++)
            {
                float start = i * spacing + jitter * (float)random.NextDouble();
                float length = 0.05f + (maxLength - 0.05f) * (float)random.NextDouble();
                int rise = random.Next(MinSweepHz, MaxSweepHz + 1);
                int from = random.Next(LowHz, HighHz - rise + 1);
                float gain = 0.6f + 0.4f * (float)random.NextDouble();
                bubbles[i] = new Bubble(start, length, from, from + rise, gain);
            }
            return bubbles;
        }

        public static float[] Samples(int seed)
        {
            var random = new Random(seed);
            var data = new float[(int)(SampleRate * Seconds)];
            foreach (var bubble in Bubbles(random))
            {
                int start = (int)(bubble.Start * SampleRate);
                int length = (int)(bubble.Length * SampleRate);
                double phase = 0;
                float noise = 0f;
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)(length - 1);
                    float rise = t * (2f - t);
                    float hz = bubble.FromHz + (bubble.ToHz - bubble.FromHz) * rise;
                    // A 5 ms attack and a soft tail that reaches zero before the next pop.
                    float attack = Math.Min(1f, i / (0.005f * SampleRate));
                    float envelope = attack * (1f - t) * (float)Math.Exp(-3 * t);
                    // One-pole low pass at about 400 Hz.
                    noise += 0.11f * (2f * (float)random.NextDouble() - 1f - noise);
                    data[start + i] += bubble.Gain * envelope * ((float)Math.Sin(phase) + 0.04f * noise);
                    phase += 2.0 * Math.PI * hz / SampleRate;
                }
            }
            float peak = 0f;
            foreach (float sample in data) peak = Math.Max(peak, Math.Abs(sample));
            for (int i = 0; i < data.Length; i++) data[i] *= Peak / peak;
            return data;
        }

        // The lure RPC and a local turret hold can request the same call on one peer.
        public static bool ShouldPlay(bool lureCall, bool holdingTurret, float sinceCall)
            => holdingTurret ? sinceCall >= RepeatSeconds : lureCall;

        /// <summary>Roll from zero to Variants (exclusive), one fewer if a previous clip exists.</summary>
        public static int NextVariant(int last, int roll) => last >= 0 && roll >= last ? roll + 1 : roll;

        /// <summary>The source volume for a setting. NaN and values at or below 0 give 0; the rest clamp to 1.</summary>
        public static float SourceVolume(float setting)
        {
            if (float.IsNaN(setting) || setting <= VolumeMin) return 0f;
            return Math.Min(setting, VolumeMax);
        }

        public static float MaxDistanceFor(bool tooBig) => tooBig ? MaxDistanceTooBig : MaxDistance;

        public static float PitchFor(bool tooBig) => tooBig ? PitchTooBig : 1f;

        /// <summary>The linear rolloff gain at a distance: 1 inside the min distance, 0 beyond the max.</summary>
        public static float HeardGain(float meters, bool tooBig)
        {
            float max = MaxDistanceFor(tooBig);
            if (meters <= MinDistance) return 1f;
            if (meters >= max) return 0f;
            return 1f - (meters - MinDistance) / (max - MinDistance);
        }
    }
}
