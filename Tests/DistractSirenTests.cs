using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractSirenTests
    {
        [Fact]
        public void SirenDoesNotClipAndIsLouderThanTheChirp()
        {
            var s = DistractSiren.Samples();
            Assert.All(s, x => Assert.InRange(x, -1f, 1f));
            Assert.True(s.Max(Math.Abs) > ScoutChirp.Samples().Max(Math.Abs));
            Assert.True(DistractSiren.VolumeDefault > ScoutChirp.Volume);
            Assert.Equal(0f, s[0]);
            Assert.Equal(0f, s[s.Length - 1]);
        }

        [Fact]
        public void LengthIsTwoOrMoreCycles()
        {
            Assert.Equal((int)(DistractSiren.SampleRate * DistractSiren.Seconds), DistractSiren.Samples().Length);
            Assert.True(DistractSiren.Seconds >= 1.2f);
            Assert.True(DistractSiren.Cycles >= 2);
        }

        [Fact]
        public void CyclesGoHighLowHighLow()
        {
            var s = DistractSiren.Samples();
            int quarter = (int)(DistractSiren.SampleRate * DistractSiren.CycleSeconds / 4);
            // a window in the middle of each half-cycle, away from the glide and the fades
            double[] rates = new double[DistractSiren.Cycles * 2];
            for (int h = 0; h < rates.Length; h++)
            {
                int start = (int)(DistractSiren.SampleRate * DistractSiren.CycleSeconds / 2 * h) + quarter / 2;
                int crossings = 0;
                for (int i = start + 1; i < start + quarter; i++)
                    if ((s[i - 1] < 0) != (s[i] < 0)) crossings++;
                rates[h] = crossings;
            }
            for (int h = 0; h < rates.Length; h++)
            {
                if (h % 2 == 0) Assert.True(rates[h] > rates[(h + 1) % rates.Length]);
                else Assert.True(rates[h] < rates[h - 1]);
            }
        }

        [Theory]
        [InlineData(-1f, 0f)]
        [InlineData(0f, 0f)]
        [InlineData(0.5f, 0.5f)]
        [InlineData(2f, 1f)]
        [InlineData(float.NaN, 0f)]
        public void SourceVolumeClamps(float setting, float expected)
            => Assert.Equal(expected, DistractSiren.SourceVolume(setting));

        [Fact]
        public void TooBigIsLowerAndCarriesFarther()
        {
            Assert.True(DistractSiren.PitchFor(true) < DistractSiren.PitchFor(false));
            Assert.True(DistractSiren.MaxDistanceFor(true) > DistractSiren.MaxDistanceFor(false));
            Assert.True(DistractSiren.HeardGain(70f, true) > DistractSiren.HeardGain(70f, false));
        }

        [Fact]
        public void ClearlyAudibleAtThirtyMeters()
        {
            Assert.True(DistractSiren.HeardGain(30f, false) >= 0.5f);
            Assert.Equal(1f, DistractSiren.HeardGain(3f, false));
            Assert.Equal(0f, DistractSiren.HeardGain(61f, false));
        }

        [Fact]
        public void ClipEndsBeforeTheNextSirenEvenAtLowPitch()
            => Assert.True(DistractSiren.RepeatSeconds > DistractSiren.Seconds / DistractSiren.PitchTooBig);
    }
}
