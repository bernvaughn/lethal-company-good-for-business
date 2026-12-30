using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LandingFrontierTests
    {
        private static readonly (float x, float z) Min = (-12f, -11f), Max = (11f, 10.7f);

        [Theory]
        [InlineData(40, 50)]
        [InlineData(200, 210)]
        [InlineData(990, 1000)]
        public void RingCandidates_StayInTheBandAndAreFew(float lo, float hi)
        {
            var list = LandingRing.Candidates(Min, Max, lo, hi, 2f);
            Assert.NotEmpty(list);
            Assert.True(list.Count < 5000);
            foreach (var c in list)
            {
                float d = ShipHull.Distance(c, Min, Max);
                Assert.InRange(d, lo, hi);
            }
        }

        [Fact]
        public void RingCandidates_StepGrowsWithDistance()
        {
            Assert.Equal(2f, LandingRing.StepAt(2f, 10f));
            Assert.Equal(40f, LandingRing.StepAt(2f, 1000f), 3);
        }

        [Fact]
        public void Frontier_OnlyMovesOutAndStopsAtTheLimit()
        {
            var f = new LandingFrontier(100f);
            f.Advance(40f);
            f.Advance(20f);
            f.Advance(float.NaN);
            Assert.Equal(40f, f.Searched);
            Assert.False(f.AtLimit);
            Assert.Equal(RoofRetry.FirstSeconds, f.RetrySeconds);
            Assert.False(f.TakeLimitLog());
            f.Advance(500f);
            Assert.Equal(100f, f.Searched);
            Assert.True(f.TakeLimitLog());
            Assert.False(f.TakeLimitLog());
            Assert.Equal(RoofRetry.SlowSeconds, f.RetrySeconds);
        }

        [Fact]
        public void Limit_IsCutToTheJumpAndTheGround()
        {
            Assert.Equal(500f, LandingFrontier.LimitOf(2000f, true, 500f, 0f));
            Assert.Equal(2000f, LandingFrontier.LimitOf(2000f, false, 500f, 0f));
            Assert.Equal(175f, LandingFrontier.LimitOf(2000f, true, 500f, 175f));
        }

        [Fact]
        public void Plan_WithAStartBandSearchesEachBandOnceAndReportsHowFar()
        {
            var seen = new HashSet<(float, float)>();
            int dupes = 0;
            bool Valid((float x, float z) p, float r) { if (!seen.Add(p)) dupes++; return false; }
            var first = RingSpots.Plan(new[] { 1.5f }, Min, Max, (1f, 0f), new List<(float x, float z, float r)>(), Valid, 6f, 40f, 200f, 10f, 1f, 0.2f);
            Assert.Equal(200f, first.BandCompleted);
            Assert.Equal(0, dupes);
            int count = 0;
            var cut = RingSpots.Plan(new[] { 1.5f }, Min, Max, (1f, 0f), new List<(float x, float z, float r)>(), (p, r) => false, 6f, 40f, 200f, 10f, 1f, 0.2f,
                stop: () => ++count > 300);
            Assert.True(cut.BandCompleted < 200f);
            var probed = new List<(float x, float z)>();
            var next = RingSpots.Plan(new[] { 1.5f }, Min, Max, (1f, 0f), new List<(float x, float z, float r)>(), (p, r) => { probed.Add(p); return false; },
                6f, 40f, 200f, 10f, 1f, 0.2f, startBand: 120f);
            Assert.Equal(200f, next.BandCompleted);
            Assert.NotEmpty(probed);
            // Past the near band, nothing inside the start band is probed again.
            foreach (var p in probed)
            {
                float d = ShipHull.Distance(p, Min, Max);
                Assert.True(d <= 40f || d > 120f, "probed searched ground at " + d);
            }
        }
    }
}
