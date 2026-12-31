using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoEntryLandingTests
    {
        [Theory]
        [InlineData(true, 2.5f)]
        [InlineData(false, -2.5f)]
        public void DoorNormalGivesOppositeSides(bool exiting, float first)
        {
            var points = CasinoEntryLanding.Candidates((0f, 0f), (0f, 1f), 2f, exiting).ToList();
            Assert.Equal((0f, first), points[0]);
            Assert.All(points, p => Assert.InRange(p.z * Math.Sign(first), 2f, 3f));
            Assert.Equal(points.Count, points.Distinct().Count());
        }

        [Fact]
        public void SkipsBagBodyClaimMissingFloorOtherLevelAndFurniture()
        {
            var points = Enumerable.Range(0, 7).Select(i => (i * 5f, 0f));
            var bodies = new[] { (5f, 0f, 1.1f), (10f, 0f, 1.4f) };
            Assert.True(CasinoEntryLanding.Choose(points, -1.6f, 1.1f, (0f, 0f), bodies,
                (x, z) => x == 15f ? null : x == 20f ? -2.5f : -1.6f,
                (x, y, z) => x != 25f, out var pick, out string line));
            Assert.Equal((30f, -1.6f, 0f), pick);
            Assert.Contains("2 no floor", line);
            Assert.Contains("1 near bag", line);
            Assert.Contains("2 slime or claim", line);
            Assert.Contains("1 no room", line);
        }

        [Fact]
        public void ExitUsesOutsideGroundAndRejectsAnOccupiedCenter()
        {
            var points = CasinoEntryLanding.Candidates((10f, 3f), (1f, 0f), 3f, true);
            var others = new[] { (12.5f, 3f, 0.5f) };
            Assert.True(CasinoEntryLanding.Choose(points, null, 0.5f, null, others,
                (x, z) => -3f, (x, y, z) => true, out var spot, out _));
            Assert.Equal((12.5f, -3f, 1f), spot);
        }

        [Fact]
        public void AReservedLandingCannotBePickedAgain()
        {
            var claims = new DoorLanding.Claims();
            claims.Claim("casino-in", 1, 0f, 2.5f, 1.1f, 0f);
            var points = CasinoEntryLanding.Candidates((0f, 0f), (0f, -1f), 2f, false);
            Assert.False(CasinoEntryLanding.Choose(points, 0f, 1.1f, (0f, -5f), claims.Discs("casino-in", 2, 2f),
                (x, z) => 0f, (x, y, z) => true, out _, out _));
        }
    }
}
