using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrowthCostRulesTests
    {
        private static readonly int[] All = { 200, 200, 400 };

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData(null)]
        public void Empty_UsesAllSlimes(string? text)
        {
            Assert.Equal(100, GrowthCostRules.ResolveFirst(text, 100, out var bad));
            Assert.False(bad);
            Assert.Equal(All, GrowthCostRules.ResolveStages(text, All, out bad));
            Assert.False(bad);
        }

        [Theory]
        [InlineData("300", 300)]
        [InlineData("400", 400)]
        [InlineData(" 50 ", 50)]
        public void PerKindFirst_IsUsedAsWritten(string text, int want)
        {
            Assert.Equal(want, GrowthCostRules.ResolveFirst(text, 100, out var bad));
            Assert.False(bad);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-5")]
        [InlineData("x")]
        [InlineData("1.5")]
        public void BadFirst_FallsBack(string text)
        {
            Assert.Equal(100, GrowthCostRules.ResolveFirst(text, 100, out var bad));
            Assert.True(bad);
        }

        [Fact]
        public void PerKindStages_Win()
        {
            Assert.Equal(new[] { 300, 500, 800 }, GrowthCostRules.ResolveStages("300, 500,800", All, out var bad));
            Assert.False(bad);
        }

        [Theory]
        [InlineData("100,100")]
        [InlineData("1,2,3,4")]
        [InlineData("1,x,3")]
        [InlineData("1,0,3")]
        [InlineData("1,,3")]
        public void BadStages_FallBack(string text)
        {
            Assert.Equal(All, GrowthCostRules.ResolveStages(text, All, out var bad));
            Assert.True(bad);
        }

        [Fact]
        public void Warning_NamesSetting()
            => Assert.Contains("Medic Slime.GrowthCost", GrowthCostRules.WarningText("Medic Slime", "GrowthCost", "100", "x"));

        [Fact]
        public void Defaults_GiveTotals()
        {
            var extra = SizeStages.ParseCosts(SizeStages.DefaultCosts);
            for (int s = 0; s < 4; s++)
                Assert.Equal(new long[] { 100, 300, 500, 900 }[s], SizeStages.Threshold(s, GrowthCostRules.DefaultGrowthCost, extra));
        }
    }
}
