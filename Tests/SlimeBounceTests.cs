using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeBounceTests
    {
        private static float Speed(float fall, bool jump = false, int stage = 1, float factor = 0.6f)
            => SlimeBounce.BounceSpeed(fall, factor, 8f, 24f, jump, 1.25f, stage, 3);

        [Fact]
        public void BounceGrowsWithFallSpeed()
        {
            Assert.True(Speed(20f) < Speed(30f));
            Assert.True(Speed(30f) < Speed(38f));
        }

        [Fact]
        public void BounceStaysBetweenMinAndMax()
        {
            Assert.Equal(8f, Speed(5f));
            Assert.Equal(24f, Speed(200f));
            Assert.Equal(24f, Speed(200f, jump: true));
        }

        [Fact]
        public void FactorZeroGivesTheMinimum() => Assert.Equal(8f, Speed(40f, factor: 0f));

        [Fact]
        public void JumpBoostRaisesTheBounce() => Assert.True(Speed(26f, jump: true) > Speed(26f));

        [Fact]
        public void BiggerSlimesBounceHigher() => Assert.True(Speed(26f, stage: 3) > Speed(26f, stage: 0));

        [Fact]
        public void MaxBelowMinIsRaisedToMin()
            => Assert.Equal(10f, SlimeBounce.BounceSpeed(30f, 0.6f, 10f, 5f, false, 1.25f, 0, 3));

        [Theory]
        [InlineData(0f, false)] [InlineData(4.9f, false)] [InlineData(5f, true)] [InlineData(30f, true)]
        public void FallingThreshold(float v, bool falling) => Assert.Equal(falling, SlimeBounce.IsFalling(v));

        // Body from y=0 to y=2, radius 1. The top half starts at y=1.
        [Fact]
        public void FallingIntoTheTopHalfTouches() => Assert.True(SlimeBounce.Touches(2.6f, 1.9f, 0.3f, 0f, 2f, 1f, 0.8f));

        [Fact]
        public void WalkingInAtFloorLevelDoesNot() => Assert.False(SlimeBounce.Touches(0.02f, 0f, 0.3f, 0f, 2f, 1f, 0.8f));

        [Fact]
        public void StandingInsideDoesNot() => Assert.False(SlimeBounce.Touches(0.5f, 0.4f, 0f, 0f, 2f, 1f, 0.8f));

        [Fact]
        public void SameFramePassDownToTheFloorStillTouches() => Assert.True(SlimeBounce.Touches(4f, 0f, 0.2f, 0f, 2f, 1f, 0.8f));

        [Fact]
        public void BesideTheBodyDoesNot() => Assert.False(SlimeBounce.Touches(2.6f, 1.9f, 2f, 0f, 2f, 1f, 0.8f));

        [Fact]
        public void AboveTheBodyOutOfReachDoesNot() => Assert.False(SlimeBounce.Touches(5f, 4.5f, 0f, 0f, 2f, 1f, 0.8f));

        [Fact]
        public void FloatingBodyUsesItsOwnHeight() => Assert.True(SlimeBounce.Touches(52.6f, 51.9f, 0f, 50f, 2f, 1f, 0.8f));

        [Fact]
        public void StrengthIsZeroToOne()
        {
            Assert.Equal(0f, SlimeBounce.Strength(-3f));
            Assert.Equal(1f, SlimeBounce.Strength(90f));
            Assert.InRange(SlimeBounce.Strength(15f), 0.4f, 0.6f);
        }

        [Fact]
        public void GraceCoversTheLandingAfterTheBounce()
        {
            var g = new BounceGrace();
            Assert.False(g.Active(0f, false));
            g.Start(1f);
            Assert.True(g.Active(1.1f, false));
            Assert.True(g.Active(1.5f, true));   // first ground touch is still covered
            Assert.True(g.Active(1.7f, true));
            Assert.False(g.Active(1.9f, true));  // grounded 0.3 s: over
        }

        [Fact]
        public void GraceEndsAfterThreeSecondsInTheAir()
        {
            var g = new BounceGrace();
            g.Start(0f);
            Assert.True(g.Active(2.9f, false));
            Assert.False(g.Active(3f, false));
        }

        [Fact]
        public void GraceGroundedTimerResetsInTheAirAndRestartWorks()
        {
            var g = new BounceGrace();
            g.Start(0f);
            Assert.True(g.Active(0.5f, true));
            Assert.True(g.Active(0.6f, false));
            Assert.True(g.Active(0.7f, true));
            Assert.True(g.Active(0.9f, true));
            Assert.False(g.Active(1.1f, true));
            g.Start(2f);
            Assert.True(g.Active(2.5f, false));
        }

        [Fact]
        public void LogLineText()
            => Assert.Equal("Player Sam bounced on Scout Slime (stage 2): fall speed 31.4 m/s, bounce speed 19.0 m/s, fall damage cancelled",
                SlimeBounce.LogLine("Sam", "Scout", 2, 31.44f, 19.04f));
    }
}
