using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TestHotkeysTests
    {
        [Fact] public void CanAct_AllClear() => Assert.True(TestHotkeys.CanAct(true, false, false, false));
        [Fact] public void CanAct_FlagOff() => Assert.False(TestHotkeys.CanAct(false, false, false, false));
        [Fact] public void CanAct_Typing() => Assert.False(TestHotkeys.CanAct(true, true, false, false));
        [Fact] public void CanAct_Terminal() => Assert.False(TestHotkeys.CanAct(true, false, true, false));
        [Fact] public void CanAct_Menu() => Assert.False(TestHotkeys.CanAct(true, false, false, true));

        [Fact] public void ShouldGrow_Baby() => Assert.True(TestHotkeys.ShouldGrow(true, SlimeType.Equipment, false));
        [Fact] public void ShouldGrow_Grown() => Assert.False(TestHotkeys.ShouldGrow(true, SlimeType.BeeLover, true));
        [Fact] public void ShouldGrow_KindNone() => Assert.False(TestHotkeys.ShouldGrow(true, SlimeType.None, false));
        [Fact] public void ShouldGrow_NotSpawned() => Assert.False(TestHotkeys.ShouldGrow(false, SlimeType.Equipment, false));

        [Theory]
        [InlineData(0, 300, 300)]
        [InlineData(100, 300, 200)]
        [InlineData(300, 300, 0)]
        [InlineData(400, 300, 0)]
        [InlineData(0, 0, 1)]
        [InlineData(-5, 10, 10)]
        public void FeedToGrow_Values(int fed, int cost, int expected)
        {
            Assert.Equal(expected, TestHotkeys.FeedToGrow(fed, cost));
            if (cost >= 1) Assert.True(Growth.IsGrown(Growth.AddFed(fed, expected), cost));
        }

        [Fact] public void Messages()
        {
            Assert.Equal("Test hotkey: hatched 0 eggs.", TestHotkeys.HatchMessage(0));
            Assert.Equal("Test hotkey: hatched 1 egg.", TestHotkeys.HatchMessage(1));
            Assert.Equal("Test hotkey: hatched 3 eggs.", TestHotkeys.HatchMessage(3));
            Assert.Equal("Test hotkey: grew 1 slime.", TestHotkeys.GrowMessage(1));
            Assert.Equal("Test hotkey: grew 2 slimes.", TestHotkeys.GrowMessage(2));
        }

        [Fact] public void Hatch_HeldInShip() => Assert.True(SlimeShape.ShouldHatch(true, true, false, SlimeType.Equipment));
        [Fact] public void Hatch_HeldOutside() => Assert.False(SlimeShape.ShouldHatch(true, false, true, SlimeType.Equipment));
    }
}
