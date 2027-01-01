using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FloorSearchGateTests
    {
        private static List<LandingSpot> Model(float y, int n = 40)
        {
            var list = new List<LandingSpot>();
            for (int i = 0; i < n; i++) list.Add(new LandingSpot { X = i * 0.5f, Y = y, Z = 1f, Width = 2f, InShip = true, Open = i % 2 == 0 });
            return list;
        }

        [Theory]
        [InlineData(true, FloorChangeReason.Wander, false)]
        [InlineData(true, FloorChangeReason.Job, true)]
        [InlineData(true, FloorChangeReason.Leaving, true)]
        [InlineData(true, FloorChangeReason.Home, true)]
        [InlineData(false, FloorChangeReason.Wander, true)]
        [InlineData(false, FloorChangeReason.Job, true)]
        public void OnlyAnIdleSlimeWithNoTripNeedsNoTarget(bool idle, FloorChangeReason reason, bool needs) =>
            Assert.Equal(needs, FloorSearchGate.NeedsTarget(idle, reason));

        [Fact]
        public void SameFloorPairIsAnsweredFromCacheUntilTheMapChanges()
        {
            var cache = new FloorSpotCache();
            int builds = 0;
            List<LandingSpot> Build() { builds++; return Model(5f); }
            var key = new FloorSpotKey(1, 7, 0f, 5f, 0.5f);
            Assert.Equal(FloorAnswer.Full, cache.Get(key, 1, Build, out _));
            for (int f = 2; f < 50; f++) Assert.Equal(FloorAnswer.Cache, cache.Get(key, f, Build, out _));
            Assert.Equal(1, builds);
            var next = new FloorSpotKey(2, 7, 0f, 5f, 0.5f);
            Assert.Equal(FloorAnswer.Full, cache.Get(next, 60, Build, out _));
            Assert.Equal(2, builds);
        }

        [Fact]
        public void CachedListEqualsAFreshListAndEditsDoNotLeak()
        {
            var cache = new FloorSpotCache();
            var key = new FloorSpotKey(1, 1, 0f, 5f, 0.5f);
            cache.Get(key, 1, () => Model(5f), out var first);
            first!.RemoveAll(s => s.Open);
            cache.Get(key, 2, () => Model(5f), out var again);
            var fresh = Model(5f);
            Assert.Equal(fresh.Count, again!.Count);
            for (int i = 0; i < fresh.Count; i++) Assert.Equal(fresh[i], again[i]);
        }

        [Fact]
        public void OnlyOneBuildRunsPerFrameForTheWholeHerd()
        {
            var cache = new FloorSpotCache();
            var a = new FloorSpotKey(1, 1, 0f, 5f, 0.5f);
            var b = new FloorSpotKey(1, 1, 5f, 0f, 0.5f);
            Assert.Equal(FloorAnswer.Full, cache.Get(a, 10, () => Model(5f), out _));
            Assert.Equal(FloorAnswer.Skipped, cache.Get(b, 10, () => Model(0f), out var none));
            Assert.Null(none);
            Assert.Equal(FloorAnswer.Cache, cache.Get(a, 10, () => Model(5f), out _)); // a hit uses no build
            Assert.Equal(FloorAnswer.Full, cache.Get(b, 11, () => Model(0f), out _));
            Assert.Equal(1, cache.MaxBuildsPerFrame);
        }

        [Theory]
        [InlineData(60f)]
        [InlineData(144f)]
        [InlineData(240f)]
        public void ASearchEndedByTheLimitContinuesAtAnyFrameRate(float fps)
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            Assert.Null(g.Check(0f, false));
            g.Begin(0f, false);
            g.EndedByLimit(0f, (1f, 0f, 1f), (9f, 9f), 6);
            float dt = 1f / fps;
            float t = 0f;
            while (g.Check(t, false) != null) t += dt; // the next turn comes after the short delay
            Assert.InRange(t, FloorSearchGate.ContinueDelay, FloorSearchGate.ContinueDelay + dt);
            Assert.Equal(6, g.ResumeFrom(t, (1f, 0f, 1f), (9f, 9f)));
            // the slime moved: start at zero
            Assert.Equal(0, g.ResumeFrom(t + dt, (3f, 0f, 1f), (9f, 9f)));
        }

        [Fact]
        public void ProgressOlderThanTheWindowIsDropped()
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            g.Begin(0f, false);
            g.EndedByLimit(0f, (1f, 0f, 1f), (9f, 9f), 6);
            Assert.Equal(0, g.ResumeFrom(FloorSearchGate.ContinueSeconds + 0.1f, (1f, 0f, 1f), (9f, 9f)));
        }

        [Fact]
        public void ALimitEndAtCandidateZeroBacksOff()
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            g.Begin(0f, false);
            g.EndedByLimit(0f, (0f, 0f, 0f), (1f, 1f), 0); // the door gate used the whole turn
            Assert.Equal(1, g.Refusals);
            Assert.NotNull(g.Check(0.5f, false));
            g.Begin(1.1f, false);
            g.EndedByLimit(1.1f, (0f, 0f, 0f), (1f, 1f), 0);
            Assert.Equal(2, g.Refusals);
            Assert.NotNull(g.Check(2.5f, false)); // 2 s wait
        }

        [Fact]
        public void ALimitEndWithNoProgressBacksOff()
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            g.Begin(0f, false);
            g.EndedByLimit(0f, (0f, 0f, 0f), (1f, 1f), 3);
            Assert.Equal(0, g.Refusals);
            g.Begin(0.06f, false);
            g.EndedByLimit(0.06f, (0f, 0f, 0f), (1f, 1f), 3); // no step forward
            Assert.Equal(FloorSkip.Backoff, g.Check(0.5f, false));
            Assert.Equal(1, g.Refusals);
        }

        [Fact]
        public void BackoffSurvivesATargetDriftOnTheSameFloorPair()
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            g.Begin(0f, false);
            g.Refused(0f);
            g.Begin(1.1f, false);
            g.Refused(1.1f);
            g.NotePair(0f, 5.02f); // target moved, same pair
            Assert.Equal(2, g.Refusals);
            Assert.Equal(FloorSkip.Wait, g.Check(1.5f, false));
            g.NotePair(5f, 0f); // new pair
            Assert.Equal(0, g.Refusals);
        }

        [Fact]
        public void StuckPathKeepsTheWaitAfterTheFirstStuckSearch()
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            Assert.Null(g.Check(0f, true));
            g.Begin(0f, true);
            for (float t = 0.02f; t < 0.95f; t += 0.02f) Assert.NotNull(g.Check(t, true));
            Assert.Null(g.Check(1.01f, true));
        }

        [Fact]
        public void AFrameCapSkipAsksAgainNextFrame()
        {
            var g = new FloorSearchGate();
            g.NotePair(0f, 5f);
            g.Begin(0f, true);
            g.Skipped();
            Assert.Null(g.Check(0.02f, true));
        }

        [Fact]
        public void PickStartsAtTheRecordedCandidate()
        {
            var spots = Model(5f, 12);
            var checkedAt = new List<int>();
            var progress = new PickProgress { Next = 3 };
            bool Never(LandingSpot s) { checkedAt.Add((int)(s.X * 2)); return false; }
            FloorJump.Pick(spots, (0f, 0f, 0f), (20f, 1f), 0.5f, 100f, new List<(float, float, float)>(), new List<(float, float, float)>(), Never, _ => true, new JumpTally(), false, 1f, 6, progress);
            Assert.Equal(0, progress.Next);
            Assert.Equal(3, checkedAt.Count); // candidates 3, 4 and 5 of 6: the first three were done on the earlier turn
        }
    }
}
