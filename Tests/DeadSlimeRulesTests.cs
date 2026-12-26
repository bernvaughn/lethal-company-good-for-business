using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DeadSlimeRulesTests
    {
        [Theory]
        [InlineData(100, 0.8f, 80)]
        [InlineData(99, 0.8f, 79)]
        [InlineData(100, 0.7f, 70)]
        [InlineData(100, 0f, 0)]
        [InlineData(100, 5f, 100)]
        [InlineData(100, -1f, 0)]
        [InlineData(1, 0.5f, 0)]
        [InlineData(0, 0.8f, 0)]
        [InlineData(-4, 0.8f, 0)]
        public void ValueRule(int fed, float share, int expected)
        {
            Assert.Equal(expected, DeadSlimeRules.Value(fed, share));
        }

        [Fact]
        public void BabyNeverLeavesAnItem()
        {
            Assert.False(DeadSlimeRules.LeavesItem(false, 50));
            Assert.False(DeadSlimeRules.LeavesItem(true, 0));
            Assert.True(DeadSlimeRules.LeavesItem(true, 1));
        }

        [Fact]
        public void LifetimeFromSave()
        {
            Assert.Equal(40, DeadSlimeRules.LifetimeFromSave(0, 40));
            Assert.Equal(90, DeadSlimeRules.LifetimeFromSave(90, 40));
            Assert.Equal(0, DeadSlimeRules.LifetimeFromSave(-3, -2));
        }

        [Fact]
        public void AddSaturatesAndIgnoresNegative()
        {
            Assert.Equal(int.MaxValue, DeadSlimeRules.Add(int.MaxValue - 1, 50));
            Assert.Equal(10, DeadSlimeRules.Add(10, -5));
            Assert.Equal(15, DeadSlimeRules.Add(10, 5));
        }
    }
}
