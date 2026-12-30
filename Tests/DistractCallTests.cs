using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractCallTests
    {
        [Fact]
        public void EachClipIsDistinctRepeatableAndHasSilentEnds()
        {
            Assert.Equal(4, DistractCall.Variants);
            Assert.Equal(1.2f, DistractCall.Seconds);
            for (int seed = 0; seed < DistractCall.Variants; seed++)
            {
                var samples = DistractCall.Samples(seed);
                Assert.Equal((int)(DistractCall.Seconds * DistractCall.SampleRate), samples.Length);
                Assert.Equal(0f, samples[0]);
                Assert.Equal(0f, samples[^1]);
                Assert.All(samples, x => Assert.InRange(x, -1f, 1f));
                Assert.Equal(0.6f, samples.Max(Math.Abs), 4);
                Assert.Equal(samples, DistractCall.Samples(seed));
                for (int other = 0; other < seed; other++)
                {
                    Assert.NotEqual(samples, DistractCall.Samples(other));
                    Assert.NotEqual(DistractCall.Bubbles(seed).Select(b => b.Start),
                        DistractCall.Bubbles(other).Select(b => b.Start));
                }
            }
        }

        [Fact]
        public void BubblesRiseWithinThePitchAndTimeLimits()
        {
            for (int seed = 0; seed <= 50; seed++)
            {
                var bubbles = DistractCall.Bubbles(seed);
                Assert.InRange(bubbles.Length, 5, 8);
                float end = 0f;
                foreach (var b in bubbles)
                {
                    Assert.InRange(b.Start, end, DistractCall.Seconds - b.Length);
                    Assert.InRange(b.Length, 0.05f, 0.12f);
                    Assert.InRange(b.FromHz, 300f, 750f);
                    Assert.InRange(b.ToHz, b.FromHz + 150f, Math.Min(900f, b.FromHz + 400f));
                    end = b.Start + b.Length;
                }
            }
        }

        [Fact]
        public void RenderedBubbleHasMoreZeroCrossingsInItsSecondHalf()
        {
            var samples = DistractCall.Samples(0);
            var bubble = DistractCall.Bubbles(0)[0];
            int start = (int)(bubble.Start * DistractCall.SampleRate);
            int half = (int)(bubble.Length * DistractCall.SampleRate) / 2;
            int Crossings(int offset)
            {
                int count = 0;
                for (int i = offset + 1; i < offset + half; i++)
                    if ((samples[i - 1] < 0) != (samples[i] < 0)) count++;
                return count;
            }
            Assert.True(Crossings(start + half) > Crossings(start));
        }

        [Fact]
        public void EveryOtherClipCanFollowTheLastOne()
        {
            for (int last = -1; last < DistractCall.Variants; last++)
            {
                var choices = Enumerable.Range(0, DistractCall.Variants).Where(i => i != last).ToArray();
                for (int roll = 0; roll < choices.Length; roll++)
                    Assert.Equal(choices[roll], DistractCall.NextVariant(last, roll));
            }
        }

        [Fact]
        public void TurretAndLureShareOneCallWhenTheyOverlap()
        {
            Assert.False(DistractCall.ShouldPlay(false, false, 5f));
            Assert.True(DistractCall.ShouldPlay(true, false, 0f));
            Assert.True(DistractCall.ShouldPlay(false, true, 5f));
            Assert.False(DistractCall.ShouldPlay(true, true, 0f));
            Assert.False(DistractCall.ShouldPlay(false, true, 4.99f));
            Assert.True(DistractCall.ShouldPlay(true, true, 5f));
        }

        [Theory]
        [InlineData(-1f, 0f)]
        [InlineData(0f, 0f)]
        [InlineData(0.5f, 0.5f)]
        [InlineData(2f, 1f)]
        [InlineData(float.NaN, 0f)]
        public void SourceVolumeClamps(float setting, float expected)
            => Assert.Equal(expected, DistractCall.SourceVolume(setting));

        [Fact]
        public void DefaultIsClearAtFifteenMetersAndFaintAtThirty()
        {
            Assert.Equal(0.5f, DistractCall.VolumeDefault);
            Assert.Equal(1f, DistractCall.HeardGain(6f, false));
            Assert.True(DistractCall.HeardGain(15f, false) * DistractCall.VolumeDefault >= 0.3f);
            Assert.InRange(DistractCall.HeardGain(30f, false) * DistractCall.VolumeDefault, 0.01f, 0.15f);
            Assert.Equal(0f, DistractCall.HeardGain(35f, false));
            Assert.Equal(0f, DistractCall.HeardGain(36f, false));
            Assert.True(DistractCall.HeardGain(49f, true) > 0f);
            Assert.Equal(0f, DistractCall.HeardGain(50f, true));
            Assert.True(DistractCall.PitchFor(true) < DistractCall.PitchFor(false));
        }

        [Fact]
        public void ClipEndsBeforeTheNextCallEvenAtLowPitch()
        {
            Assert.Equal(5f, DistractCall.RepeatSeconds);
            Assert.True(DistractCall.RepeatSeconds > DistractCall.Seconds / DistractCall.PitchTooBig);
        }
    }
}
