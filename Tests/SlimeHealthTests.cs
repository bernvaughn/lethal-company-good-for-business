using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeHealthTests
    {
        [Fact] public void Default_Parses() => Assert.Equal(new[] { 4, 6, 9, 12 }, SlimeHealth.Default);
        [Fact] public void BadEntries_AreSkipped() => Assert.Equal(new[] { 3, 7 }, SlimeHealth.Parse("3, x, 0, -2, 7"));
        [Theory]
        [InlineData("")]
        [InlineData("a,b")]
        [InlineData("0,-1")]
        [InlineData(null)]
        public void AllBad_FallsBackToDefault(string? text) => Assert.Equal(SlimeHealth.Default, SlimeHealth.Parse(text));
        [Fact] public void Stage_ClampsLowAndHigh()
        {
            var t = SlimeHealth.Default;
            Assert.Equal(4, SlimeHealth.ForStage(t, -3));
            Assert.Equal(6, SlimeHealth.ForStage(t, 1));
            Assert.Equal(12, SlimeHealth.ForStage(t, 99));
        }
        [Fact] public void Default_NeverShrinksWithStage()
        {
            var t = SlimeHealth.Default;
            for (int i = 1; i < t.Length; i++) Assert.True(SlimeHealth.ForStage(t, i) >= SlimeHealth.ForStage(t, i - 1));
        }
        [Fact] public void IsValid_RejectsBad()
        {
            Assert.True(SlimeHealth.IsValid("4,6"));
            Assert.False(SlimeHealth.IsValid("4,x"));
            Assert.False(SlimeHealth.IsValid("0"));
        }
    }
}
