using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DropshipLeapTests
    {
        private static readonly List<(float x, float z, float r)> None = new List<(float, float, float)>();
        private static float? Flat((float x, float z) p) => 0f;

        private static LeapPick Run(IReadOnlyCollection<(float x, float z, float r)> discs, System.Func<(float x, float z), float?> floor, float reach = 5.5f, (float x, float z, float r)? ship = null)
        {
            var c = DropshipLeap.Candidates((0f, 0f), (30f, 0f), reach, 1.5f);
            return DropshipLeap.Pick(c, (0f, 0f), ship ?? (0f, 0f, 2f), 1.5f, discs, floor);
        }

        [Fact]
        public void InReachBeforeOutOfReach()
        {
            var p = Run(None, Flat);
            Assert.True(p.Found);
            Assert.True(p.InReach);
            Assert.True(p.LeverMeters <= 5.5f);
        }

        [Fact]
        public void NearestToThePorterAmongInReach()
        {
            var p = Run(None, Flat);
            Assert.True(p.Point.x > 0f);
        }

        [Fact]
        public void SpotOnTheDropshipIsRefused()
        {
            var p = Run(None, Flat, 5.5f, (0f, 0f, 3.5f));
            Assert.True(System.Math.Sqrt(p.Point.x * p.Point.x + p.Point.z * p.Point.z) >= 3.5f + 1.5f - 0.001f);
        }

        [Fact]
        public void SpotOnAPlayerOrSlimeIsRefused()
        {
            var first = Run(None, Flat);
            var p = Run(new List<(float, float, float)> { (first.Point.x, first.Point.z, 0.6f) }, Flat);
            Assert.True(p.Found);
            Assert.NotEqual((first.Point.x, first.Point.z), (p.Point.x, p.Point.z));
        }

        [Fact]
        public void NoFloorIsRefused()
        {
            var p = Run(None, s => s.x > 0f ? (float?)null : 0f);
            Assert.True(p.Found);
            Assert.True(p.Point.x <= 0f);
            Assert.True(p.NoFloor > 0);
        }

        [Fact]
        public void NoneInReachGivesTheNearestOutside()
        {
            var p = Run(None, s => System.Math.Sqrt(s.x * s.x + s.z * s.z) > 8f ? 0f : (float?)null);
            Assert.True(p.Found);
            Assert.False(p.InReach);
            Assert.True(p.LeverMeters > 5.5f);
        }

        [Fact]
        public void NothingFound()
        {
            Assert.False(Run(None, s => null).Found);
        }

        [Fact]
        public void PeaksRiseAndStopAtTwenty()
        {
            var p = DropshipLeap.Peaks(80f);
            Assert.All(p, v => Assert.True(v <= 20f));
            var q = DropshipLeap.Peaks(5f);
            for (int i = 1; i < q.Length; i++) Assert.True(q[i] > q[i - 1]);
        }

        [Fact]
        public void SampleCountGrowsWithDistance()
        {
            Assert.Equal(12, DropshipLeap.ArcSampleCount(5f));
            Assert.True(DropshipLeap.ArcSampleCount(60f) > 12);
        }

        [Fact]
        public void LogLines()
        {
            Assert.Equal("leaps to the dropship, 30.0 m, flight 1.9 s", DropshipLeap.LeapLine(30f, 1.9f));
            Assert.Equal("lands at 3.5 m from the lever", DropshipLeap.LandLine(3.5f));
            Assert.Equal("cannot leap to the dropship: no clear arc, walks", DropshipLeap.NoLeapLine("no clear arc"));
        }
    }
}
