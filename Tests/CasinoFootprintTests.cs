using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoFootprintTests
    {
        [Fact]
        public void Strip_BetweenTriggerBoxAndFrontWall_IsInTheFootprint()
        {
            // The trigger box starts at z 4.97; the front wall is at z 4.18.
            var fp = new CasinoFootprint(-30.8f, -3.9f, -3f, 6f, 4.1f, 19.6f);
            Assert.True(fp.Holds(-20f, -2f, 4.5f, 0f));
            Assert.False(fp.Holds(-20f, -2f, 3.0f, 0f));
        }

        // The Casino Plus box from the owner's log: x -30.8..28.2, z 5.0..29.4.
        private static readonly CasinoFootprint Plus = new CasinoFootprint(-30.8f, 28.2f, -6f, 8f, 5.0f, 29.4f);

        [Fact]
        public void HoldsTheLoggedMugPoint() => Assert.True(Plus.Holds(-4.2f, -2.7f, 23.2f, 0f));

        [Fact]
        public void DoesNotHoldTheSlimesStartPoint() => Assert.False(Plus.Holds(-3.9f, 0.2f, -14.3f, 0f));

        [Fact]
        public void MarginGrowsTheBox()
        {
            Assert.False(Plus.Holds(-32f, 0f, 10f, 0f));
            Assert.True(Plus.Holds(-32f, 0f, 10f, 2f));
        }
    }
}
