using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoInteriorTests
    {
        // The real casino room: x -30.8..-3.9, z 5.0..19.6, y -2.8..6.0 (yaw 180 does not change a centred box).
        private static CasinoInterior Room() => new CasinoInterior(-17.35f, 12.3f, 13.45f, 7.3f, 180f, -2.8f, 6f);

        [Fact]
        public void InsideTheRoom() => Assert.True(Room().Contains(-17f, 0f, 12f));

        [Fact]
        public void TheOutsideNearTheShipIsNotInside() => Assert.False(Room().Contains(1.27f, 0.14f, -2.61f));

        [Fact]
        public void JustPastTheSouthWallIsOutside() => Assert.False(Room().Contains(-12f, 0f, 4f));

        [Fact]
        public void TheEdgeCountsAndTheMarginGrowsIt()
        {
            var r = Room();
            Assert.True(r.Contains(-3.95f, 0f, 12f));
            Assert.False(r.Contains(-3.5f, 0f, 12f));
            Assert.True(r.Contains(-3.5f, 0f, 12f, 0.5f));
        }

        [Fact]
        public void TheHeightBandIsChecked()
        {
            var r = Room();
            Assert.False(r.Contains(-17f, 20f, 12f));
            Assert.False(r.Contains(-17f, -9f, 12f));
        }

        [Fact]
        public void ATurnedBoxFollowsItsYaw()
        {
            // 10 m long along local x, 2 m across; turned 90 degrees it is long along world z.
            var b = new CasinoInterior(0f, 0f, 5f, 1f, 90f, 0f, 3f);
            Assert.True(b.Contains(0f, 1f, 4f));
            Assert.False(b.Contains(4f, 1f, 0f));
            var a = b.Aabb();
            Assert.Equal(-1f, a.minX, 3);
            Assert.Equal(5f, a.maxZ, 3);
        }
    }
}
