using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class NapBubbleSoundTests
    {
        private static int LongestZeroRunWrapped(float[] d)
        {
            int best = 0, run = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < d.Length; k++)
                {
                    if (d[k] == 0f) { run++; best = Math.Max(best, run); } else run = 0;
                }
            return Math.Min(best, d.Length);
        }

        [Fact]
        public void LoopBubblesAreLowSlowAndFewAndHaveNoNoise()
        {
            for (int v = 0; v < NapSnore.Variants; v++)
            {
                var bubbles = NapSnore.Bubbles(v);
                Assert.InRange(bubbles.Length, NapSnore.MinBubbles, NapSnore.MaxBubbles);
                foreach (var b in bubbles)
                {
                    Assert.InRange(b.FromHz, NapSnore.LowHz, NapSnore.HighHz);
                    Assert.InRange(b.ToHz, NapSnore.LowHz, NapSnore.HighHz);
                    Assert.True(b.ToHz > b.FromHz);
                    Assert.InRange(b.Length, 0.18f, 0.30f + 0.001f);
                    Assert.True(b.Start + b.Length <= NapSnore.Seconds * NapSnore.ActiveFraction + 0.001f);
                }
                var d = NapSnore.Samples(v);
                Assert.Equal((int)(NapSnore.SampleRate * NapSnore.Seconds), d.Length);
                foreach (var x in d) Assert.True(float.IsFinite(x));
                Assert.InRange(d.Max(x => Math.Abs(x)), NapSnore.Peak - 0.01f, NapSnore.Peak + 0.01f);
                // Nothing but the bubbles is in the clip: no noise band, no voiced hoo.
                var again = new float[d.Length];
                foreach (var b in bubbles) NapBubbles.Render(again, b, NapSnore.AttackSeconds);
                float scale = d.Max(x => Math.Abs(x)) / again.Max(x => Math.Abs(x));
                for (int k = 0; k < d.Length; k++) Assert.True(Math.Abs(d[k] - again[k] * scale) < 1e-4f);
            }
        }

        [Fact]
        public void RestIsAThirdAndLoopHasNoClick()
        {
            for (int v = 0; v < NapSnore.Variants; v++)
            {
                var d = NapSnore.Samples(v);
                Assert.Equal(0f, d[0]);
                Assert.Equal(0f, d[d.Length - 1]);
                Assert.True(LongestZeroRunWrapped(d) >= d.Length / 3);
            }
        }

        [Fact]
        public void SlimesDiffer()
        {
            var pitch = new HashSet<float>(); var start = new HashSet<float>(); var variants = new HashSet<int>();
            for (ulong id = 1; id < 100; id++) { pitch.Add(NapSnore.Pitch(id)); start.Add(NapSnore.StartFraction(id)); variants.Add(NapSnore.VariantFor(id)); }
            Assert.True(pitch.Count > 50);
            Assert.True(start.Count > 50);
            Assert.Equal(NapSnore.Variants, variants.Count);
            Assert.True(Enumerable.Range(0, NapSnore.Variants).Select(v => NapSnore.Bubbles(v).Length).Distinct().Count() >= 2);
            var clips = Enumerable.Range(0, NapSnore.Variants).Select(v => string.Join(",", NapSnore.Samples(v).Where((_, i) => i % 97 == 0))).Distinct();
            Assert.Equal(NapSnore.Variants, clips.Count());
        }

        [Fact]
        public void LoopIsNotTheSiren()
        {
            for (int seed = 0; seed < 4; seed++)
            {
                var siren = DistractCall.Bubbles(seed);
                Assert.True(NapSnore.HighHz <= DistractCall.LowHz);
                float sirenRate = siren.Length / DistractCall.Seconds;
                Assert.True(NapSnore.MaxBubbles / NapSnore.Seconds < sirenRate / 4f);
                Assert.True(Enumerable.Range(0, NapSnore.Variants).SelectMany(NapSnore.Bubbles).Min(b => b.Length) > siren.Max(b => b.Length));
            }
            Assert.True(NapSnore.Peak * NapVoices.VolumeDefault < DistractCall.Peak * DistractCall.VolumeDefault);
        }

        [Fact]
        public void CrowdOfThirtyFourStaysASoftBackground()
        {
            // Caps: mix peak <= 0.45, mix RMS <= 0.05, two or more voices at once in <= 15 % of samples.
            Assert.True(NapVoices.Max * NapSnore.Peak * NapVoices.VolumeDefault <= 0.70f);
            foreach (ulong first in new ulong[] { 100, 200, 300 })
            {
                var dist = new float[34];
                for (int i = 0; i < dist.Length; i++) dist[i] = 1f + 8f * i / 33f;
                var pick = NapVoices.Pick(dist, NapVoices.Max, NapVoices.Range, null);
                Assert.Equal(4, pick.Length);
                int rate = NapSnore.SampleRate, n = rate * 60;
                var mix = new double[n]; var active = new int[n];
                foreach (int i in pick)
                {
                    ulong id = first + (ulong)i;
                    var clip = NapSnore.Samples(NapSnore.VariantFor(id));
                    float pitch = NapSnore.Pitch(id), gain = NapVoices.Gain(dist[i]) * NapVoices.VolumeDefault;
                    double pos = NapSnore.StartFraction(id) * clip.Length;
                    for (int k = 0; k < n; k++)
                    {
                        int idx = (int)pos; float v = clip[idx] * gain;
                        mix[k] += v; if (Math.Abs(v) > 1e-4f) active[k]++;
                        pos += pitch; if (pos >= clip.Length) pos -= clip.Length;
                    }
                }
                double peak = mix.Max(Math.Abs), sq = mix.Sum(x => x * x);
                Assert.True(peak <= 0.45, "peak " + peak);
                Assert.True(Math.Sqrt(sq / n) <= 0.05, "rms " + Math.Sqrt(sq / n));
                Assert.True(active.Count(a => a >= 2) <= 0.15 * n, "overlap " + active.Count(a => a >= 2) / (double)n);
            }
        }

        [Theory]
        [InlineData(float.NaN, 0f)] [InlineData(-1f, 0f)] [InlineData(0f, 0f)] [InlineData(0.35f, 0.35f)] [InlineData(1f, 1f)] [InlineData(2f, 1f)]
        public void VolumeSetting(float setting, float expected) => Assert.Equal(expected, NapVoices.SourceVolume(setting));

        [Fact]
        public void VolumeIsPerPlayer() => Assert.Equal("[Each player] ", ConfigScope.Tag("Napping", "NapSoundVolume"));

        [Fact]
        public void YawnIsThreeClimbingBubblesAndNotTheLoopOrSiren()
        {
            for (int v = 0; v < NapYawn.Variants; v++)
            {
                var b = NapYawn.Bubbles(v);
                Assert.Equal(3, b.Length);
                for (int i = 0; i < 3; i++)
                {
                    Assert.True(b[i].ToHz > b[i].FromHz);
                    if (i > 0) Assert.True(b[i].FromHz > b[i - 1].FromHz);
                }
                Assert.True(b[2].Length < b[0].Length && b[2].Length < b[1].Length);
                var d = NapYawn.Samples(v);
                Assert.True(LongestZeroRunWrapped(d) < d.Length / 3);
                Assert.True(NapYawn.Seconds < DistractCall.Seconds);
                Assert.True(3 / NapYawn.Seconds < 5 / DistractCall.Seconds);
                Assert.True(NapYawn.Peak * NapVoices.VolumeDefault < DistractCall.Peak * DistractCall.VolumeDefault);
            }
        }

        [Fact]
        public void CostIsCountedWorkBuiltOnce()
        {
            Assert.Equal(132300, (int)(NapSnore.SampleRate * NapSnore.Seconds));
            Assert.Equal(6, NapSnore.Variants);
            Assert.Equal(793800, NapSnore.Variants * (int)(NapSnore.SampleRate * NapSnore.Seconds));
        }
    }
}
