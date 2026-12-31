using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrownRetreatTests
    {
        private static GrownTrapGate G(float x, float z) => new GrownTrapGate(x, z, 1f);

        [Fact]
        public void HoldEndsWithThePorterInside_RetreatsWhateverItCarries()
        {
            var gates = new[] { G(0f, 0f) };
            Assert.True(GrownRetreat.InsideAny((3.7f, 0f), gates));
            Assert.True(GrownRetreat.Must(true, true));
            Assert.False(GrownRetreat.Must(true, false));
            Assert.False(GrownRetreat.Must(false, true));
        }

        [Fact]
        public void ExitPointIsOutsideEveryGate()
        {
            var gates = new[] { G(0f, 0f), G(20f, 0f) };
            var exit = GrownRetreat.ExitPoint((10f, 0f), gates);
            Assert.False(GrownRetreat.InsideAny(exit, gates));
        }

        [Fact]
        public void ExitPointWithASingleGateIsOnTheRing()
        {
            var g = G(0f, 0f);
            var exit = GrownRetreat.ExitPoint((3.7f, 0f), new[] { g });
            Assert.False(g.Inside(exit.x, exit.z));
        }
    }
}
