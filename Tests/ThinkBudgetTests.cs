using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ThinkBudgetTests
    {
        [Fact]
        public void CapsTheMillisecondsPerFrameAndKeepsOrder()
        {
            var t = new ThinkBudget(3.0);
            Assert.True(t.TryBegin(1, 10, 3));
            t.End(10, 3.5);                      // the cap is spent
            Assert.False(t.TryBegin(2, 10, 3));
            Assert.False(t.TryBegin(3, 10, 3));
            Assert.Equal(2, t.Waiting);
        }

        [Fact]
        public void AWaiterKeepsItsPlaceInTheQueue()
        {
            var t = new ThinkBudget(3.0);
            Assert.True(t.TryBegin(1, 10, 9));
            t.End(10, 5);
            Assert.False(t.TryBegin(2, 10, 9));
            Assert.False(t.TryBegin(3, 10, 9));
            // Next frame 3 asks first, but 2 was first in line.
            Assert.False(t.TryBegin(3, 11, 9));
            Assert.True(t.TryBegin(2, 11, 9));
            t.End(11, 5);
            Assert.True(t.TryBegin(3, 12, 9));
        }

        [Fact]
        public void AtLeastOneJobRunsEveryFrame()
        {
            var t = new ThinkBudget(3.0);
            for (int f = 0; f < 20; f++)
            {
                Assert.True(t.TryBegin(7, f, 99));
                t.End(f, 50); // a long job: the next frame still lets one run
            }
        }

        [Fact]
        public void AJobThatWaitedItsLimitRunsAnyway()
        {
            var t = new ThinkBudget(3.0);
            int ranAt = -1;
            for (int f = 0; f < 20 && ranAt < 0; f++)
                for (ulong id = 1; id <= 10; id++)
                    if (t.TryBegin(id, f, 3)) { t.End(f, 10); if (id == 10) ranAt = f; }
            Assert.InRange(ranAt, 0, 3);
        }

        [Fact]
        public void KeysSeparateKindsOfWork()
        {
            Assert.NotEqual(ThinkBudget.Key(5, 0), ThinkBudget.Key(5, 1));
            Assert.NotEqual(ThinkBudget.Key(5, 0), ThinkBudget.Key(6, 0));
        }

        [Fact]
        public void SearchTurnsShareTheThinkBudget()
        {
            var think = new ThinkBudget(3.0);
            var turns = new SearchTurns(3.0, think.Budget);
            Assert.True(think.TryBegin(1, 5, 3));
            think.End(5, 3.5);
            Assert.True(turns.TryBegin(1, 5)); // the first search of a frame always runs
            turns.End(5, 1);
            Assert.False(turns.TryBegin(2, 5)); // the cap is spent by the interval and the search
        }

        [Fact]
        public void AHopDecisionWaitsAtMostSixFrames()
        {
            var turns = new SearchTurns(3.0);
            for (ulong id = 1; id <= 30; id++) if (turns.TryBegin(id, 0)) turns.End(0, 5);
            // Slime 30 asks every frame and takes a 5 ms search ahead of it each frame.
            int wait = 0;
            for (int f = 1; f < 40; f++)
            {
                for (ulong id = 1; id < 30; id++) if (turns.TryBegin(id, f)) turns.End(f, 5);
                if (turns.TryBegin(30, f)) { wait = f; break; }
            }
            Assert.InRange(wait, 1, ThinkBudget.HopDecisionWait);
        }
    }

    public class FrameRoleTests
    {
        [Fact]
        public void LinesNameTheRole()
        {
            var c = new FrameCost { Role = "client" };
            c.Add("a", 60);
            Assert.StartsWith("Frame cost (client):", Assert.Single(c.EndFrame(10f, 1)));
            Assert.StartsWith("Frame window (client, 1 frames)", c.WindowLine(20f));
        }

        [Fact]
        public void LandingLineReportsAgainstTheBudget()
        {
            var c = new FrameCost();
            c.StartLanding();
            for (int f = 0; f < 100; f++)
            {
                c.Add("goo update", 3.0, false, childMs: 2.0);
                c.Add("hop drive", 1.5, true);
                c.Add("AI interval", 0.5, true);
                if (f == 0) c.Add("spike", 25.0);
                c.EndFrame(f / 60f, f);
            }
            var line = c.EndLanding(30)!;
            Assert.Equal("Landing frames summary (host): slimes 30, frames 100, napping avg 0.0, mod avg 3.25 ms (budget 4), max 28.0 ms (budget 20), frames over 20 ms 1, frames over 4 ms 1; top: hop drive 1.50 ms, goo update other 1.00 ms, AI interval 0.50 ms", line);
            Assert.Null(c.EndLanding(30));
        }

        [Fact]
        public void ClientLineUsesTheClientBudget()
        {
            var c = new FrameCost { Role = "client" };
            c.StartLanding();
            c.Add("sync", 0.5);
            c.EndFrame(0f, 1);
            var line = c.EndLanding(30)!;
            Assert.Contains("Landing frames summary (client)", line);
            Assert.Contains("(budget 1)", line);
            Assert.Contains("(budget 5)", line);
        }

        [Fact]
        public void NoLandingNoLine()
        {
            var c = new FrameCost();
            c.Add("a", 1);
            c.EndFrame(0f, 1);
            Assert.Null(c.EndLanding(3));
        }
    }
}
