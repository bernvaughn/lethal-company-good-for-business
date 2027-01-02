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

        private static IEnumerator Labelled(Clock clock)
        {
            clock.Now += 1.0; yield return "small";
            clock.Now += 5.0; yield return "big";
            clock.Now += 2.0; yield return "medium";
        }

        [Fact]
        public void LastPumpStep_NamesTheLongestStepOfThatPumpOnly()
        {
            var clock = new Clock();
            var run = new SliceRunner(Labelled(clock));
            run.Pump(() => clock.Now, 1000.0);
            Assert.Equal("big", run.LongestStep);
            Assert.Equal("big", run.LastPumpStep);
            Assert.Equal(5.0, run.LastPumpStepMs, 6);
        }

        [Fact]
        public void LastPumpStep_ResetsOnTheNextPump()
        {
            var clock = new Clock();
            var run = new SliceRunner(Labelled(clock));
            run.Pump(() => clock.Now, 0.5); // runs only the first step
            Assert.Equal("small", run.LastPumpStep);
            run.Pump(() => clock.Now, 0.5);
            Assert.Equal("big", run.LastPumpStep);
            run.Pump(() => clock.Now, 0.5);
            Assert.Equal("medium", run.LastPumpStep);
            Assert.Equal(2.0, run.LastPumpStepMs, 6);
        }

        [Fact]
        public void Claimants_NeverPassTheTotal_InOneFrame()
        {
            var b = new FrameBudget();
            double sum = 0;
            foreach (var key in new[] { "a", "b", "c" })
            {
                double g = b.Grant(1, key, 4.0);
                Assert.True(g <= 4.0 - sum + 1e-9);
                b.Spend(1, key, g);
                sum += g;
            }
            Assert.True(sum <= 4.0 + 1e-9);
        }

        [Fact]
        public void ALoneClaimant_GetsTheWholeTotal()
        {
            var b = new FrameBudget();
            Assert.Equal(4.0, b.Grant(1, "walk map", 4.0), 6);
        }

        [Fact]
        public void TheFirstCaller_CannotStarveBusyClaimants()
        {
            var b = new FrameBudget();
            // Frame 1: three claimants all use what they get. The first asker is greedy.
            foreach (var key in new[] { "a", "b", "c" }) b.Spend(1, key, b.Grant(1, key, 6.0));
            // Frame 2: the order stays the same. Each busy claimant still gets a share.
            var grants = new System.Collections.Generic.List<double>();
            foreach (var key in new[] { "a", "b", "c" })
            {
                double g = b.Grant(2, key, 6.0);
                grants.Add(g);
                b.Spend(2, key, g);
            }
            Assert.All(grants, g => Assert.True(g > 0.5));
            Assert.True(grants[0] <= 2.0 + 1e-9); // the first gets an equal share, not everything
        }

        [Fact]
        public void ASecondGrantInTheSameFrame_IsTheRestOfTheFirst()
        {
            var b = new FrameBudget();
            double g = b.Grant(1, "plan", 4.0);
            b.Spend(1, "plan", 1.5);
            Assert.Equal(g - 1.5, b.Grant(1, "plan", 4.0), 6);
        }

        private static IEnumerator Waiter(Clock clock)
        {
            clock.Now += 1.0; yield return SliceRunner.Wait("waiting on probe");
            clock.Now += 1.0; yield return "second";
        }

        [Fact]
        public void Wait_EndsThePump_AndNamesTheStep()
        {
            var clock = new Clock();
            var run = new SliceRunner(Waiter(clock));
            run.Pump(() => clock.Now, 100.0);
            Assert.False(run.Done);
            Assert.Equal("waiting on probe", run.LastPumpStep);
            run.Pump(() => clock.Now, 100.0); // the next pump runs on: "second", then the end
            Assert.True(run.Done);
        }

        [Fact]
        public void ChunkedScan_VisitsEachItemOnce_InChunksNoLargerThanTheSize()
        {
            var seen = new System.Collections.Generic.List<int>();
            int biggest = 0, steps = 0;
            foreach (var (start, end) in ChunkedScan.Chunks(200, 64))
            {
                biggest = Math.Max(biggest, end - start);
                steps++;
                for (int i = start; i < end; i++) seen.Add(i);
            }
            Assert.Equal(200, seen.Count);
            for (int i = 0; i < seen.Count; i++) Assert.Equal(i, seen[i]);
            Assert.Equal(64, biggest);
            Assert.Equal(4, steps);
            Assert.Empty(ChunkedScan.Chunks(0, 64));
        }
    }
}
