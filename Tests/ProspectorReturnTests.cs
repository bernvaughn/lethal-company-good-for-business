using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ProspectorReturnTests
    {
        [Theory]
        [InlineData(5, 0.99)]
        [InlineData(6, 0.99)]
        [InlineData(20, 0.0)]
        public void BigSaleAlwaysReturns(int sold, double roll) => Assert.True(ProspectorReturn.ShouldReturn(sold, 5, 15, roll));

        [Fact]
        public void FourItemsAreSixtyPercent()
        {
            Assert.True(ProspectorReturn.ShouldReturn(4, 5, 15, 0.59));
            Assert.False(ProspectorReturn.ShouldReturn(4, 5, 15, 0.61));
        }

        [Fact] public void ZeroItemsNeverReturn() => Assert.False(ProspectorReturn.ShouldReturn(0, 5, 15, 0.0));
        [Fact] public void ZeroChanceNeverReturnsSmallSale() => Assert.False(ProspectorReturn.ShouldReturn(2, 5, 0, 0.0));
        [Fact] public void ChanceIsCappedAtOne() => Assert.True(ProspectorReturn.ShouldReturn(4, 5, 100, 0.999));

        [Theory]
        [InlineData(1, 1)]
        [InlineData(3, 1)]
        [InlineData(4, 1)]
        [InlineData(5, 2)]
        [InlineData(8, 2)]
        [InlineData(0, 0)]
        public void TopCountRoundsUp(int n, int want) => Assert.Equal(want, ProspectorReturn.TopCount(n, 0.25f));

        [Fact] public void TopCountIsAtLeastOneAndAtMostN() { Assert.Equal(1, ProspectorReturn.TopCount(3, 0.01f)); Assert.Equal(3, ProspectorReturn.TopCount(3, 1f)); }

        [Fact] public void PickEmptyIsMinusOne() => Assert.Equal(-1, ProspectorReturn.Pick(new int[0], 0.25f, 0.5));

        [Fact] public void OneItemIsPicked() => Assert.Equal(0, ProspectorReturn.Pick(new[] { 40 }, 0.25f, 0.9));

        [Fact]
        public void ThreeItemsPickTheTopOne()
        {
            foreach (var roll in new[] { 0.0, 0.5, 0.999 })
                Assert.Equal(1, ProspectorReturn.Pick(new[] { 10, 90, 50 }, 0.25f, roll));
        }

        [Fact]
        public void FiveItemsPickOneOfTheTopTwo()
        {
            var v = new[] { 10, 90, 50, 70, 20 };
            Assert.Equal(1, ProspectorReturn.Pick(v, 0.25f, 0.0));
            Assert.Equal(3, ProspectorReturn.Pick(v, 0.25f, 0.5));
            Assert.Equal(3, ProspectorReturn.Pick(v, 0.25f, 0.999));
        }

        [Fact]
        public void EightItemsPickOneOfTheTopTwo()
        {
            var v = new[] { 5, 80, 10, 20, 30, 70, 40, 50 };
            var seen = Enumerable.Range(0, 100).Select(i => ProspectorReturn.Pick(v, 0.25f, i / 100.0)).Distinct().OrderBy(x => x).ToArray();
            Assert.Equal(new[] { 1, 5 }, seen);
        }

        [Fact]
        public void TiesKeepIndexOrder()
        {
            var v = new[] { 50, 50, 50, 50 };
            Assert.Equal(0, ProspectorReturn.Pick(v, 0.25f, 0.9));
            Assert.Equal(1, ProspectorReturn.Pick(v, 0.5f, 0.9)); // two top items: index 0 or 1
        }

        [Fact] public void RollAboveOneStaysInRange() => Assert.InRange(ProspectorReturn.Pick(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, 0.25f, 5.0), 0, 7);

        [Fact]
        public void AllowedToday()
        {
            Assert.True(ProspectorReturn.AllowedToday(-1, 0));
            Assert.True(ProspectorReturn.AllowedToday(3, 4));
            Assert.False(ProspectorReturn.AllowedToday(4, 4));
        }
    }
}
