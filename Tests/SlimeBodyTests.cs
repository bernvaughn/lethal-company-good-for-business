using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeBodyTests
    {
        [Theory]
        [InlineData(1f)] [InlineData(1.5f)] [InlineData(2f)] [InlineData(3f)]
        public void RadiusGrowsWithScale(float scale)
        {
            Assert.Equal(0.12f * scale, SlimeBody.Radius(scale), 4);
            Assert.Equal(0.2f * scale, SlimeBody.Height(scale), 4);
        }

        [Fact]
        public void PersonalFactorChangesScale()
        {
            float lo = SlimeBody.Scale(2f, 0.5f, 1f, false, 100f, false);
            float hi = SlimeBody.Scale(2f, 1.5f, 1f, false, 100f, false);
            Assert.Equal(1f, lo, 3);
            Assert.Equal(3f, hi, 3);
            Assert.True(SlimeBody.Radius(hi) > SlimeBody.Radius(lo));
        }

        [Fact]
        public void FillBlendsFromBaby()
        {
            Assert.Equal(1.5f, SlimeBody.Scale(2f, 1f, 0.5f, false, 100f, false), 3);
        }

        [Fact]
        public void HurtCreatureShrinksFromItsClampedSize()
        {
            float full = SlimeBody.Scale(6f, 1f, 1f, false, 1.2f, true);
            float half = SlimeBody.Scale(6f, 1f, 0.5f, false, 1.2f, true);
            float none = SlimeBody.Scale(6f, 1f, 0f, false, 1.2f, true);
            Assert.Equal(1f, none, 3);
            Assert.Equal((1f + full) / 2f, half, 3);
        }

        [Fact]
        public void HurtTooBigCreatureShrinksBelowTheDoor()
        {
            float hurt = SlimeBody.Scale(6f, 1f, 0.1f, true, 1.2f, true);
            float full = SlimeBody.Scale(6f, 1f, 1f, true, 1.2f, true);
            Assert.True(hurt < full);
        }

        [Fact]
        public void CreatureFitsTheDoor()
        {
            float free = SlimeBody.Scale(6f, 1f, 1f, false, 100f, false);
            float clamped = SlimeBody.Scale(6f, 1f, 1f, false, 1.2f, true);
            Assert.True(clamped < free);
        }

        [Fact]
        public void ProbeHeightIsCapped()
        {
            Assert.Equal(SlimeBody.Height(2f), SlimeBody.ProbeHeight(2f), 4);
            Assert.Equal(1.5f, SlimeBody.ProbeHeight(50f), 4);
        }

        [Fact]
        public void RingPointsAreUnit()
        {
            var pts = SlimeBody.RingPoints(8);
            Assert.Equal(8, pts.Count);
            foreach (var p in pts) Assert.Equal(1f, p.x * p.x + p.z * p.z, 3);
        }
    }
}
