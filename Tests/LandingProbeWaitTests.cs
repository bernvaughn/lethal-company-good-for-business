using System.Collections;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LandingProbeWaitTests
    {
        [Theory]
        [InlineData(true, true, true, 20f, false, false)]
        [InlineData(false, true, true, 20f, false, true)]
        [InlineData(false, false, true, 20f, false, false)]
        [InlineData(false, false, false, 10f, false, true)]
        [InlineData(false, true, false, 20f, true, false)]
        [InlineData(false, true, false, 6.1f, false, false)]
        public void WaitForRequiredGroundOnly(bool mesh, bool building, bool ground, float budget, bool landed, bool wait) =>
            Assert.Equal(wait, LandingProbeWait.ShouldWait(mesh, building, ground, budget, 13, landed));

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
            var line = LandingProbeWait.Line(3f, 1f, "nav mesh", 0.2f, 2, 108, 775, 150.4, "pending");
            Assert.Contains("plan at 3.00 s", line);
            Assert.Contains("waited 1.00 s (nav mesh)", line);
            Assert.Contains("probe start 0.20 s, 2 jobs, 108 frames, work 775 ms", line);
            Assert.Contains("column write pending", line);
            Assert.False(LandingProbeWait.Late(3f));
            Assert.True(LandingProbeWait.Late(3.01f));
        }
    }
}
