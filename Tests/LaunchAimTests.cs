using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LaunchAimTests
    {
        private static readonly (float x, float z)[] Ring = { (-20f, 0f), (0f, 20f), (20f, 0f), (0f, -20f), (-18f, 8f) };

        [Fact]
        public void AimPicksTheFreeSpotNearestTheCasinoEntrance()
        {
            Assert.True(LaunchSpots.Pick(p => 15f, 0f, 30f, Ring, new (float, float, float)[0], 2f, new System.Random(1), out var spot, (-30f, 12f)));
            Assert.Equal((-18f, 8f), spot);
        }

        [Fact]
        public void AimSkipsASpotAnotherSlimeHolds()
        {
            var others = new[] { (-18f, 8f, 2f) };
            Assert.True(LaunchSpots.Pick(p => 15f, 0f, 30f, Ring, others, 2f, new System.Random(1), out var spot, (-30f, 12f)));
            Assert.Equal((-20f, 0f), spot);
        }

        [Fact]
        public void NoAimStaysRandomButFree()
        {
            Assert.True(LaunchSpots.Pick(p => 15f, 0f, 30f, Ring, new (float, float, float)[0], 2f, new System.Random(3), out var spot));
            Assert.Contains(spot, Ring);
        }
    }
}
