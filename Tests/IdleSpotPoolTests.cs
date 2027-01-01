using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class IdleSpotPoolCapTests
    {
        private static IdleSpotPool Pool(int n)
        {
            var p = new IdleSpotPool();
            p.Reset(1, 1);
            for (int i = 0; i < n; i++) p.Add(i * 5f, 0f, 0f, 0, 2.5f);
            p.MarkReady();
            return p;
        }

        [Fact]
        public void ClaimClearanceRunsBeforeTheCostlyTest()
        {
            var p = Pool(3);
            var rng = new Random(1);
            Assert.Equal(TakeResult.Taken, p.Take(1UL, (0f, 0f), 0, 0.6f, 0f, 1000f, rng, 10, out _, _ => true));
            Assert.Equal(TakeResult.Taken, p.Take(2UL, (0f, 0f), 0, 0.6f, 0f, 1000f, rng, 10, out _, _ => true));
            Assert.Equal(TakeResult.Taken, p.Take(3UL, (0f, 0f), 0, 0.6f, 0f, 1000f, rng, 10, out _, _ => true));
            int before = p.AcceptCalls;
            int calls = 0;
            var r = p.Take(4UL, (0f, 0f), 0, 0.6f, 0f, 1000f, rng, 10, out _, _ => { calls++; return true; });
            Assert.Equal(TakeResult.Full, r);
            Assert.Equal(0, calls);
            Assert.Equal(before, p.AcceptCalls);
        }

        [Fact]
        public void TheAcceptCapEndsTheCall()
        {
            var p = Pool(20);
            int calls = 0;
            var r = p.Take(1UL, (0f, 0f), 0, 0.6f, 0f, 1000f, new Random(2), 4, out _, _ => { calls++; return false; });
            Assert.Equal(TakeResult.OutOfTries, r);
            Assert.Equal(4, calls);
        }

        [Fact]
        public void RefusedByEverySpotIsNoneAccepted()
        {
            var p = Pool(3);
            Assert.Equal(TakeResult.NoneAccepted, p.Take(1UL, (0f, 0f), 0, 0.6f, 0f, 1000f, new Random(3), 10, out _, _ => false));
        }

        [Fact]
        public void ClaimVersionRisesOnlyWhenAClaimIsGivenBack()
        {
            var p = Pool(2);
            int v0 = p.ClaimVersion;
            p.Release(7UL);
            Assert.Equal(v0, p.ClaimVersion);
            p.Take(7UL, (0f, 0f), 0, 0.6f, 0f, 1000f, new Random(4), 5, out _);
            int v1 = p.ClaimVersion;
            p.Release(7UL);
            Assert.True(p.ClaimVersion > v1);
            Assert.Equal(0, p.ClaimedBy(7UL));
        }

        [Fact]
        public void SpotBudgetIsSharedPerFrame()
        {
            var b = new SpotTryBudget();
            Assert.Equal(SpotTryBudget.PerCall, b.Grant(1));
            b.Spend(4);
            Assert.Equal(SpotTryBudget.PerCall, b.Grant(1));
            b.Spend(4);
            Assert.Equal(0, b.Grant(1));
            Assert.Equal(SpotTryBudget.PerCall, b.Grant(2));
            Assert.InRange(SpotTryBudget.WaitSeconds(0.0), 0.5f, 1f);
            Assert.InRange(SpotTryBudget.WaitSeconds(1.0), 0.5f, 1f);
        }
    }
}
