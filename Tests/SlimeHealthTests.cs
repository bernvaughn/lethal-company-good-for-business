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
        [Fact] public void Fill_FollowsHealth()
        {
            Assert.Equal(1f, SlimeHealth.Fill(12f, 12));
            Assert.Equal(1f, SlimeHealth.Fill(20f, 12));
            Assert.Equal(0.5f, SlimeHealth.Fill(6f, 12));
            Assert.Equal(0f, SlimeHealth.Fill(0f, 12));
            Assert.Equal(0f, SlimeHealth.Fill(-3f, 12));
        }
        [Fact] public void Clamp_KeepsInRange()
        {
            Assert.Equal(12, SlimeHealth.Clamp(99, 12));
            Assert.Equal(0, SlimeHealth.Clamp(-1, 12));
            Assert.Equal(5, SlimeHealth.Clamp(5, 12));
        }
        [Fact] public void FeedSplit_HealsFirst()
        {
            Assert.Equal((5, 15), SlimeHealth.FeedSplit(7, 12, 20));
            Assert.Equal((3, 0), SlimeHealth.FeedSplit(9, 12, 3));
            Assert.Equal((0, 20), SlimeHealth.FeedSplit(12, 12, 20));
            Assert.Equal((0, 0), SlimeHealth.FeedSplit(5, 12, 0));
        }
        [Fact] public void FeedSplit_KeepsTheWholeValue()
        {
            for (int hp = 0; hp <= 12; hp++)
            {
                var (heal, rest) = SlimeHealth.FeedSplit(hp, 12, 9);
                Assert.Equal(9, heal + rest);
            }
        }
    }
}
