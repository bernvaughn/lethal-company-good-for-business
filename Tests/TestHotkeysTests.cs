using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TestHotkeysTests
    {
        [Theory]
        [InlineData(0, false, true)]
        [InlineData(0, true, true)]
        [InlineData(1, false, true)]
        [InlineData(1, true, false)]
        [InlineData(3, true, false)]
        public void ShowsOwnHatchTip_Cases(int hatched, bool tipShown, bool expected)
            => Assert.Equal(expected, TestHotkeys.ShowsOwnHatchTip(hatched, tipShown));

        [Theory]
        [InlineData(2, 3, new[] { 1, 3 })]
        [InlineData(-1, 3, new[] { 3 })]
        [InlineData(9, 3, new[] { 3 })]
        [InlineData(0, 3, new[] { 3 })]
        [InlineData(3, 3, new[] { 2, 3 })]
        public void AllKindsStages_Cases(int limit, int max, int[] expected)
            => Assert.Equal(expected, TestHotkeys.AllKindsStages(limit, max));

        [Fact]
        public void AllKindsMessage_Default()
        {
            int kinds = SlimeKindTable.All.Count;
            int max = SizeStages.MaxStage(SizeStages.ParseCosts(SizeStages.DefaultCosts));
            var stages = TestHotkeys.AllKindsStages(SizeStages.DefaultDoorLimit, max);
            Assert.Equal("Test hotkey: spawned 24 slimes (12 kinds, grown and too big).",
                TestHotkeys.AllKindsMessage(kinds * stages.Length, kinds, true, true));
        }

        [Fact] public void AllKindsMessage_Singular() => Assert.Equal("Test hotkey: spawned 1 slime (1 kind, too big only).", TestHotkeys.AllKindsMessage(1, 1, false, true));
        [Fact] public void AllKindsMessage_GrownOnly() => Assert.Equal("Test hotkey: spawned 12 slimes (12 kinds, grown only).", TestHotkeys.AllKindsMessage(12, 12, true, false));

        [Theory]
        [InlineData(SlimeType.Medic, 0.934f, "Test hotkey: spawned a Medic baby slime (size factor 0.93).")]
        [InlineData(SlimeType.Equipment, 1f, "Test hotkey: spawned an Equipment baby slime (size factor 1.00).")]
        [InlineData(SlimeType.BeeLover, 1.1f, "Test hotkey: spawned a Bee Lover baby slime (size factor 1.10).")]
        public void SpawnMessage_Text(SlimeType kind, float factor, string expected)
            => Assert.Equal(expected, TestHotkeys.SpawnMessage(kind, factor));

        [Fact] public void NoKindMessage_Text() => Assert.Equal("Test hotkey: no slime kind is on.", TestHotkeys.NoKindMessage);

        [Fact] public void CanAct_AllClear() => Assert.True(TestHotkeys.CanAct(true, false, false, false));
        [Fact] public void CanAct_FlagOff() => Assert.False(TestHotkeys.CanAct(false, false, false, false));
        [Fact] public void CanAct_Typing() => Assert.False(TestHotkeys.CanAct(true, true, false, false));
        [Fact] public void CanAct_Terminal() => Assert.False(TestHotkeys.CanAct(true, false, true, false));
        [Fact] public void CanAct_Menu() => Assert.False(TestHotkeys.CanAct(true, false, false, true));

        [Fact] public void ShouldGrow_Baby() => Assert.True(TestHotkeys.SkipReason(true, SlimeType.Equipment, false) == TestHotkeys.GrowSkip.None);
        [Fact] public void ShouldGrow_Grown() => Assert.False(TestHotkeys.SkipReason(true, SlimeType.BeeLover, true) == TestHotkeys.GrowSkip.None);
        [Fact] public void ShouldGrow_KindNone() => Assert.False(TestHotkeys.SkipReason(true, SlimeType.None, false) == TestHotkeys.GrowSkip.None);
        [Fact] public void ShouldGrow_NotSpawned() => Assert.False(TestHotkeys.SkipReason(false, SlimeType.Equipment, false) == TestHotkeys.GrowSkip.None);

        [Theory]
        [InlineData(true, SlimeType.Equipment, false, TestHotkeys.GrowSkip.None)]
        [InlineData(true, SlimeType.Equipment, true, TestHotkeys.GrowSkip.AlreadyGrown)]
        [InlineData(true, SlimeType.None, false, TestHotkeys.GrowSkip.KindNone)]
        [InlineData(true, SlimeType.None, true, TestHotkeys.GrowSkip.KindNone)]
        [InlineData(false, SlimeType.Equipment, false, TestHotkeys.GrowSkip.NotSpawned)]
        [InlineData(false, SlimeType.None, true, TestHotkeys.GrowSkip.NotSpawned)]
        public void SkipReason_Order(bool spawned, SlimeType kind, bool grown, TestHotkeys.GrowSkip expected)
            => Assert.Equal(expected, TestHotkeys.SkipReason(spawned, kind, grown));

        [Fact] public void SkipText_Values()
        {
            Assert.Equal("not spawned", TestHotkeys.SkipText(TestHotkeys.GrowSkip.NotSpawned));
            Assert.Equal("kind none", TestHotkeys.SkipText(TestHotkeys.GrowSkip.KindNone));
            Assert.Equal("already grown", TestHotkeys.SkipText(TestHotkeys.GrowSkip.AlreadyGrown));
        }

        [Fact] public void FoundLog_Values()
        {
            Assert.Equal("Test hotkey: found 3 slimes, grew 0.", TestHotkeys.FoundLog(3, 0));
            Assert.Equal("Test hotkey: found 1 slime, grew 1.", TestHotkeys.FoundLog(1, 1));
        }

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
