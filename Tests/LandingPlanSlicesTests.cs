using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;
using static GoodForBusiness.Logic.RingSpots;

namespace GoodForBusiness.Tests
{
    public class LandingPlanSlicesTests
    {
        private static readonly (float x, float z) Min = (-13.4f, -12.9f), Max = (13.4f, 12.9f);
        private static readonly (float x, float z) Lane = (1f, 0f);

        private static Result Run(int n, float radius, Func<(float x, float z), float, bool> valid, Func<bool>? stop, float firstMax = 10f, float limit = 170f)
        {
            var radii = new float[n];
            for (int i = 0; i < n; i++) radii[i] = radius;
            return Plan(radii, Min, Max, Lane, new List<(float x, float z, float r)>(), valid, 2f, firstMax, limit, 10f, 1f, CramGap, stop: stop);
        }

        [Fact]
        public void Plan_CutByStop_EndsWithBudget_AndLaterRunGoesOn()
        {
            int tried = 0;
            var cut = Run(6, 2f, (c, r) => { tried++; return true; }, () => tried >= 2, limit: 60f);
            Assert.Equal(SearchEnd.Budget, cut.End);
            Assert.Equal(0f, cut.BandCompleted);
            var full = Run(6, 2f, (c, r) => true, null, limit: 60f);
            Assert.Equal(SearchEnd.AllPlaced, full.End);
            Assert.Equal(0, full.Leftover);
        }

        [Fact]
        public void Plan_StopAfterNChecks_ReplayKeepsEarlierPlacements()
        {
            int tried = 0;
            var first = Run(6, 2f, (c, r) => { tried++; return true; }, () => tried >= 3, limit: 60f);
            Assert.Equal(SearchEnd.Budget, first.End);
            var again = Run(6, 2f, (c, r) => true, null, limit: 60f);
            for (int i = 0; i < 6; i++)
                if (first.Spots[i].HasValue) Assert.Equal(again.Spots[i], first.Spots[i]);
        }

        [Fact]
        public void Plan_WidensRingByRingUntilEverySlimeHasASpot()
        {
            // Nothing within 25 m of the hull is free: the search must widen past three rings.
            var res = Run(4, 2f, (c, r) => ShipHull.Distance(c, Min, Max) >= 25f, null);
            Assert.Equal(SearchEnd.AllPlaced, res.End);
            Assert.Equal(0, res.Leftover);
            Assert.True(res.Rings >= 3, $"rings {res.Rings}");
            Assert.True(res.PointsTried > 4);
            Assert.True(res.FarthestPlaced >= 25f);
            Assert.True(res.BandCompleted >= 25f);
        }

        [Fact]
        public void Plan_NothingFree_EndsAtTheLimit()
        {
            var res = Run(3, 2f, (c, r) => false, null, limit: 50f);
            Assert.Equal(SearchEnd.Limit, res.End);
            Assert.Equal(3, res.Leftover);
            Assert.Equal(50f, res.BandCompleted);
            Assert.Equal(0f, res.FarthestPlaced);
            Assert.True(res.Rings >= 5);
        }

        [Fact]
        public void TwoPass_ReportsLeftAndEnd()
        {
            var radii = new float[] { 2f, 2f };
            var none = new List<(float x, float z, float r)>();
            var two = PlanTwoPass(radii, Min, Max, Lane, none, (c, r) => false, (c, r) => false, 2f, 10f, 30f, 10f, 1f, CramGap);
            Assert.Equal(SearchEnd.Limit, two.End);
            Assert.Equal(2, two.Left);
            var ok = PlanTwoPass(radii, Min, Max, Lane, none, (c, r) => true, (c, r) => true, 2f, 10f, 30f, 10f, 1f, CramGap);
            Assert.Equal(SearchEnd.AllPlaced, ok.End);
            Assert.Equal(0, ok.Left);
        }

