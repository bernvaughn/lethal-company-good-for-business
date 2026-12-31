using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FaultBookTests
    {
        [Fact]
        public void FirstIsTrueOnceAndRepeatsCount()
        {
            var b = new FaultBook();
            string k = FaultBook.Key("slime update", "NullReferenceException", "BusinessGooAI.Update");
            Assert.True(b.First(k));
            Assert.False(b.First(k));
            Assert.False(b.First(k));
            Assert.Equal(3, b.Count(k));
            Assert.Equal(1, b.Kinds);
        }

        [Fact]
        public void DifferentTypeOrFrameIsANewFault()
        {
            var b = new FaultBook();
            Assert.True(b.First(FaultBook.Key("s", "A", "f")));
            Assert.True(b.First(FaultBook.Key("s", "B", "f")));
            Assert.True(b.First(FaultBook.Key("s", "A", "g")));
        }

        [Fact]
        public void SummaryIsEmptyThenCompact()
        {
            var b = new FaultBook();
            Assert.Equal("", b.Summary());
            b.First("site1|T|f"); b.First("site1|T|f"); b.First("site2|T|f");
            Assert.Equal("3 (site1 x2, site2 x1)", b.Summary());
        }

        [Fact]
        public void ThreeFaultsInTenSecondsParkForThirty()
        {
            var p = new FaultPark();
            Assert.False(p.Fault(1, 0));
            Assert.False(p.Fault(1, 4));
            Assert.True(p.Fault(1, 8));
            Assert.True(p.IsParked(1, 20));
            Assert.False(p.IsParked(2, 20));
            Assert.False(p.IsParked(1, 39));
            Assert.True(p.TakeResumed(1, 39));
            Assert.False(p.TakeResumed(1, 40));
        }

        [Fact]
        public void SlowFaultsDoNotPark()
        {
            var p = new FaultPark();
            for (int i = 0; i < 10; i++) Assert.False(p.Fault(1, i * 6));
            Assert.False(p.IsParked(1, 54));
        }

        [Fact]
        public void ParkedSlimeCanBeParkedAgainAfterRetry()
        {
            var p = new FaultPark();
            p.Fault(1, 0); p.Fault(1, 1); Assert.True(p.Fault(1, 2));
            Assert.False(p.Fault(1, 3)); // still parked: ignored
            p.Fault(1, 40); p.Fault(1, 41);
            Assert.True(p.Fault(1, 42));
        }
    }
}
