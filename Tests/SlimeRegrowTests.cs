using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeRegrowTests
    {
        private static int Run(int hp, float perDay, int steps, float stepFrac)
        {
            float carry = 0f;
            for (int i = 0; i < steps; i++) hp = SlimeRegrow.Step(hp, 300, perDay, stepFrac, ref carry);
            return hp;
        }

        [Fact]
        public void HalfOverFullDay() => Assert.InRange(Run(0, 0.5f, 1000, 0.001f), 149, 151);

        [Fact]
        public void SmoothAfterQuarterDay() => Assert.InRange(Run(0, 0.5f, 250, 0.001f), 36, 38);

        [Fact]
        public void NoChangeInOrbit()
            => Assert.Equal(0f, SlimeRegrow.DayFraction(false, true, 0.1f, 0.2f, 1f, 1f, 1000f));

        [Fact]
        public void ClockDropGivesZero()
            => Assert.Equal(0f, SlimeRegrow.DayFraction(true, true, 0.9f, 0.0f, 1f, 1f, 1000f));

        [Fact]
        public void ClockDelta()
            => Assert.Equal(0.1f, SlimeRegrow.DayFraction(true, true, 0.1f, 0.2f, 1f, 1f, 1000f), 3);

        [Fact]
        public void CompanyFallback()
            => Assert.Equal(0.01f, SlimeRegrow.DayFraction(true, false, 0f, 0f, 10f, 1f, 1000f), 4);

        [Fact]
        public void ZeroTotalTimeGivesZero()
            => Assert.Equal(0f, SlimeRegrow.DayFraction(true, false, 0f, 0f, 10f, 1f, 0f));

        [Fact]
        public void CapsAtCost() => Assert.Equal(300, Run(290, 1f, 10, 0.5f));

        [Fact]
        public void ZeroPerDayDoesNothing() => Assert.Equal(5, Run(5, 0f, 100, 0.1f));

        [Fact]
        public void HurtHealthRegainsRateOfMax()
        {
            // 0.5 per day of 12 health: 6 over a whole day, from any hurt start.
            float carry = 0f;
            int hp = 3;
            for (int i = 0; i < 1000; i++) hp = SlimeRegrow.Step(hp, 12, 0.5f, 0.001f, ref carry);
            Assert.InRange(hp, 8, 10);
        }

        [Fact]
        public void FullHealthDoesNotChange()
        {
            float carry = 0.7f;
            Assert.Equal(12, SlimeRegrow.Step(12, 12, 0.5f, 0.5f, ref carry));
            Assert.Equal(0f, carry);
        }
    }
}
