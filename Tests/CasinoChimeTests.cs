using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoChimeTests
    {
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void LengthMatchesAndNeverClips(int level)
        {
            var s = CasinoChime.Samples(level);
            Assert.Equal((int)(CasinoChime.SampleRate * CasinoChime.Seconds(level)), s.Length);
            float peak = 0f;
            foreach (var v in s) { Assert.False(float.IsNaN(v)); peak = System.Math.Max(peak, System.Math.Abs(v)); }
            Assert.InRange(peak, 0.05f, 0.95f);
            Assert.Equal(0f, s[s.Length - 1]);
        }

        [Fact]
        public void BiggerWinsSoundLonger()
        {
            Assert.True(CasinoChime.Samples(3).Length > CasinoChime.Samples(2).Length);
            Assert.True(CasinoChime.Samples(2).Length > CasinoChime.Samples(1).Length);
        }

        [Fact]
        public void LevelsOutOfRangeClamp()
        {
            Assert.Equal(CasinoChime.Samples(1).Length, CasinoChime.Samples(0).Length);
            Assert.Equal(CasinoChime.Samples(3).Length, CasinoChime.Samples(9).Length);
        }
    }
}
