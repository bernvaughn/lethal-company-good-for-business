using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoAnticipationTests
    {
        [Fact]
        public void NodStartsAtOnePerSecondAndSpeedsUpToTwo()
        {
            Assert.Equal(1f, CasinoAnticipation.NodHz(0, 0f));
            Assert.True(CasinoAnticipation.NodHz(3, 0f) > CasinoAnticipation.NodHz(0, 0f));
            Assert.True(CasinoAnticipation.NodHz(0, 20f) > CasinoAnticipation.NodHz(0, 0f));
            Assert.Equal(2f, CasinoAnticipation.NodHz(100, 100f));
            Assert.Equal(1f, CasinoAnticipation.NodHz(-4, -1f));
        }

        [Fact]
        public void NodIsZeroAtTheStartDeepestAfterTheDownPartAndBackUp()
        {
            Assert.Equal(0f, CasinoAnticipation.Nod(0f), 3);
            Assert.Equal(1f, CasinoAnticipation.Nod(0.35f), 3);
            Assert.Equal(0f, CasinoAnticipation.Nod(1f), 3);
            Assert.Equal(CasinoAnticipation.Nod(0.2f), CasinoAnticipation.Nod(5.2f), 3);
            Assert.InRange(CasinoAnticipation.Nod(-0.3f), 0f, 1f);
        }

        [Fact]
        public void SquashIsAboutFifteenPercentAndDeeperWhenFaster()
        {
            float shallow = CasinoAnticipation.Depth(1f), deep = CasinoAnticipation.Depth(2f);
            Assert.Equal(0.85f, CasinoAnticipation.HeightScale(1f, shallow), 3);
            Assert.True(deep > shallow);
            Assert.Equal(1f, CasinoAnticipation.HeightScale(0f, deep));
        }

        [Fact]
        public void TiltIsTenToFifteenDegreesAtTheBottomOfTheNod()
        {
            Assert.Equal(10f, CasinoAnticipation.Tilt(1f, CasinoAnticipation.Depth(1f)), 3);
            Assert.Equal(15f, CasinoAnticipation.Tilt(1f, CasinoAnticipation.Depth(2f)), 3);
            Assert.Equal(0f, CasinoAnticipation.Tilt(0f, CasinoAnticipation.Depth(2f)));
        }

        [Fact]
        public void LeanIsMoreThanTheOldSlide()
            => Assert.True(CasinoAnticipation.LeanMeters > 0.15f && CasinoAnticipation.TiltDegrees > 0f);
    }
}
