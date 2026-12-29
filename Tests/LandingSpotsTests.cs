using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LandingSpotsTests
    {
        private static readonly (float x, float z) Min = (-12f, -11f), Max = (11f, 10.7f);

        [Fact]
        public void CandidatesKeepTheGapFromTheHull()
        {
            var list = LandingSpots.Candidates(Min, Max, 6f, 40f, 2f);
            Assert.NotEmpty(list);
            foreach (var c in list) Assert.InRange(ShipHull.Distance(c, Min, Max), 6f, 40f);
        }
    }

    public class FallbackSpreadTests
    {
        private static readonly (float x, float z) Min = (-12f, -11f), Max = (11f, 10.7f);

        [Fact]
        public void EverySlimeGetsItsOwnPoint()
        {
            var rng = new Random(3);
            var radii = Enumerable.Range(0, 34).Select(_ => 1.43f + (float)rng.NextDouble() * 0.69f).ToArray();
            var pts = FallbackSpread.Points(Min, Max, (1f, 0f), radii, 6f, 1f);
            Assert.Equal(34, pts.Length);
            for (int i = 0; i < pts.Length; i++)
                for (int j = i + 1; j < pts.Length; j++)
                {
                    float d = (float)Math.Sqrt((pts[i].x - pts[j].x) * (pts[i].x - pts[j].x) + (pts[i].z - pts[j].z) * (pts[i].z - pts[j].z));
                    Assert.True(d >= radii[i] + radii[j] - 1e-3f, $"{i} and {j} are {d} apart");
                }
        }

        [Fact]
        public void TheRingGrowsWhenFull()
        {
            var radii = Enumerable.Repeat(2f, 40).ToArray();
            var pts = FallbackSpread.Points(Min, Max, (1f, 0f), radii, 6f, 1f);
            float far = pts.Max(p => ShipHull.Distance(p, Min, Max));
            float near = pts.Min(p => ShipHull.Distance(p, Min, Max));
            Assert.True(far > near + 4f);
        }

        [Fact]
        public void BlockedPointsAreSkipped()
        {
            var pts = FallbackSpread.Points(Min, Max, (1f, 0f), new[] { 1.5f, 1.5f }, 6f, 1f, (p, r) => p.x > Max.x);
            Assert.All(pts, p => Assert.True(p.x <= Max.x));
        }
    }

    public class DescentLaunchTests
    {
        [Fact]
        public void ThirtyFourSlimesFitInAnEighteenSecondDescent()
        {
            var flights = Enumerable.Repeat(3f, 34).ToArray();
            float budget = DescentLaunch.Budget(18f, 0f);
            var delays = DescentLaunch.Schedule(flights, 1f, budget, out float gap);
            Assert.All(delays, d => Assert.True(d + 3f <= 13f + 1e-3f));
            Assert.True(gap < 1f); // shrunk to fit
            Assert.Equal(0f, delays[0]);
            for (int i = 1; i < delays.Length; i++) Assert.True(delays[i] > delays[i - 1]);
        }

        [Fact]
        public void SmallGapSettingIsKept()
        {
            var delays = DescentLaunch.Schedule(new[] { 2f, 2f, 2f }, 0.3f, 15f, out float gap);
            Assert.Equal(0.3f, gap, 3);
            Assert.Equal(0.6f, delays[2], 3);
        }

        [Fact]
        public void TightBudgetKeepsDistinctDepartures()
        {
            var delays = DescentLaunch.Schedule(new[] { 3f, 3f, 3f }, 0.3f, 2f, out float gap);
            Assert.Equal(DescentLaunch.MinGap, gap);
            Assert.Equal(new[] { 0f, gap, 2f * gap }, delays);
        }

        [Fact]
        public void BudgetShrinksAsTheDescentRuns() =>
            Assert.Equal(8f, DescentLaunch.Budget(18f, 5f), 3);
    }

    public class UnderMapTests
    {
        [Fact]
        public void BelowKillHeightIsUnderTheMap() => Assert.True(UnderMap.Is(-102f, -40f, true, false));

        [Fact]
        public void NoGroundBelowButTerrainAboveIsUnderTheMap() => Assert.True(UnderMap.Is(5f, -40f, false, true));

        [Fact]
        public void OnTheGroundIsFine() => Assert.False(UnderMap.Is(0.1f, -40f, true, false));

        [Fact]
        public void OverAnEmptyDropWithNothingAboveIsFine() => Assert.False(UnderMap.Is(5f, -40f, false, false));
    }
}
