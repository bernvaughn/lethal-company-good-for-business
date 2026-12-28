using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One small falling note for a hurt slime. Higher for a small slime, lower for a big one. Pure, so a test can check it.</summary>
    public static class HurtNote
    {
        public const int SampleRate = 22050;
        public const float Seconds = 0.25f;
        public const float Peak = 0.9f;
        public const float AttackSeconds = 0.01f;
        public const float MinDistance = 3f;
        public const float MaxDistance = 25f;
        public const float VolumeDefault = 0.8f;
        public const float OldVolumeDefault = 0.3f;
        public const float DelaySeconds = 0.1f;
        public const float VolumeMin = 0f;
        public const float VolumeMax = 1f;
        public const float SmallHz = 900f;
        public const float LargeHz = 500f;
        public const float FallRatio = 0.6f;

        /// <summary>The start pitch for a size stage: 900 Hz at stage 0 down to 500 Hz at the largest, in even musical steps.</summary>
        public static float StartHz(int stage, int maxStage)
        {
            if (maxStage <= 0) return SmallHz;
            int s = Math.Min(Math.Max(0, stage), maxStage);
            return SmallHz * (float)Math.Pow(LargeHz / SmallHz, s / (double)maxStage);
        }

        public static float[] Samples(float startHz)
        {
            int n = (int)(SampleRate * Seconds);
            var data = new float[n];
            int attack = Math.Max(1, (int)(AttackSeconds * SampleRate));
            double phase = 0.0;
            for (int k = 0; k < n; k++)
            {
                float pos = k / (float)(n - 1);
                double hz = startHz * Math.Pow(FallRatio, pos);
                phase += 2.0 * Math.PI * hz / SampleRate;
                double fade = Math.Cos(Math.PI / 2.0 * pos);
                float env = (float)(fade * fade);
                if (k < attack) env *= (float)(0.5 * (1.0 - Math.Cos(Math.PI * k / attack)));
                data[k] = Peak * env * (float)Math.Sin(phase);
            }
            data[0] = 0f;
            data[n - 1] = 0f;
            return data;
        }
    }

    /// <summary>Host-side limit on hurt sounds: one per slime per 0.5 s, and three in any 0.5 s across all slimes.</summary>
    public class HurtSoundGate
    {
        public const float PerSlimeSeconds = 0.5f;
        public const float WindowSeconds = 0.5f;
        public const int MaxInWindow = 3;

        private readonly Dictionary<int, float> _last = new Dictionary<int, float>();
        private readonly List<float> _recent = new List<float>();

        public bool TryStart(int slimeId, float now)
        {
            _recent.RemoveAll(t => now - t >= WindowSeconds || t > now);
            if (_last.Count > 64)
            {
                var old = new List<int>();
                foreach (var kv in _last) if (now - kv.Value >= PerSlimeSeconds || kv.Value > now) old.Add(kv.Key);
                foreach (var k in old) _last.Remove(k);
            }
            if (_last.TryGetValue(slimeId, out var prev) && now >= prev && now - prev < PerSlimeSeconds) return false;
            if (_recent.Count >= MaxInWindow) return false;
            _last[slimeId] = now;
            _recent.Add(now);
            return true;
        }

        public void Reset()
        {
            _last.Clear();
            _recent.Clear();
        }
    }
}
