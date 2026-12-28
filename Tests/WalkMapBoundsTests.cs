using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class WalkMapBoundsTests
    {
        [Fact]
        public void AGiant200mBox_IsCutToTheHullPlusMaxMeters()
        {
            var (lo, hi) = WalkMapBounds.Clamp((-100f, -100f), (100f, 100f), (-8f, -3f), (8f, 3f), 12f, out bool capped);
            Assert.True(capped);
            Assert.Equal((-20f, -15f), lo);
            Assert.Equal((20f, 15f), hi);
        }

        [Fact]
        public void ANormalShipBox_IsLeftAlone()
        {
            var (lo, hi) = WalkMapBounds.Clamp((-8f, -3f), (8f, 3f), (-8f, -3f), (8f, 3f), 12f, out bool capped);
            Assert.False(capped);
            Assert.Equal((-8f, -3f), lo);
            Assert.Equal((8f, 3f), hi);
        }

        [Fact]
        public void NoHull_LeavesTheBoxAlone()
        {
            var (lo, hi) = WalkMapBounds.Clamp((-100f, -100f), (100f, 100f), null, null, 12f, out bool capped);
            Assert.False(capped);
            Assert.Equal((100f, 100f), hi);
            Assert.Equal((-100f, -100f), lo);
        }

        [Fact]
        public void RingOrder_StartsAtTheCentre_AndCoversEveryCellOnce()
        {
            var cells = WalkMapBounds.RingOrder(-5, 5, -3, 3);
            Assert.Equal(11 * 7, cells.Count);
            Assert.Equal((0, 0), cells[0]);
            Assert.Equal(cells.Count, new System.Collections.Generic.HashSet<(int, int)>(cells).Count);
            int prev = 0;
            foreach (var c in cells)
            {
                int ring = System.Math.Max(System.Math.Abs(c.ix), System.Math.Abs(c.iz));
                Assert.True(ring >= prev);
                prev = ring;
            }
        }
    }

    public class WalkMapLimitsTests
    {
        [Fact]
        public void ShipNodes_PassTheCap()
        {
            var l = new WalkMapLimits(100);
            Assert.True(l.Accept(5000, FloorKind.Ship));
            Assert.False(l.Hit);
        }

        [Fact]
        public void Ground_StopsAtTheCap_AndLinkToo()
        {
            var l = new WalkMapLimits(100);
            Assert.True(l.Accept(99, FloorKind.Ground));
            Assert.False(l.Hit);
            Assert.False(l.Accept(100, FloorKind.Ground));
            Assert.False(l.Accept(100, FloorKind.Link));
            Assert.True(l.Hit);
        }
    }
}
