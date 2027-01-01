using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HopRetryTests
    {
        private static readonly (float x, float z) Start = (1f, 1f), Goal = (40f, 40f), Block = (3f, 3f);

        [Fact]
        public void TheWaitGrowsAndStaysAtTheCap()
        {
            var r = new HopRetry();
            float now = 0f;
            var seen = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 7; i++)
            {
                r.Refused(now, Start, Goal, Block);
                seen.Add(r.Left(now));
                now += r.Left(now);
            }
            Assert.Equal(new[] { 0.5f, 1f, 2f, 4f, 4f, 4f, 4f }, seen.ToArray());
            Assert.True(seen.TrueForAll(w => w <= 4f));
        }

        [Fact]
        public void TheSameTestIsNotRunWhileTheWaitHolds()
        {
            var r = new HopRetry();
            r.Refused(0f, Start, Goal, Block);
            Assert.True(r.Waiting(0.2f, Start, Goal));
            Assert.False(r.Waiting(0.6f, Start, Goal));
        }

        [Theory]
        [InlineData(0.1f, 0f, false)] // a small move keeps the wait
        [InlineData(0.5f, 0f, true)]  // the slime moved
        [InlineData(0f, 1f, true)]    // the goal moved
        [InlineData(0f, 0.3f, false)]
        public void ATestIsAllowedAgainWhenTheSlimeOrGoalMoves(float dStart, float dGoal, bool resets)
        {
            var r = new HopRetry();
            r.Refused(0f, Start, Goal, Block);
            r.Refused(0.5f, Start, Goal, Block); // wait is now 1 s
            var start = (Start.x + dStart, Start.z);
            var goal = (Goal.x + dGoal, Goal.z);
            Assert.Equal(!resets, r.Waiting(0.6f, start, goal));
            if (resets) Assert.Equal(0, r.Refusals);
        }

        [Fact]
        public void AMovedBlockerStartsTheWaitOver()
        {
            var r = new HopRetry();
            r.Refused(0f, Start, Goal, Block);
            r.Refused(0.5f, Start, Goal, Block);
            Assert.Equal(2, r.Refusals);
            Assert.False(r.BlockerMoved((3.1f, 3f)));
            Assert.True(r.BlockerMoved((4f, 3f)));
            // A refusal with a moved blocker counts as the first again.
            r.Refused(2f, Start, Goal, (4f, 3f));
            Assert.Equal(1, r.Refusals);
            Assert.Equal(0.5f, r.Left(2f));
        }

        [Fact]
        public void AHopResetsTheWait()
        {
            var r = new HopRetry();
            r.Refused(0f, Start, Goal, Block);
            r.Reset();
            Assert.False(r.Waiting(0.1f, Start, Goal));
            Assert.Equal(0, r.Refusals);
        }

        [Fact]
        public void OnlyTheFourReasonsBackOff()
        {
            Assert.True(HopRetry.Backs(HopRefusal.PathBlocked));
            Assert.True(HopRetry.Backs(HopRefusal.OtherSlime));
            Assert.True(HopRetry.Backs(HopRefusal.NoFloor));
            Assert.True(HopRetry.Backs(HopRefusal.BodyBlocked));
            Assert.False(HopRetry.Backs(HopRefusal.NotCloser));
        }

        [Fact]
        public void AHeldNapIsCheckedAtMostOncePerWaitAndAMoveResetsIt()
        {
            var n = new NapHoldBackoff();
            var at = (5f, 5f);
            n.Held(0f, at);
            Assert.True(n.Waiting(0.5f, at));
            Assert.False(n.Waiting(1.1f, at));
            n.Held(1.1f, at);
            Assert.Equal(2f, NapHoldBackoff.WaitFor(n.Holds));
            Assert.True(n.Waiting(2.5f, at));
            // Every tick of 0.05 s in the 2 s wait is skipped.
            int checks = 0;
            for (float t = 1.2f; t < 3.0f; t += 0.05f) if (!n.Waiting(t, at)) checks++;
            Assert.Equal(0, checks);
            Assert.False(n.Waiting(2.6f, (6f, 5f))); // the slime moved: checked at once
            Assert.Equal(0, n.Holds);
            Assert.Equal(4f, NapHoldBackoff.WaitFor(9));
        }

        [Fact]
        public void RidersSleepersAndHeldSlimesNeverTest()
        {
            Assert.False(HopTestGate.Allowed(true, false, false));
            Assert.False(HopTestGate.Allowed(false, true, false));
            Assert.False(HopTestGate.Allowed(false, false, true));
            Assert.True(HopTestGate.Allowed(false, false, false));
        }

        [Fact]
        public void ATooBigSlimeAtAGapItCannotFitNeverRetriesThePlainTest()
        {
            // Opening 1.41 m, needs 1.61 m.
            Assert.Equal(GapChoice.Detour, GapRoute.Decide(1.41f, 1.61f, true, true, true));
            Assert.Equal(GapChoice.SuperJump, GapRoute.Decide(1.41f, 1.61f, true, true, false));
            Assert.Equal(GapChoice.Wait, GapRoute.Decide(1.41f, 1.61f, true, false, false));
            foreach (bool jump in new[] { false, true })
                foreach (bool detour in new[] { false, true })
                    Assert.NotEqual(GapChoice.Retry, GapRoute.Decide(1.41f, 1.61f, true, jump, detour));
            Assert.Equal(GapChoice.Retry, GapRoute.Decide(1.8f, 1.61f, true, true, true)); // it fits
            Assert.Equal(GapChoice.Retry, GapRoute.Decide(0f, 1.61f, true, true, true));   // no opening measured
            Assert.Equal(GapChoice.Retry, GapRoute.Decide(1.41f, 1.61f, false, true, true)); // not too big
        }
    }
}
