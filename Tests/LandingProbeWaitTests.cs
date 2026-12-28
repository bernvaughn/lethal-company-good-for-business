using System.Collections;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LandingProbeWaitTests
    {
        [Fact] public void ProbeBuildingAtDescentStart_Waits() => Assert.True(LandingProbeWait.ShouldWait(true, true, 20f, false));
        [Fact] public void ProbeDoneWithGround_GoesAtOnce() => Assert.False(LandingProbeWait.ShouldWait(false, true, 20f, false));
        [Fact] public void ProbeNeverFinishes_LaunchesWhenBudgetIsLow() => Assert.False(LandingProbeWait.ShouldWait(true, false, 3f, false));
        [Fact] public void ShipLanded_NeverWaits() => Assert.False(LandingProbeWait.ShouldWait(true, false, 20f, true));
        [Fact] public void NoGroundProbeDone_StillWaitsWhileBudgetRemains() => Assert.True(LandingProbeWait.ShouldWait(false, false, 10f, false));

        private sealed class Clock { public double Now; }
        private static IEnumerator Job(Clock c, int n, double ms) { for (int i = 0; i < n; i++) { c.Now += ms; yield return null; } }

        [Fact]
        public void PumpedEveryFrame_IsDoneWithin2Seconds()
        {
            var clock = new Clock();
            var run = new SliceRunner(Job(clock, 62, 6.0));
            int frames = 0;
            while (!run.Pump(() => clock.Now, 4.0)) frames++;
            Assert.True(frames / 60.0 < 2.0);
            Assert.True(run.LongestMs <= 6.0 + 1e-9);
        }

        [Fact]
        public void PumpedEveryQuarterSecond_IsNotDoneIn10Seconds()
        {
            var clock = new Clock();
            var run = new SliceRunner(Job(clock, 62, 6.0));
            int ticks = 0;
            for (double t = 0; t < 10.0; t += 0.25) { ticks++; if (run.Pump(() => clock.Now, 4.0)) break; }
            Assert.False(run.Done);
        }

        [Fact]
        public void Line_Wording()
        {
            Assert.Equal("Landing launch waited 0.9 s for the ground probe (plan at 1.0 s after descent start, probe done)", LandingProbeWait.Line(0.9f, 1.0f, true, true));
            Assert.Contains("probe still building, launched to keep the touchdown budget", LandingProbeWait.Line(15f, 17f, false, false));
            Assert.Contains("no ground near the ramp foot", LandingProbeWait.Line(2f, 3f, true, false));
        }
    }
}
