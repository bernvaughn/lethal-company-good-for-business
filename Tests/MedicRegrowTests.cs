using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MedicRegrowTests
    {
        private static int Run(int fed, float perDay, int steps, float stepFrac)
        {
            float carry = 0f;
            for (int i = 0; i < steps; i++) fed = MedicRegrow.Step(fed, 300, perDay, stepFrac, ref carry);
            return fed;
        }

        [Fact]
        public void HalfOverFullDay() => Assert.InRange(Run(0, 0.5f, 1000, 0.001f), 149, 151);

        [Fact]
        public void SmoothAfterQuarterDay() => Assert.InRange(Run(0, 0.5f, 250, 0.001f), 36, 38);

        [Fact]
        public void NoChangeInOrbit()
            => Assert.Equal(0f, MedicRegrow.DayFraction(false, true, 0.1f, 0.2f, 1f, 1f, 1000f));

        [Fact]
        public void ClockDropGivesZero()
            => Assert.Equal(0f, MedicRegrow.DayFraction(true, true, 0.9f, 0.0f, 1f, 1f, 1000f));

        [Fact]
        public void ClockDelta()
            => Assert.Equal(0.1f, MedicRegrow.DayFraction(true, true, 0.1f, 0.2f, 1f, 1f, 1000f), 3);

        [Fact]
        public void CompanyFallback()
            => Assert.Equal(0.01f, MedicRegrow.DayFraction(true, false, 0f, 0f, 10f, 1f, 1000f), 4);

        [Fact]
        public void ZeroTotalTimeGivesZero()
            => Assert.Equal(0f, MedicRegrow.DayFraction(true, false, 0f, 0f, 10f, 1f, 0f));

        [Fact]
        public void CapsAtCost() => Assert.Equal(300, Run(290, 1f, 10, 0.5f));

        [Fact]
        public void ZeroPerDayDoesNothing() => Assert.Equal(5, Run(5, 0f, 100, 0.1f));

        [Fact]
        public void EmptyReachesBiteMinInTwoThirdsDay()
        {
            int fed = Run(0, 0.5f, 660, 0.001f);
            Assert.True(fed < MedicBites.MinBiteFed(300, 3));
            fed = Run(0, 0.5f, 670, 0.001f);
            Assert.True(fed >= MedicBites.MinBiteFed(300, 3));
        }
    }
}
