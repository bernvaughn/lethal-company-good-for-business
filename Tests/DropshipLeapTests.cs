using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DropshipLeapTests
    {
        private static readonly List<(float x, float z, float r)> None = new List<(float, float, float)>();
        private static (float? y, LeapReject why) Flat((float x, float z) p) => (0f, LeapReject.None);
        private static readonly (float minX, float maxX, float minZ, float maxZ) Hull = (-2f, 2f, -2f, 2f);

        private static LeapPick Run(IReadOnlyCollection<(float x, float z, float r)> discs, System.Func<(float x, float z), (float? y, LeapReject why)> floor, float reach = 5.5f, (float minX, float maxX, float minZ, float maxZ)? hull = null)
        {
            var h = hull ?? Hull;
            var c = DropshipLeap.Candidates((0f, 0f), (30f, 0f), h, reach, 1.5f);
            return DropshipLeap.Pick(c, (0f, 0f), h, 1.5f, discs, floor);
        }

        [Fact]
        public void InReachBeforeOutOfReach()
        {
            var p = Run(None, Flat);
            Assert.True(p.Found);
            Assert.True(p.InReach);
            Assert.True(DropshipOpen.FootprintMeters(p.Point.x, p.Point.z, -2f, 2f, -2f, 2f) <= 5.5f + 1.5f);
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
            var p = Run(None, Flat, 5.5f, (-3.5f, 3.5f, -3.5f, 3.5f));
            Assert.True(DropshipOpen.FootprintMeters(p.Point.x, p.Point.z, -3.5f, 3.5f, -3.5f, 3.5f) >= 1.5f - 0.001f);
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
            var p = Run(None, s => s.x > 0f ? ((float?)null, LeapReject.NoFloor) : (0f, LeapReject.None));
            Assert.True(p.Found);
            Assert.True(p.Point.x <= 0f);
            Assert.True(p.NoFloor > 0);
        }

        [Fact]
        public void NoneInReachGivesTheNearestOutside()
        {
            var p = Run(None, s => DropshipOpen.FootprintMeters(s.x, s.z, -2f, 2f, -2f, 2f) > 8f ? (0f, LeapReject.None) : ((float?)null, LeapReject.NoFloor));
            Assert.True(p.Found);
            Assert.False(p.InReach);
        }

        [Fact]
        public void NothingFound()
        {
            Assert.False(Run(None, s => (null, LeapReject.Water)).Found);
        }

        [Fact]
        public void PeaksRiseAndStopAtTheCap()
        {
            var p = DropshipLeap.Peaks(80f);
            Assert.All(p, v => Assert.True(v <= 24f));
            var q = DropshipLeap.Peaks(5f);
            for (int i = 1; i < q.Length; i++) Assert.True(q[i] > q[i - 1]);
        }

        [Fact]
        public void PicksSeveralSpotsAndCountsRejectsByCause()
        {
            var p = Run(None, s => s.z > 0f ? ((float?)null, LeapReject.Building) : (0f, LeapReject.None));
            Assert.Equal(DropshipLeap.MaxPicks, p.Spots.Count);
            Assert.True(p.Building > 0);
            Assert.Equal(0, p.NoFloor);
            Assert.Contains("building", p.Counts());
        }

        [Fact]
        public void SpotsLieBesideTheLongSides()
        {
            var p = Run(None, Flat, 5.5f, (-8f, 8f, -2f, 2f));
            Assert.True(p.Found);
            Assert.True(p.InReach);
            Assert.True(System.Math.Abs(p.Point.x) > 5f || System.Math.Abs(p.Point.z) > 0f);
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
            Assert.Equal("super jumps to the dropship, 30.0 m, flight 1.9 s", DropshipLeap.LeapLine(30f, 1.9f));
            Assert.Equal("lands at 3.5 m from the lever", DropshipLeap.LandLine(3.5f));
            Assert.Equal("cannot leap to the dropship: no clear arc, walks", DropshipLeap.NoLeapLine("no clear arc"));
        }
    }
}
