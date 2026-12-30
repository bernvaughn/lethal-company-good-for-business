using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoFloorTests
    {
        [Fact]
        public void LandingBelowTheFloorIsRefused() => Assert.False(CasinoFloor.Accept(-1.6f, -2.7f, true));

        [Fact]
        public void SmallStepIsAccepted() => Assert.True(CasinoFloor.Accept(-1.6f, -1.8f, true));

        [Fact]
        public void OutsideTheInteriorIsRefused() => Assert.False(CasinoFloor.Accept(-1.6f, -1.6f, false));

        [Fact]
        public void HopBackOnlyWithinTenMetres()
        {
            Assert.True(CasinoFloor.HopBack(1.2f));
            Assert.False(CasinoFloor.HopBack(32f));
        }
    }
}
