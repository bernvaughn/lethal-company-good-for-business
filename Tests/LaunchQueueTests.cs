using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LaunchQueueTests
    {
        [Fact]
        public void ItemsComeOutInPlannedOrder_WithDelayLessTheTimePassed()
        {
            var q = new LaunchQueue<string>(new[] { "a", "b", "c" }, new[] { 0f, 0.5f, 2f });
            Assert.True(q.TryTake(0.25f, out var x, out var d0));
            Assert.Equal("a", x); Assert.Equal(0f, d0);
            Assert.True(q.TryTake(0.25f, out x, out var d1));
            Assert.Equal("b", x); Assert.Equal(0.25f, d1, 4);
            Assert.True(q.TryTake(0.25f, out x, out var d2));
            Assert.Equal("c", x); Assert.Equal(1.75f, d2, 4);
            Assert.True(q.Empty);
            Assert.False(q.TryTake(0f, out _, out _));
        }

        [Fact]
        public void Clear_DropsTheRest() { var q = new LaunchQueue<int>(new[] { 1, 2 }, new[] { 0f, 0f }); q.Clear(); Assert.True(q.Empty); Assert.Equal(0, q.Count); }

        [Fact]
        public void TheSliceCap_AllowsTheOldTotalSearchTime() =>
            Assert.True(LandingPlanSlices.MaxSlices * 4.0 >= 16 * 12.0);
    }
}
