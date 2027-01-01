using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class RingSpotsTests
    {
        private static readonly (float x, float z) Min = (-12f, -11f), Max = (11f, 10.7f);
        private static readonly (float x, float z) Lane = (1f, 0f);
        private static readonly (float x, float z) Centre = ((Min.x + Max.x) / 2f, (Min.z + Max.z) / 2f);
        private static readonly List<(float x, float z, float r)> None = new List<(float x, float z, float r)>();

        private static RingSpots.Result Run(IReadOnlyList<float> radii, Func<(float x, float z), float, bool> valid, float first = 20f, float max = 80f,
            float margin = 1f, float cram = 0.2f, float step = 2f) =>
            RingSpots.Plan(radii, Min, Max, Lane, None, valid, 6f, first, max, 10f, margin, cram, step);

        private static float D((float x, float z) a, (float x, float z) b) => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        private static int SectorOf((float x, float z) p) => RingSpots.SectorOf(p, Centre, 0f, RingSpots.DefaultSectors);

        [Fact]
        public void SectorsAreAllUsedBeforeAnyRepeats()
        {
            var res = Run(Enumerable.Repeat(1.5f, 12).ToArray(), (p, r) => true);
            Assert.All(res.Spots, s => Assert.NotNull(s));
            Assert.Equal(12, res.Spots.Select(s => SectorOf(s!.Value)).Distinct().Count());
            Assert.Equal(12, res.SectorsUsed);
        }

        [Fact]
        public void FourSlimesUseFourSectors()
        {
            var res = Run(new[] { 1.5f, 1.5f, 1.5f, 1.5f }, (p, r) => true);
            Assert.Equal(4, res.Spots.Select(s => SectorOf(s!.Value)).Distinct().Count());
        }

        [Fact]
        public void EverySideOfTheHullGetsASpot()
        {
            var res = Run(Enumerable.Repeat(1.5f, 12).ToArray(), (p, r) => true);
            Assert.Contains(res.Spots, s => s!.Value.x > Max.x);
            Assert.Contains(res.Spots, s => s!.Value.x < Min.x);
            Assert.Contains(res.Spots, s => s!.Value.z > Max.z);
            Assert.Contains(res.Spots, s => s!.Value.z < Min.z);
        }

        [Fact]
        public void BlockedFrontStillGivesSpotsOnTheLeft()
        {
            Func<(float x, float z), float, bool> noFront = (p, r) => p.x <= Max.x;
            var res = Run(new[] { 1.5f, 1.5f, 1.5f }, noFront);
            Assert.All(res.Spots, s => { Assert.NotNull(s); Assert.True(s!.Value.x <= Max.x); });
            Assert.Contains(res.Spots, s => s!.Value.x < Min.x);
        }

        [Fact]
        public void SpotsKeepBothRadiiAndMarginApart()
        {
            var radii = new[] { 2.1f, 1.4f, 1.8f, 2.0f, 1.5f };
            var res = Run(radii, (p, r) => true);
            for (int i = 0; i < radii.Length; i++)
                for (int j = i + 1; j < radii.Length; j++)
                    Assert.True(D(res.Spots[i]!.Value, res.Spots[j]!.Value) >= radii[i] + radii[j] + 1f - 1e-3f);
            Assert.Equal(1f, res.SpacingUsed);
        }

        [Fact]
        public void WideningHappensOnlyWhenNeeded()
        {
            var near = Run(new[] { 1.5f }, (p, r) => true);
            Assert.True(near.BandReached <= 20f);
            // Only ground beyond 50 m from the hull is valid.
            var far = Run(new[] { 1.5f, 1.5f }, (p, r) => ShipHull.Distance(p, Min, Max) > 50f);
            Assert.All(far.Spots, s => Assert.NotNull(s));
            Assert.True(far.BandReached > 50f);
            Assert.True(far.BandReached <= 80f);
        }

        [Fact]
        public void NothingIsPlacedBeyondTheMaximum()
        {
            var res = Run(new[] { 1.5f, 1.5f }, (p, r) => ShipHull.Distance(p, Min, Max) > 60f, max: 40f);
            Assert.All(res.Spots, s => Assert.Null(s));
            Assert.Equal(2, res.Leftover);
        }

        [Fact]
        public void CrammingShrinksTheSpacingAndNeverGoesBelowTheGap()
        {
            // Only two points are valid, 3.2 to 3.6 m apart: two slimes fit only when the spacing shrinks, whichever point goes first.
            var grid = LandingRing.Candidates(Min, Max, 6f, 30f, 0.5f).ToList();
            var pair = grid.SelectMany(a => grid.Select(b => (a, b))).First(t => D(t.a, t.b) >= 3.25f && D(t.a, t.b) < 3.6f);
            Func<(float x, float z), float, bool> patch = (p, r) => p == pair.a || p == pair.b;
            var res = Run(new[] { 1.5f, 1.5f }, patch, max: 30f, margin: 1f, cram: 0.2f, step: 0.5f);
            Assert.All(res.Spots, s => Assert.NotNull(s));
            Assert.True(res.SpacingUsed < 1f);
            Assert.True(res.SpacingUsed >= RingSpots.CramGap - 1e-4f);
            Assert.True(D(res.Spots[0]!.Value, res.Spots[1]!.Value) >= 3f + res.SpacingUsed - 1e-3f);
        }

        [Fact]
        public void TooManySlimesGiveLeftoversNeverASharedPoint()
        {
            Func<(float x, float z), float, bool> patch = (p, r) => D(p, (20f, 0f)) <= 1.9f;
            var res = Run(Enumerable.Repeat(1.5f, 5).ToArray(), patch, max: 30f, step: 0.5f);
            Assert.True(res.Leftover >= 3);
            var spots = res.Spots.Where(s => s.HasValue).Select(s => s!.Value).ToList();
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.True(D(spots[i], spots[j]) >= 3f + RingSpots.CramGap - 1e-3f);
        }

        [Fact]
        public void ThirtyFourSlimesAllGetDistinctSpots()
        {
            var rng = new Random(7);
            var radii = Enumerable.Range(0, 34).Select(_ => 1.43f + (float)rng.NextDouble() * 0.69f).ToArray();
            var res = Run(radii, (p, r) => true);
            Assert.Equal(0, res.Leftover);
            for (int i = 0; i < radii.Length; i++)
                for (int j = i + 1; j < radii.Length; j++)
                    Assert.True(D(res.Spots[i]!.Value, res.Spots[j]!.Value) >= radii[i] + radii[j] + 1f - 1e-3f);
        }

        [Fact]
        public void ExpensiveCheckSkipsPointsAlreadyFailed()
        {
            int calls = 0;
            Run(new[] { 2f, 2f }, (p, r) => { calls++; return p.x > Max.x + 20f; });
            var all = LandingSpots.Candidates(Min, Max, 6f, 80f, 2f).Count;
            Assert.True(calls < all * 2);
        }

        [Fact]
        public void InvalidPointsAreNeverUsed()
        {
            // The hop floor refuses every point with x above 0.
            Func<(float x, float z), float, bool> hopFloor = (p, r) => p.x < 0f;
            var res = Run(Enumerable.Repeat(1.5f, 8).ToArray(), hopFloor);
            Assert.All(res.Spots, s => Assert.True(s!.Value.x < 0f));
        }

        [Fact]
        public void ClaimedDiscsAreRespected()
        {
            var first = Run(new[] { 1.5f }, (p, r) => true).Spots[0]!.Value;
            var res = RingSpots.Plan(new[] { 1.5f }, Min, Max, Lane, new List<(float x, float z, float r)> { (first.x, first.z, 1f) },
                (p, r) => true, 6f, 20f, 80f, 10f, 1f, 0.2f);
            Assert.True(D(res.Spots[0]!.Value, first) >= 3.5f - 1e-3f);
        }

        [Fact]
        public void TwoPassPutsASlimeWithNoStrictSpotOnAProbeOnlySpotAndMarksItLoose()
        {
            var res = RingSpots.PlanTwoPass(new[] { 1.5f, 1.5f }, Min, Max, Lane, None, (p, r) => false, (p, r) => true, 6f, 20f, 80f, 10f, 1f, 0.2f);
            Assert.All(res.Spots, s => Assert.NotNull(s));
            Assert.All(res.Loose, l => Assert.True(l));
            Assert.Equal(2, res.LooseCount);
        }

        [Fact]
        public void TwoPassKeepsStrictSpotsStrictAndSendsOnlyTheRestToTheRoof()
        {
            // Strict ground only on the +x side, loose nowhere: the slimes that fit there are placed, the rest have no spot.
            var res = RingSpots.PlanTwoPass(Enumerable.Repeat(1.5f, 12).ToArray(), Min, Max, Lane, None, (p, r) => p.x > Max.x, (p, r) => false, 6f, 20f, 80f, 10f, 1f, 0.2f);
            Assert.Equal(0, res.LooseCount);
            Assert.Contains(res.Spots, s => s.HasValue);
            for (int i = 0; i < res.Spots.Length; i++) Assert.False(res.Loose[i]);
        }

        [Fact]
        public void TwoPassWithNeitherLeavesTheSlimeWithoutASpot()
        {
            var res = RingSpots.PlanTwoPass(new[] { 1.5f }, Min, Max, Lane, None, (p, r) => false, (p, r) => false, 6f, 20f, 80f, 10f, 1f, 0.2f);
            Assert.Null(res.Spots[0]);
        }

        [Fact]
        public void BandSearchedGrowsToTheLimitWhenNothingFits()
        {
            var res = Run(new[] { 1.5f }, (p, r) => false);
            Assert.Null(res.Spots[0]);
            Assert.Equal(0f, res.BandReached);
            Assert.Equal(80f, res.BandSearched);
        }

        [Fact]
        public void TwoPassReportsBothPasses()
        {
            var res = RingSpots.PlanTwoPass(new[] { 1.5f, 1.5f }, Min, Max, Lane, None, (p, r) => false, (p, r) => true, 6f, 20f, 80f, 10f, 1f, 0.2f);
            Assert.Equal(80f, res.Strict.BandSearched);
            Assert.NotNull(res.LoosePass);
            Assert.True(res.LoosePass!.BandReached > 0f);
        }
    }
}
