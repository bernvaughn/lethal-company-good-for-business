using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MadeItemPlaceTests
    {
        private const float Radius = 2f;

        [Fact]
        public void TooBigInRangeSpitsToTheShipFloor()
            => Assert.Equal(MadeItemPlaceKind.ShipFloor, MadeItemPlace.Choose(true, false, true, false, true, 5f, Radius, out _));

        [Fact]
        public void TheRangeEdgeFollowsCargoSpitRange()
        {
            float edge = CargoSpit.Range(Radius);
            Assert.Equal(MadeItemPlaceKind.ShipFloor, MadeItemPlace.Choose(true, false, true, false, true, edge, Radius, out _));
            Assert.Equal(MadeItemPlaceKind.Beside, MadeItemPlace.Choose(true, false, true, false, true, edge + 0.1f, Radius, out string why));
            Assert.StartsWith("out of spit range", why);
        }

        [Theory]
        [InlineData(false, false, true, false, true, "not too big")]
        [InlineData(true, true, true, false, true, "aboard")]
        [InlineData(true, false, false, false, true, "ship not landed")]
        [InlineData(true, false, true, true, true, "ship leaving")]
        [InlineData(true, false, true, false, false, "no doorway")]
        public void EachOtherCaseLandsBesideWithItsReason(bool tooBig, bool aboard, bool landed, bool leaving, bool door, string reason)
        {
            Assert.Equal(MadeItemPlaceKind.Beside, MadeItemPlace.Choose(tooBig, aboard, landed, leaving, door, 1f, Radius, out string why));
            Assert.Equal(reason, why);
        }
    }
}
