using System;
using System.Collections;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SliceRunnerTests
    {
        private sealed class Clock { public double Now; }

        /// <summary>A job of n steps, each costing ms on the fake clock.</summary>
        private static IEnumerator Job(Clock clock, int n, double ms)
        {
            for (int i = 0; i < n; i++) { clock.Now += ms; yield return null; }
        }

        [Fact]
        public void TwentySteps_OfOneMs_WithA4MsBudget_TakeSixPumps()
        {
            var clock = new Clock();
            var run = new SliceRunner(Job(clock, 20, 1.0));
            int frames = 0;
            while (!run.Pump(() => clock.Now, 4.0)) { frames++; Assert.True(frames < 100); }
            Assert.True(run.Done);
            Assert.Equal(6, run.Frames); // four steps a frame; the end of the job shows in the sixth
            Assert.Equal(20.0, run.TotalMs, 6);
            Assert.Equal(4.0, run.LongestMs, 6);
        }

        [Fact]
        public void ASlice_PassesTheBudget_ByAtMostOneStep()
        {
            var clock = new Clock();
            var run = new SliceRunner(Job(clock, 10, 3.0));
            run.Pump(() => clock.Now, 4.0);
            Assert.Equal(6.0, run.LongestMs, 6); // two steps: the second one began under the budget
            Assert.False(run.Done);
        }

        [Fact]
        public void NoBudget_RunsNothing()
        {
            var clock = new Clock();
            var run = new SliceRunner(Job(clock, 3, 1.0));
            Assert.False(run.Pump(() => clock.Now, 0.0));
            Assert.Equal(0, run.Frames);
            Assert.Equal(0.0, clock.Now);
        }

        [Fact]
        public void AnExceptionEndsTheJob_AndIsKept()
        {
            IEnumerator Bad() { yield return null; throw new InvalidOperationException("boom"); }
            var run = new SliceRunner(Bad());
            Assert.True(run.Pump(() => 0.0, double.MaxValue));
            Assert.True(run.Done);
            Assert.Equal("boom", run.Error!.Message);
        }

        [Fact]
        public void Pause_EndsTheFrame_AtOnce()
        {
            var clock = new Clock();
            IEnumerator Waits() { yield return SliceRunner.Pause; yield return null; }
            var run = new SliceRunner(Waits());
            Assert.False(run.Pump(() => clock.Now, 1000.0));
            Assert.Equal(1, run.Frames);
            Assert.True(run.Pump(() => clock.Now, 1000.0));
            Assert.Equal(2, run.Frames);
        }

        [Fact]
        public void SharedBudget_TwoJobsInOneFrame_StayUnderTheTotal()
        {
            var clock = new Clock();
            var budget = new FrameBudget();
            var a = new SliceRunner(Job(clock, 10, 1.0));
            var b = new SliceRunner(Job(clock, 10, 1.0));
            foreach (var job in new[] { a, b })
            {
                double left = budget.Remaining(7, 4.0);
                double t = clock.Now;
                job.Pump(() => clock.Now, left);
                budget.Spend(7, clock.Now - t);
            }
            Assert.Equal(4.0, a.TotalMs, 6);
            Assert.Equal(0, b.Frames); // nothing left for the second job in frame 7
            Assert.Equal(4.0, budget.Remaining(8, 4.0)); // a new frame starts again at the full budget
        }

        [Fact]
        public void Summary_NamesWorkFramesAndLongestSlice()
        {
            var clock = new Clock();
            var run = new SliceRunner(Job(clock, 4, 1.0));
            run.Pump(() => clock.Now, 2.0);
            run.Pump(() => clock.Now, 2.0);
            run.Pump(() => clock.Now, 2.0);
            Assert.Equal("work 4 ms over 3 frame(s), longest slice 2.0 ms, longest step 1.0 ms (step 1)", run.Summary());
        }

        [Fact]
        public void Summary_NamesTheLongestStep()
        {
            var clock = new Clock();
            var run = new SliceRunner(Named(clock));
            run.Pump(() => clock.Now, 100.0);
            Assert.Equal(5.0, run.LongestStepMs, 6);
            Assert.Equal("labels", run.LongestStep);
        }

        private static System.Collections.IEnumerator Named(Clock clock)
        {
            clock.Now += 1.0; yield return null;
            clock.Now += 5.0; yield return "labels";
            clock.Now += 2.0;
        }
    }
}
