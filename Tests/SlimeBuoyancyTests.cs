using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeBuoyancyTests
    {
        [Fact]
        public void NoWaterGivesGround() => Assert.Equal(2f, SlimeBuoyancy.RestY(2f, null, 0.1f));

        [Fact]
        public void WaterBelowGroundGivesGround() => Assert.Equal(2f, SlimeBuoyancy.RestY(2f, 1f, 0.1f));

        [Fact]
        public void WaterAboveGivesSurfaceMinusSink() => Assert.Equal(4.9f, SlimeBuoyancy.RestY(2f, 5f, 0.1f), 4);

        [Fact]
        public void ShallowWaterNeverGoesBelowGround() => Assert.Equal(2f, SlimeBuoyancy.RestY(2f, 2.05f, 0.1f));

        [Fact]
        public void StepClampsToTarget() => Assert.Equal(1.1f, SlimeBuoyancy.Step(1f, 1.1f, 1.5f, 1f));

        [Fact]
        public void StepRisesAndFalls()
        {
            Assert.Equal(1.15f, SlimeBuoyancy.Step(1f, 5f, 1.5f, 0.1f), 4);
            Assert.Equal(4.85f, SlimeBuoyancy.Step(5f, 1f, 1.5f, 0.1f), 4);
        }

        [Fact]
        public void StepNeverOvershoots()
        {
            float y = 0f;
            for (int i = 0; i < 100; i++) { y = SlimeBuoyancy.Step(y, 1f, 1.5f, 0.1f); Assert.True(y <= 1f); }
            Assert.Equal(1f, y);
        }
    }
}
