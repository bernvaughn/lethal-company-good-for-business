using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LogRateTests
    {
        [Fact]
        public void RepeatsCountUntilTheOriginalDeadline()
        {
            var rate = new LogRate();
            Assert.True(rate.Allow("scan", 0, 10, out var first));
            Assert.Empty(first);
            Assert.False(rate.Allow("scan", 0, 10, out _));
            Assert.False(rate.Allow("scan", 9.99, 10, out _));
            Assert.True(rate.Allow("scan", 10, 10, out var next));
            Assert.Equal(" (+2 more)", next);
            Assert.True(rate.Allow("scan", 20, 10, out var last));
            Assert.Empty(last);
        }

        [Fact]
        public void SitesHaveSeparateWindowsAndCounts()
        {
            var rate = new LogRate();
            Assert.True(rate.Allow("update", 1, 10, out _));
            Assert.False(rate.Allow("update", 2, 10, out _));
            Assert.True(rate.Allow("retry", 2, 1, out var first));
            Assert.Empty(first);
            Assert.True(rate.Allow("retry", 3, 1, out _));
            Assert.True(rate.Allow("update", 11, 10, out var next));
            Assert.Equal(" (+1 more)", next);
        }
    }
}
