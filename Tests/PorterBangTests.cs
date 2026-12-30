using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterBangTests
    {
        [Fact]
        public void ABangIsShortQuietEnoughAndDecays()
        {
            var s = PorterBang.Samples();
            Assert.Equal((int)(PorterBang.SampleRate * PorterBang.Seconds), s.Length);
            Assert.All(s, x => Assert.InRange(x, -1f, 1f));
            Assert.Contains(s, x => System.Math.Abs(x) > 0.05f);
            float head = s.Take(s.Length / 4).Max(x => System.Math.Abs(x));
            float tail = s.Skip(s.Length * 3 / 4).Max(x => System.Math.Abs(x));
            Assert.True(tail < head * 0.2f);
        }

        [Fact]
        public void ABangIsLoudAndReachesThirtyMeters()
        {
            Assert.True(PorterBang.Samples().Max(x => System.Math.Abs(x)) >= 0.5f);
            Assert.True(PorterBang.MinDistance < PorterBang.MaxDistance);
            Assert.True(PorterBang.MaxDistance > 30f);
        }

        [Fact]
        public void SamplesNeverChange() => Assert.Equal(PorterBang.Samples(), PorterBang.Samples());
    }
}
