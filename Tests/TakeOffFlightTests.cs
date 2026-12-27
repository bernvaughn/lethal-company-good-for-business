using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TakeOffFlightTests
    {
        [Fact]
        public void NearestFliesFirst()
        {
            var plan = TakeOffFlight.Plan(new[] { 30f, 5f, 12f }, 0f);
            Assert.Equal(new[] { 2, 0, 1 }, plan.Select(s => s.Order));
            Assert.True(plan[1].Delay < plan[2].Delay && plan[2].Delay < plan[0].Delay);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(30)]
        public void StaggerStepAndCap(int n)
        {
            var plan = TakeOffFlight.Plan(Enumerable.Range(0, n).Select(i => 5f + i).ToArray(), 0f);
            Assert.Equal(0f, plan.Min(s => s.Delay));
            Assert.True(plan.Max(s => s.Delay) <= TakeOffFlight.MaxStaggerSeconds + 1e-4f);
            var sorted = plan.OrderBy(s => s.Order).ToArray();
            for (int i = 1; i < n; i++)
                Assert.Equal(TakeOffFlight.Step(n), sorted[i].Delay - sorted[i - 1].Delay, 3);
        }

        [Fact]
        public void EveryFlightEndsBeforeTheDoorsClose()
        {
            var d = Enumerable.Range(0, 20).Select(i => i * 4f).ToArray();
            foreach (float elapsed in new[] { 0f, 0.5f, 1.5f })
                foreach (var s in TakeOffFlight.Plan(d, elapsed).Where(s => s.Fly))
                    Assert.True(elapsed + s.Delay + s.Duration <= TakeOffFlight.WindowSeconds + 1e-4f);
        }

        [Fact]
        public void DurationGrowsWithDistance()
        {
            Assert.True(TakeOffFlight.Duration(10f) < TakeOffFlight.Duration(40f));
            Assert.True(TakeOffFlight.Duration(500f) <= TakeOffFlight.MaxSeconds);
        }

        [Fact]
        public void FarOrLateSlimeIsTeleportedWithReason()
        {
            var far = TakeOffFlight.Plan(new[] { 200f }, 0f)[0];
            Assert.False(far.Fly);
            Assert.False(string.IsNullOrEmpty(far.Reason));
            var late = TakeOffFlight.Plan(new[] { 10f }, 3.5f)[0];
            Assert.False(late.Fly);
            Assert.NotNull(late.Reason);
        }

        [Fact]
        public void PeakGrowsAndIsCapped()
        {
            Assert.True(TakeOffFlight.Peak(10f) < TakeOffFlight.Peak(30f));
            Assert.Equal(TakeOffFlight.PeakMax, TakeOffFlight.Peak(1000f));
        }

        [Fact]
        public void BadDistancesAreSafe()
        {
            var plan = TakeOffFlight.Plan(new[] { float.NaN, -5f }, 0f);
            Assert.All(plan, s => Assert.True(s.Fly));
            Assert.Empty(TakeOffFlight.Plan(new float[0], 0f));
        }
    }
}
