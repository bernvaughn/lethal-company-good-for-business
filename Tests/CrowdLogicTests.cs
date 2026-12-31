using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CrowdBackoffTests
    {
        [Fact]
        public void CrowdLimitKeepsTheNearestCandidates()
        {
            var spots = ClearSpots.Candidates((0, 0), ClearSpots.Step, 6, (-8, -8), (8, 8), 0.25f, null, 0);
            var limited = ClearSpots.Candidates((0, 0), ClearSpots.Step, 6, (-8, -8), (8, 8), 0.25f, null, 0,
                maxCandidates: ClearSpots.CrowdLimit);
            Assert.Equal(ClearSpots.CrowdLimit, limited.Count);
            Assert.Equal(spots.GetRange(0, limited.Count), limited);
        }

        [Fact]
        public void FirstWaitIsFiveToSixSecondsAndGrowsToTenAtMost()
        {
            var b = new CrowdBackoff();
            double w1 = b.Fail(0, 0.5, 3);
            Assert.InRange(w1, 5.0, 6.0);
            double last = w1;
            for (int i = 0; i < 20; i++) last = b.Fail(0, 1.0, 3);
            Assert.InRange(last, 5.0, 10.0);
            Assert.True(CrowdBackoff.BaseWait(4) > CrowdBackoff.BaseWait(1));
            Assert.Equal(10.0, CrowdBackoff.BaseWait(99));
        }

        [Fact]
        public void SpreadDiffersByRandom()
        {
            var a = new CrowdBackoff(); var b = new CrowdBackoff();
            Assert.NotEqual(a.Fail(0, 0.1, 1), b.Fail(0, 0.9, 1));
        }

        [Fact]
        public void BlocksUntilTimeUpOrNeighbourLeaves()
        {
            var b = new CrowdBackoff();
            double w = b.Fail(100, 0.5, 4);
            Assert.True(b.Blocks(100.5, 4));
            Assert.True(b.Blocks(100.5, 5));
            Assert.False(b.Blocks(100.5, 3));
            Assert.False(b.Blocks(100 + w + 0.01, 4));
        }

        [Fact]
        public void SuccessResetsTheStreak()
        {
            var b = new CrowdBackoff();
            b.Fail(0, 0.5, 2); b.Fail(0, 0.5, 2);
            Assert.Equal(2, b.Streak);
            b.Success();
            Assert.Equal(0, b.Streak);
            Assert.False(b.Blocks(0.1, 2));
        }
    }

    public class CrowdRulesTests
    {
        [Theory]
        [InlineData(true, false, false, false, false, false, HopRefusal.OtherSlime, true)]   // idle aboard
        [InlineData(true, false, false, false, false, false, HopRefusal.DoorKeepOut, true)]
        [InlineData(true, false, false, false, false, false, HopRefusal.FloorStep, false)]   // other refusal
        [InlineData(true, false, false, false, true, true, HopRefusal.OtherSlime, true)]     // returning at the ramp
        [InlineData(false, false, false, false, true, true, HopRefusal.OtherSlime, true)]
        [InlineData(false, false, false, false, true, true, HopRefusal.DoorKeepOut, true)]
        [InlineData(false, false, false, false, false, true, HopRefusal.OtherSlime, false)]  // returning far away
        [InlineData(true, true, false, false, false, false, HopRefusal.OtherSlime, false)]   // too big
        [InlineData(true, false, false, true, false, false, HopRefusal.OtherSlime, false)]   // has a job
        [InlineData(true, false, true, false, false, false, HopRefusal.OtherSlime, false)]   // goal outside
        public void Cases(bool aboard, bool tooBig, bool outside, bool job, bool ramp, bool returning, HopRefusal r, bool expect) =>
            Assert.Equal(expect, CrowdRules.IsCrowdRefusal(aboard, tooBig, outside, job, ramp, returning, r));
    }

    public class SearchTurnsTests
    {
        [Fact]
        public void BudgetLimitsSearchesPerFrameAndOneAlwaysRuns()
        {
            var t = new SearchTurns(3.0);
            Assert.True(t.TryBegin(1, 10));
            t.End(10, 5.0);             // over the budget
            Assert.False(t.TryBegin(2, 10));
            Assert.False(t.TryBegin(3, 10));
            Assert.True(t.TryBegin(2, 11)); // the next frame refills, and 2 keeps its place
        }

        [Fact]
        public void FifoOrderHolds()
        {
            var t = new SearchTurns(3.0);
            Assert.True(t.TryBegin(1, 1)); t.End(1, 4);
            Assert.False(t.TryBegin(2, 1));
            Assert.False(t.TryBegin(3, 1));
            Assert.False(t.TryBegin(3, 2));
            Assert.False(t.TryBegin(3, 3)); // 2 is ahead of 3
            Assert.True(t.TryBegin(2, 3));
        }

        [Fact]
        public void DespawnReleasesTheNextTurn()
        {
            var t = new SearchTurns();
            Assert.True(t.TryBegin(1, 10));
            t.End(10, 4);
            Assert.False(t.TryBegin(2, 10));
            Assert.False(t.TryBegin(3, 10));
            t.Cancel(2);
            Assert.True(t.TryBegin(3, 11));
        }

        [Fact]
        public void FastSearchesShareAFrame()
        {
            var t = new SearchTurns(3.0);
            Assert.True(t.TryBegin(1, 5)); t.End(5, 1.0);
            Assert.True(t.TryBegin(2, 5)); t.End(5, 1.0);
        }

        [Fact]
        public void AStaleSlimeDoesNotHoldTheLine()
        {
            var t = new SearchTurns(3.0);
            t.TryBegin(1, 1); t.End(1, 9);
            Assert.False(t.TryBegin(2, 1));
            Assert.False(t.TryBegin(3, 1));
            Assert.True(t.TryBegin(3, 20)); // 2 stopped asking
        }
    }

    public class AiStaggerTests
    {
        [Fact]
        public void OffsetIsInRangeAndSpread()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (ulong id = 1; id <= 60; id++)
            {
                double o = AiStagger.Offset(id, 1.0);
                Assert.InRange(o, 0.0, 1.0);
                seen.Add((int)(o * 20));
            }
            Assert.True(seen.Count >= 12);
        }

        [Fact]
        public void WaitsWhenOverLimitButNotForever()
        {
            Assert.True(AiStagger.RunNow(0.5, 0));
            Assert.False(AiStagger.RunNow(5.0, 0));
            Assert.False(AiStagger.RunNow(5.0, 2));
            Assert.True(AiStagger.RunNow(5.0, 3));
        }
    }

    public class CrowdSimTests
    {
        private readonly Xunit.Abstractions.ITestOutputHelper _output;

        public CrowdSimTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

        [Fact]
        public void FullShipSearchesStayWithinBudgetAndBackOff()
        {
            const int slimes = 36; const double dt = 1.0 / 60.0; const double searchMs = 2.0;
            var before = new FrameCost();
            var after = new FrameCost();
            var turns = new SearchTurns(3.0);
            var back = new CrowdBackoff[slimes];
            var rnd = new Random(7);
            var next = new double[slimes];
            var lastSearch = new double[slimes];
            for (int i = 0; i < slimes; i++) { back[i] = new CrowdBackoff(); next[i] = AiStagger.Offset((ulong)i + 1, 1.0); lastSearch[i] = -1000; }
            int worstFrame = 0, total = 0;
            double minGap = double.MaxValue;
            for (int f = 0; f < 120 * 60; f++)
            {
                double now = f * dt;
                int ran = 0;
                if (f % 60 == 0)
                    for (int i = 0; i < slimes; i++) before.Add("room check", searchMs);
                before.EndFrame((float)now, f);
                for (int i = 0; i < slimes; i++)
                {
                    if (now < next[i]) continue;
                    if (back[i].Blocks(now, slimes)) { next[i] = now + 1.0; continue; }
                    if (!turns.TryBegin((ulong)i + 1, f)) continue;
                    turns.End(f, searchMs);
                    after.Add("room check", searchMs);
                    ran++;
                    total++;
                    minGap = Math.Min(minGap, now - lastSearch[i]); lastSearch[i] = now;
                    back[i].Fail(now, rnd.NextDouble(), slimes);
                    next[i] = now + 1.0;
                }
                after.EndFrame((float)now, f);
                worstFrame = Math.Max(worstFrame, ran);
            }
            _output.WriteLine("Before " + before.WindowLine(120f));
            _output.WriteLine("After " + after.WindowLine(120f));
            Assert.InRange(total, slimes * 10, slimes * 120 / 3);
            // The budget of 3 ms with 2 ms searches: at most 2 per frame.
            Assert.True(worstFrame <= 2, "worst frame ran " + worstFrame);
            Assert.True(minGap >= 4.99, "min gap " + minGap);
        }

        [Fact]
        public void ANeighbourLeavingReleasesAtOnce()
        {
            var b = new CrowdBackoff();
            b.Fail(0, 0.5, 36);
            Assert.True(b.Blocks(1, 36));
            var turns = new SearchTurns();
            bool searched = !b.Blocks(1, 35) && turns.TryBegin(1, 60);
            Assert.True(searched);
        }
    }

    public class ClosestPointRuleTests
    {
        [Theory]
        [InlineData(ColliderShape.Box, false, true)]
        [InlineData(ColliderShape.Sphere, false, true)]
        [InlineData(ColliderShape.Capsule, false, true)]
        [InlineData(ColliderShape.Mesh, true, true)]
        [InlineData(ColliderShape.Mesh, false, false)]
        [InlineData(ColliderShape.Terrain, false, false)]
        [InlineData(ColliderShape.Wheel, false, false)]
        public void Shapes(ColliderShape s, bool convex, bool ok) => Assert.Equal(ok, ClosestPointRule.Supported(s, convex));

        [Fact]
        public void OnlyTheHelperCallsClosestPoint()
        {
            var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            foreach (var file in System.IO.Directory.GetFiles(System.IO.Path.Combine(dir!.FullName, "src"), "*.cs", System.IO.SearchOption.AllDirectories))
            {
                if (System.IO.Path.GetFileName(file) == "ColliderPoint.cs") continue;
                Assert.False(System.IO.File.ReadAllText(file).Contains(".ClosestPoint("), System.IO.Path.GetFileName(file) + " calls ClosestPoint directly");
            }
        }
    }

    public class FrameCostWindowTests
    {
        [Fact]
        public void WindowReportsAverageMaxAndLongestCall()
        {
            var c = new FrameCost();
            c.Add("hop", 2.0); c.Add("hop", 1.0); c.EndFrame(0f, 1);
            c.Add("hop", 1.0); c.EndFrame(1f, 2);
            Assert.False(c.WindowDue(2f));
            Assert.True(c.WindowDue(5.5f));
            var line = c.WindowLine(5.5f);
            Assert.Contains("2 frames", line);
            Assert.Contains("hop avg 2.00 max 3.0 calls 3 longest 2.0", line);
            Assert.Contains("mod total avg 2.00 ms, max 3.0", line);
        }

        [Fact]
        public void NestedTimeIsCountedOnce()
        {
            var c = new FrameCost();
            c.Add("outer", 4.0); c.Add("inner", 3.0, nested: true); c.EndFrame(0f, 1);
            var line = c.WindowLine(6f);
            Assert.Contains("mod total avg 4.00", line);
            Assert.Contains("inner avg 3.00", line);
        }

        [Fact]
        public void WindowResetsAfterTheLine()
        {
            var c = new FrameCost();
            c.Add("a", 1.0); c.EndFrame(0f, 1);
            c.WindowLine(6f);
            Assert.False(c.WindowDue(6.1f));
        }
    }
}
