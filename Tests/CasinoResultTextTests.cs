using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoResultTextTests
    {
        [Fact]
        public void ReadsWonAndLost()
            => Assert.Equal((120, 30), CasinoResultText.Parse("Won ■120\nLost ■30"));

        [Fact]
        public void MissingPartIsZero()
        {
            Assert.Equal((50, 0), CasinoResultText.Parse("Won ■50"));
            Assert.Equal((0, 70), CasinoResultText.Parse("You Lost ■70!"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Push. Nobody wins.")]
        public void NoResultIsZero(string? text)
        {
            Assert.Equal((0, 0), CasinoResultText.Parse(text));
            Assert.False(CasinoResultText.HasResult(text));
        }

        [Fact]
        public void PayoutIsBetPlusWonMinusLost()
        {
            Assert.Equal(150, CasinoResultText.Payout(100, 50, 0));
            Assert.Equal(0, CasinoResultText.Payout(100, 0, 100));
            Assert.Equal(0, CasinoResultText.Payout(10, 0, 500)); // never negative
        }

        [Fact]
        public void BigNumbersDoNotThrow() => Assert.Equal((0, 0), CasinoResultText.Parse("Won ■99999999999999999999"));
    }
}
