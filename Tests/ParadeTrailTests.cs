using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ParadeTrailTests
    {
        private static ParadeTrail Line()
        {
            var t = new ParadeTrail();
            t.Add(0, 0, 0); t.Add(4, 0, 0); t.Add(4, 0, 3);
            return t;
        }

        [Fact]
        public void PointBehindWalksBackAlongTheTrail()
        {
            var t = Line();
            Assert.True(t.PointBehind(0f, out var p));
            Assert.Equal((4f, 3f), (p.x, p.z));
            Assert.True(t.PointBehind(2f, out p));
            Assert.Equal((4f, 1f), (p.x, p.z));
            Assert.True(t.PointBehind(5f, out p)); // 3 along the last leg, 2 along the first
            Assert.Equal((2f, 0f), (p.x, p.z));
            Assert.Equal(7f, t.Length, 3);
        }

        [Fact]
        public void ATrailShorterThanTheDistanceGivesTheOldestPointAndFalse()
        {
            var t = Line();
            Assert.False(t.PointBehind(20f, out var p));
            Assert.Equal((0f, 0f), (p.x, p.z));
            Assert.False(new ParadeTrail().PointBehind(1f, out _));
        }

        [Fact]
        public void APointOnTopOfTheLastIsNotAdded()
        {
            var t = Line();
            t.Add(4, 0.5f, 3.01f);
            Assert.Equal(3, t.Count);
            Assert.Equal(0.5f, t.Head.y);
        }

        [Fact]
        public void TrimDropsOldPointsButKeepsTheNeededTail()
        {
            var t = Line();
            t.Add(4, 0, 9);
            t.Trim(8f);
            Assert.True(t.PointBehind(8f, out _));
            Assert.True(t.Count < 4);
            Assert.True(t.Length >= 8f);
        }

        [Fact]
        public void TheRingStaysSmallOverALongWalk()
        {
            var t = new ParadeTrail();
            for (int i = 0; i < 1000; i++) { t.Add(i * 0.5f, 0, 0); t.Trim(10f); }
            Assert.True(t.Count < 40);
            Assert.True(t.PointBehind(10f, out var p));
            Assert.Equal(999 * 0.5f - 10f, p.x, 2);
        }
    }
}
