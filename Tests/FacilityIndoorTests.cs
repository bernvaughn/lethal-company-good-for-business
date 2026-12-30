using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HopPlaceTests
    {
        [Theory]
        [InlineData(true, true, false)]
        [InlineData(true, false, true)]
        [InlineData(true, false, false)]
        public void Inside_IsAlwaysFacility(bool aboard, bool onGround, bool _) =>
            Assert.Equal(HopPlace.Facility, HopLocation.Of(true, aboard, onGround));

        [Fact]
        public void OutdoorAndShip()
        {
            Assert.Equal(HopPlace.Ship, HopLocation.Of(false, true, false));
            Assert.Equal(HopPlace.Ground, HopLocation.Of(false, true, true));
            Assert.Equal(HopPlace.Ground, HopLocation.Of(false, false, false));
        }

        [Fact]
        public void Line_NamesInterior_NeverOutsideTrue()
        {
            var line = HopLocation.Line(HopPlace.Facility, "Aquatis");
            Assert.Contains("place Facility", line);
            Assert.Contains("Aquatis", line);
            Assert.DoesNotContain("outside True", line);
            Assert.DoesNotContain("interior", HopLocation.Line(HopPlace.Ground, "x"));
        }
    }

    public class FacilityFloorTests
    {
        [Fact]
        public void RayWithinTolerance_Wins()
        {
            var hits = new[] { (10.0f, false), (10.4f, false) };
            Assert.Equal(10.0f, FacilityFloor.Pick(hits, 10.1f, 0.5f, 10.2f));
        }

        [Fact]
        public void NavUsed_OnlyWhenRaysMiss()
        {
            Assert.Equal(5f, FacilityFloor.Pick(new (float, bool)[0], 5.2f, 0.5f, 5f));
            Assert.Null(FacilityFloor.Pick(new[] { (20f, false) }, 5.2f, 0.5f, null));
        }

        [Fact]
        public void NavFarAway_IsIgnored() =>
            Assert.Null(FacilityFloor.Pick(new (float, bool)[0], 5f, 0.5f, 5f, 2f));
    }

    public class FacilitySideTests
    {
        [Fact]
        public void CrossingIsRefused()
        {
            Assert.True(FacilitySide.Crosses(true, false));
            Assert.True(FacilitySide.Crosses(false, true));
            Assert.False(FacilitySide.Crosses(true, true));
            Assert.False(FacilitySide.Crosses(false, false));
        }
    }

    public class IndoorLastResortTests
    {
        [Fact]
        public void Timing()
        {
            Assert.False(IndoorLastResort.Due(1, 100f, float.NegativeInfinity));
            Assert.True(IndoorLastResort.Due(2, 100f, float.NegativeInfinity));
            Assert.False(IndoorLastResort.Due(2, 110f, 100f));
            Assert.True(IndoorLastResort.Due(2, 130f, 100f));
        }

        [Fact]
        public void CornerRange()
        {
            Assert.False(IndoorLastResort.CanUseCorner(2f, true));
            Assert.True(IndoorLastResort.CanUseCorner(8f, true));
            Assert.False(IndoorLastResort.CanUseCorner(20f, true));
            Assert.False(IndoorLastResort.CanUseCorner(8f, false));
        }

        [Fact]
        public void Line_HasKindAndTarget() =>
            Assert.Contains("Scout", IndoorLastResort.Line("Scout", "main entrance", "(1, 2, 3)", 2));
    }
}