        [Theory]
        [InlineData(SearchEnd.AllPlaced, 0, 1, 0, 10f, "all placed", PlanAction.Launch)]
        [InlineData(SearchEnd.Budget, 5, 1, 0, 10f, "budget", PlanAction.Continue)]
        [InlineData(SearchEnd.Budget, 5, 16, 0, 10f, "slice cap", PlanAction.Launch)]
        [InlineData(SearchEnd.Budget, 5, 3, 0, 1.0f, "launch time", PlanAction.Launch)]
        [InlineData(SearchEnd.Budget, 5, 3, 0, 0.5f, "launch time", PlanAction.Launch)]
        [InlineData(SearchEnd.Limit, 5, 2, 0, 10f, "limit", PlanAction.Replan)]
        [InlineData(SearchEnd.Limit, 5, 2, 1, 10f, "limit", PlanAction.Replan)]
        [InlineData(SearchEnd.Limit, 5, 2, 2, 10f, "limit", PlanAction.Launch)]
        [InlineData(SearchEnd.Limit, 5, 2, 0, 1.5f, "launch time", PlanAction.Launch)]
        public void Next_EachBranch(SearchEnd end, int left, int slices, int replans, float secondsLeft, string reason, PlanAction action)
        {
            var step = LandingPlanSlices.Next(end, left, slices, replans, secondsLeft, 1.0f);
            Assert.Equal(action, step.Action);
            Assert.Equal(reason, step.Reason);
        }

        [Fact]
        public void LimitCause_NamesWhatSetTheLimit()
        {
            Assert.Equal("setting", LandingFrontier.LimitCause(170f, false, 50f, 0f));
            Assert.Equal("setting", LandingFrontier.LimitCause(170f, false, 50f, 300f));
            Assert.Equal("super jump", LandingFrontier.LimitCause(170f, true, 50f, 0f));
            Assert.Equal("ground edge", LandingFrontier.LimitCause(500f, false, 50f, 170f));
            Assert.Equal("ground edge", LandingFrontier.LimitCause(500f, true, 100f, 60f));
        }

        // Halation shape: a fifth of the points have no ground, nearly all of the near ones (within 30 m) are refused, the rest cost a lot.
        private sealed class Model
        {
            public readonly Dictionary<(float, float), bool> Cache = new Dictionary<(float, float), bool>();
            public int Used;
            public bool CheapFirst;
            public const int Budget = 2400;
            public bool Exhausted;

            private static int Hash((float x, float z) c) => (int)(((long)Math.Round(c.x * 7) * 73856093L ^ (long)Math.Round(c.z * 7) * 19349663L) & 0x7fffffff);

            public bool Valid((float x, float z) c, float r)
            {
                if (Cache.TryGetValue(c, out bool hit)) return hit;
                int h = Hash(c);
                bool noGround = h % 5 == 0;
                float d = ShipHull.Distance(c, Min, Max);
                bool refused = !noGround && d < 30f && h % 12 != 1;
                int cost = noGround ? 2 : refused && CheapFirst ? 4 : 26;
                if (Used + cost > Budget) { Exhausted = true; return false; }
                Used += cost;
                bool ok = !noGround && !refused;
                Cache[c] = ok;
                return ok;
            }
        }

        [Fact]
        public void Halation_OldOrderOneSliceFindsFew_NewOrderSlicedFindsMost()
        {
            var old = new Model { CheapFirst = false };
            var oneSlice = Run(12, 3f, old.Valid, () => old.Exhausted, limit: 170f);
            int oldPlaced = 12 - oneSlice.Leftover;
            Assert.Equal(SearchEnd.Budget, oneSlice.End);
            Assert.True(oldPlaced <= 6, $"old placed {oldPlaced}");

            var m = new Model { CheapFirst = true };
            Result? res = null;
            int slices = 0;
            while (slices < LandingPlanSlices.MaxSlices)
            {
                m.Used = 0; m.Exhausted = false; slices++;
                res = Run(12, 3f, m.Valid, () => m.Exhausted, limit: 170f);
                var step = LandingPlanSlices.Next(res.End, res.Leftover, slices, 0, 10f, 1f);
                if (step.Action != PlanAction.Continue) break;
            }
            Assert.NotNull(res);
            Assert.True(12 - res!.Leftover >= 10, $"placed {12 - res.Leftover} in {slices} slices, end {res.End}");
        }
    }
}
