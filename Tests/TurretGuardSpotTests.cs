using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretGuardSpotTests
    {
        [Theory]
        [InlineData(20f)]
        [InlineData(8f)]
        public void GuardsAtHalfRangeEvenWhenStartingAtTheEdge(float range)
        {
            var facing = (0f, 1f);
            Assert.True(TurretGuardSpot.Pick((0f, 0f), facing, facing, 45f, TurretState.Firing, (0f, -range), range, 1f, out var spot, out _));
            Assert.Equal(range / 2f, System.MathF.Sqrt(spot.x * spot.x + spot.z * spot.z), 2);
            Assert.False(TurretCone.Targeted((0f, 0f), facing, facing, 45f, spot, 1f, false));
        }

        [Fact]
        public void SpotIsInsideRangeAndOutsideFire()
        {
            var turret = (0f, 0f);
            var facing = (0f, 1f);
            Assert.True(TurretGuardSpot.Pick(turret, facing, facing, 45f, TurretState.Firing, (0f, 15f), 20f, 1f, out var spot, out _));
            Assert.True(System.Math.Sqrt(spot.x * spot.x + spot.z * spot.z) <= 20f - 1f);
            Assert.False(TurretCone.Targeted(turret, facing, facing, 45f, spot, 1f, false));
        }

        [Fact]
        public void PrefersBehindTheTurret()
        {
            Assert.True(TurretGuardSpot.Pick((0f, 0f), (0f, 1f), (0f, 1f), 45f, TurretState.Detection, (0f, 15f), 20f, 1f, out var spot, out _));
            Assert.True(spot.z < 0f);
        }

        [Fact]
        public void BerserkCoversAllAround_NoSpot()
        {
            Assert.False(TurretGuardSpot.Pick((0f, 0f), (0f, 1f), (0f, 1f), 45f, TurretState.Berserk, (0f, 5f), 8f, 1f, out _, out var why));
            Assert.Contains("no spot outside its fire", why);
        }

        [Fact]
        public void TinyRange_NoSpot() => Assert.False(TurretGuardSpot.Pick((0f, 0f), (0f, 1f), (0f, 1f), 45f, TurretState.Detection, (0f, 5f), 2f, 1f, out _, out _));

        [Fact]
        public void NearestToSlimeAmongBehindSpots()
        {
            Assert.True(TurretGuardSpot.Pick((0f, 0f), (0f, 1f), (0f, 1f), 10f, TurretState.Detection, (-30f, -10f), 20f, 1f, out var spot, out _));
            Assert.True(spot.x < 0f && spot.z < 0f);
        }
    
        [Fact]
        public void KeepMeters_AloneAndGroup()
        {
            Assert.Equal(15f, TurretGuardSpot.KeepMeters(20f, false, 1f), 3);
            Assert.Equal(19f, TurretGuardSpot.KeepMeters(20f, true, 1f), 3);
        }

        [Fact]
        public void MustReturn_WhenPastKeepOrOffSpot()
        {
            float keep = TurretGuardSpot.KeepMeters(20f, true, 1f);
            Assert.True(TurretGuardSpot.MustReturn(new[] { 19.5f, 3.9f }, keep, 0f, 1.5f));
            Assert.False(TurretGuardSpot.MustReturn(new[] { 3.4f, 3.9f }, keep, 0.5f, 1.5f));
            Assert.True(TurretGuardSpot.MustReturn(new[] { 3.4f }, keep, 4f, 1.5f));
        }
    }
}
