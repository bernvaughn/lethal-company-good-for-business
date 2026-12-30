using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoAnticipationTests
    {
        [Fact]
        public void BobSpeedsUpWithTheStepAndIsCapped()
        {
            Assert.True(CasinoAnticipation.BobHz(3) > CasinoAnticipation.BobHz(0));
            Assert.Equal(CasinoAnticipation.MaxHz, CasinoAnticipation.BobHz(100));
            Assert.Equal(CasinoAnticipation.BobHz(0), CasinoAnticipation.BobHz(-4));
        }

        [Fact]
        public void BobStaysSmall()
        {
            for (float t = 0f; t < 5f; t += 0.05f)
                Assert.InRange(CasinoAnticipation.Bob(t, 2), -CasinoAnticipation.BobAmplitude - 1e-4f, CasinoAnticipation.BobAmplitude + 1e-4f);
        }

        [Fact]
        public void LeanIsMoreThanTheOldSlide()
            => Assert.True(CasinoAnticipation.LeanMeters > 0.15f && CasinoAnticipation.TiltDegrees > 0f);
    }
}
