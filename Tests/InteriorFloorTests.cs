using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class InteriorFloorTests
    {
        [Fact]
        public void RoofTableAndFloorGiveTheFloor()
        {
            Assert.True(InteriorFloor.Pick(new[] { 5.5f, 0.9f, -1.6f }, -2.8f, 6f, out float y));
            Assert.Equal(-1.6f, y);
        }

        [Fact]
        public void OnlyARoofGivesTheRoofBandCheck()
        {
            Assert.False(InteriorFloor.Pick(new[] { 12f }, -2.8f, 6f, out _));
        }

        [Fact]
        public void AHitJustBelowTheBandStillCounts()
        {
            Assert.True(InteriorFloor.Pick(new[] { -2.95f, 5f }, -2.8f, 6f, out float y));
            Assert.Equal(-2.95f, y);
        }

        [Fact]
        public void NoHitsGiveNothing()
        {
            Assert.False(InteriorFloor.Pick(new float[0], 0f, 1f, out _));
        }
    }
}
