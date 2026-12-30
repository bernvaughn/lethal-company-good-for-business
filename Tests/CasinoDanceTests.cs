using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoDanceTests
    {
        [Theory]
        [InlineData(1, 4f)]
        [InlineData(2, 6f)]
        [InlineData(3, 8f)]
        public void CurvesAreZeroAtTheEnds(int level, float seconds)
        {
            Assert.Equal(0f, CasinoDance.HopLift(0f, seconds, level));
            Assert.Equal(0f, CasinoDance.HopLift(seconds, seconds, level));
            Assert.Equal(0f, CasinoDance.SpinDegrees(0f, seconds, level));
            Assert.Equal(0f, CasinoDance.SpinDegrees(seconds, seconds, level));
            Assert.Equal(0f, CasinoDance.Squash(seconds, seconds, level));
        }

        [Theory]
        [InlineData(1, 4f)]
        [InlineData(2, 6f)]
        [InlineData(3, 8f)]
        public void TheDanceLiftsInTheMiddle(int level, float seconds)
        {
            float max = 0f;
            for (float t = 0f; t < seconds; t += 0.02f) max = System.Math.Max(max, CasinoDance.HopLift(t, seconds, level));
            Assert.True(max > 0.2f);
        }

        [Fact]
        public void BiggerWinsHopHigher()
        {
            Assert.True(CasinoDance.HopHeight(3) > CasinoDance.HopHeight(2));
            Assert.True(CasinoDance.HopHeight(2) > CasinoDance.HopHeight(1));
        }

        [Fact]
        public void BigWinSpinsAFullTurnPerHop()
        {
            int hops = CasinoDance.Hops(6f, 2);
            float seconds = 6f, justBeforeEnd = seconds - 0.001f;
            Assert.True(CasinoDance.SpinDegrees(justBeforeEnd, seconds, 2) > 340f);
            Assert.True(hops >= 4);
        }
    }
}
