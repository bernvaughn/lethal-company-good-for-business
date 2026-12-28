using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BounceBoingTests
    {
        [Fact]
        public void SampleCountAndEnds()
        {
            var d = BounceBoing.Samples(BounceBoing.BaseHz(1, 3));
            Assert.Equal((int)(BounceBoing.SampleRate * BounceBoing.Seconds), d.Length);
            Assert.Equal(0f, d[0]);
            Assert.Equal(0f, d[d.Length - 1]);
        }

        [Fact]
        public void PeakStaysWithinLimit()
        {
            float peak = BounceBoing.Samples(BounceBoing.BaseHz(0, 3)).Max(System.Math.Abs);
            Assert.InRange(peak, 0.3f, BounceBoing.Peak);
        }

        [Fact]
        public void BiggerSlimeIsLower() => Assert.True(BounceBoing.BaseHz(3, 3) < BounceBoing.BaseHz(0, 3));

        [Fact]
        public void VolumeRule()
        {
            Assert.Equal(0f, BounceBoing.Volume(0f, 1f));
            Assert.True(BounceBoing.Volume(0.8f, 1f) > BounceBoing.Volume(0.8f, 0f));
            Assert.Equal(0.8f, BounceBoing.Volume(0.8f, 1f), 3);
            Assert.True(BounceBoing.Volume(5f, 5f) <= 1f);
        }
    }
}
