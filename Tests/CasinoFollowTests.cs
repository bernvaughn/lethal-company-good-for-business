using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoFollowTests
    {
        [Fact]
        public void StallInsideRepicksAndOutsideDoesNot()
        {
            Assert.True(CasinoStall.RepickInstead(true, true));
            Assert.False(CasinoStall.RepickInstead(false, true));
            Assert.False(CasinoStall.RepickInstead(true, false));
        }
    }
}
