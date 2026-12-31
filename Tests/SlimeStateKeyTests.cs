using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeStateKeyTests
    {
        [Fact]
        public void PackRoundTrips()
        {
            int key = SlimeStateKey.Pack(5, 3, SlimeJobBits.Porter | SlimeJobBits.Launching);
            Assert.Equal(5, SlimeStateKey.Mode(key));
            Assert.Equal(3, SlimeStateKey.TravelMode(key));
            Assert.Equal(SlimeJobBits.Porter | SlimeJobBits.Launching, SlimeStateKey.Jobs(key));
        }

        [Fact]
        public void JobEdgesFindStartedAndEnded()
        {
            int a = SlimeStateKey.Pack(1, 0, SlimeJobBits.Porter | SlimeJobBits.Floating);
            int b = SlimeStateKey.Pack(1, 0, SlimeJobBits.Floating | SlimeJobBits.PlayerTrip);
            SlimeStateKey.JobEdges(a, b, out var started, out var ended);
            Assert.Equal(SlimeJobBits.PlayerTrip, started);
            Assert.Equal(SlimeJobBits.Porter, ended);
        }

        [Fact]
        public void DescribeNamesTheBits()
        {
            Assert.Equal("mode 2 travel 1", SlimeStateKey.Describe(SlimeStateKey.Pack(2, 1, SlimeJobBits.None)));
            Assert.Equal("mode 0 travel 0 Porter+Dead", SlimeStateKey.Describe(SlimeStateKey.Pack(0, 0, SlimeJobBits.Porter | SlimeJobBits.Dead)));
        }

        [Fact]
        public void EqualStatesGiveEqualKeys()
            => Assert.Equal(SlimeStateKey.Pack(1, 2, SlimeJobBits.Casino), SlimeStateKey.Pack(1, 2, SlimeJobBits.Casino));
    }
}
