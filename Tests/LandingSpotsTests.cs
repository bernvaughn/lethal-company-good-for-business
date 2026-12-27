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
        private static readonly (float x, float z) Lane = (1f, 0f); // the door side is +x

        private static List<(float x, float z)> Ranked(float minGap = 6f, float maxGap = 40f, float near = 20f) =>
            LandingSpots.Rank(LandingSpots.Candidates(Min, Max, minGap, maxGap, 2f), Min, Max, Lane, near);

        private static float D((float x, float z) a, (float x, float z) b) => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        [Fact]
        public void CandidatesKeepTheGapFromTheHull()
        {
            foreach (var c in LandingSpots.Candidates(Min, Max, 6f, 40f, 2f))
            {
                float d = ShipHull.Distance(c, Min, Max);
                Assert.InRange(d, 6f, 40f);
            }
        }

        [Fact]
        public void FrontComesFirst()
        {
            var r = Ranked();
            Assert.True(r[0].x > 0f); // the door side
            Assert.True(Math.Abs(r[0].z) < 25f);
        }

        [Fact]
        public void WaterAndInvalidPointsAreSkipped()
        {
            var ranked = Ranked();
            Func<(float x, float z), float, bool> noFront = (p, r) => p.x <= Max.x; // the front is water
            var plan = LandingSpots.Plan(new[] { 1.5f }, ranked, new List<(float, float, float)>(), noFront, 1f);
            Assert.NotNull(plan[0]);
            Assert.True(plan[0]!.Value.x <= Max.x);
        }

        [Fact]
        public void SlimesKeepBothRadiiAndMarginApart()
        {
            var radii = new[] { 2.1f, 1.4f, 1.8f, 2.0f, 1.5f };
            var plan = LandingSpots.Plan(radii, Ranked(), new List<(float, float, float)>(), (p, r) => true, 1f);
            for (int i = 0; i < radii.Length; i++)
            {
                Assert.NotNull(plan[i]);
                for (int j = i + 1; j < radii.Length; j++)
                    Assert.True(D(plan[i]!.Value, plan[j]!.Value) >= radii[i] + radii[j] + 1f - 1e-3f);
            }
        }

        [Fact]
        public void ClaimedDiscsAreRespected()
        {
            var ranked = Ranked();
            var first = ranked[0];
            var plan = LandingSpots.Plan(new[] { 1.5f }, ranked, new List<(float x, float z, float r)> { (first.x, first.z, 1f) }, (p, r) => true, 1f);
            Assert.True(D(plan[0]!.Value, first) >= 3.5f - 1e-3f);
        }

        [Fact]
        public void FullFrontMovesToTheSidesThenFurtherOut()
        {
            var ranked = Ranked();
            // Everything in front (x beyond the hull, within the near band) is blocked.
            Func<(float x, float z), float, bool> noFrontNear = (p, r) => !(p.x > Max.x && ShipHull.Distance(p, Min, Max) <= 20f);
            var plan = LandingSpots.Plan(new[] { 1.5f, 1.5f }, ranked, new List<(float, float, float)>(), noFrontNear, 1f);
            Assert.All(plan, p => Assert.True(noFrontNear(p!.Value, 1.5f)));
            // With the near band also blocked, the slime goes beyond it.
            Func<(float x, float z), float, bool> farOnly = (p, r) => ShipHull.Distance(p, Min, Max) > 20f;
            var far = LandingSpots.Plan(new[] { 1.5f }, ranked, new List<(float, float, float)>(), farOnly, 1f);
            Assert.True(ShipHull.Distance(far[0]!.Value, Min, Max) > 20f);
        }

        [Fact]
        public void ThirtyFourSlimesAllGetDistinctSpots()
        {
            var rng = new Random(7);
            var radii = Enumerable.Range(0, 34).Select(_ => 1.43f + (float)rng.NextDouble() * 0.69f).ToArray();
            var plan = LandingSpots.Plan(radii, Ranked(6f, 60f, 25f), new List<(float, float, float)>(), (p, r) => true, 1f);
            Assert.All(plan, p => Assert.NotNull(p));
            for (int i = 0; i < radii.Length; i++)
                for (int j = i + 1; j < radii.Length; j++)
                    Assert.True(D(plan[i]!.Value, plan[j]!.Value) >= radii[i] + radii[j] + 1f - 1e-3f);
        }

        [Fact]
        public void ExpensiveCheckSkipsPointsAlreadyFailedForSmallerOrEqualRadius()
        {
            int calls = 0;
            var ranked = Ranked();
            LandingSpots.Plan(new[] { 2f, 2f }, ranked, new List<(float, float, float)>(), (p, r) => { calls++; return p.x > Max.x + 20f; }, 1f);
            Assert.True(calls < ranked.Count * 2);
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
            Assert.All(delays, d => Assert.True(d + 3f <= 15f + 1e-3f));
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
        public void ZeroGapIsAllowedWhenTheBudgetIsTight()
        {
            var delays = DescentLaunch.Schedule(new[] { 3f, 3f, 3f }, 0.3f, 2f, out float gap);
            Assert.Equal(0f, gap);
            Assert.All(delays, d => Assert.Equal(0f, d));
        }

        [Fact]
        public void BudgetShrinksAsTheDescentRuns() =>
            Assert.Equal(10f, DescentLaunch.Budget(18f, 5f), 3);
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
