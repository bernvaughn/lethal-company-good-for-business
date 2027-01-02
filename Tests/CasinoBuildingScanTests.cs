using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoBuildingScanTests
    {
        [Fact]
        public void SteadyKey_ScansOnce_OverThreeHundredLooks()
        {
            var scan = new CasinoBuildingScan();
            long walked = 0;
            const int n = 2000; // modelled transforms in the building
            for (int i = 0; i < 300; i++) if (scan.NeedsScan(7, n)) walked += n;
            Assert.Equal(1, scan.FullScans);
            Assert.True(walked <= 2 * n);
        }

        [Fact]
        public void HierarchyChange_NewBuilding_AndReset_EachScanAgain()
        {
            var scan = new CasinoBuildingScan();
            Assert.True(scan.NeedsScan(7, 100));
            Assert.False(scan.NeedsScan(7, 100));
            Assert.True(scan.NeedsScan(7, 101));   // a child was added
            Assert.True(scan.NeedsScan(8, 101));   // a new building
            Assert.False(scan.NeedsScan(8, 101));
            scan.Reset();
            Assert.True(scan.NeedsScan(8, 101));
            Assert.Equal(4, scan.FullScans);
        }
    }
}
