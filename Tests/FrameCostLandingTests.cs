using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FrameCostLandingTests
    {
        [Fact]
        public void OneSummaryLinePerLanding()
        {
            var c = new FrameCost();
            int lines = 0;
            for (int landing = 0; landing < 3; landing++)
            {
                c.StartLanding();
                for (int f = 0; f < 10; f++) { c.Add("goo update", 1.0); c.EndFrame(f, f); }
                var line = c.EndLanding(48);
                Assert.NotNull(line);
                Assert.Contains("summary", line);
                lines++;
                Assert.Null(c.EndLanding(48));
            }
            Assert.Equal(3, lines);
        }

        [Fact]
        public void OrbitSummaryNamesTheOrbitBudgetAndMoreSteps()
        {
            var c = new FrameCost();
            c.StartLanding("Orbit");
            for (int f = 0; f < 10; f++)
            {
                for (int i = 0; i < 6; i++) c.Add("step " + i, 0.1 * (i + 1));
                c.EndFrame(f, f);
            }
            var line = c.EndLanding(48)!;
            Assert.StartsWith("Orbit frames summary (", line);
            Assert.Contains("(budget 1)", line);
            Assert.Contains("step 5", line);
            Assert.Contains("step 0", line); // six steps listed in orbit
        }

        [Fact]
        public void AddAndEndFrameAllocateNothingAfterWarmUp()
        {
            var c = new FrameCost();
            c.StartLanding();
            for (int f = 0; f < 5; f++)
            {
                c.Add("goo update", 1.0, false, 0.5); c.Add("hop drive", 0.5, true);
                c.EndFrame(0f, f);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < 1000; f++)
            {
                c.Add("goo update", 1.0, false, 0.5); c.Add("hop drive", 0.5, true);
                c.EndFrame(0f, f);
            }
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
