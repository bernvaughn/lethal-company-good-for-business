using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class StorageRulesTests
    {
        private static StorageInput Ok(bool cfg = true, bool mod = true, bool unit = true, bool aboard = true, bool big = false, string? refuse = null, int slot = 0, float t = 0f)
            => new StorageInput(cfg, mod, unit, aboard, big, refuse, slot, t);

        [Fact]
        public void AllGood_GoesToStorage()
        {
            Assert.Equal(StorageChoice.Storage, StorageRules.Decide(Ok(), out var r));
            Assert.Equal("", r);
        }

        [Theory]
        [InlineData(false, true, true, true, false, null, 0, 0f, "config off")]
        [InlineData(true, false, true, true, false, null, 0, 0f, "mod not installed")]
        [InlineData(true, true, false, true, false, null, 0, 0f, "no storage unit on the ship")]
        [InlineData(true, true, true, false, false, null, 0, 0f, "slime not aboard")]
        [InlineData(true, true, true, true, true, null, 0, 0f, "slime too big")]
        [InlineData(true, true, true, true, false, "blacklisted", 0, 0f, "item refused: blacklisted")]
        [InlineData(true, true, true, true, false, null, -1, 0f, "storage full")]
        [InlineData(true, true, true, true, false, null, 0, 20f, "not reached within 20 s")]
        public void Floor_WithReason(bool cfg, bool mod, bool unit, bool aboard, bool big, string? refuse, int slot, float t, string why)
        {
            Assert.Equal(StorageChoice.Floor, StorageRules.Decide(Ok(cfg, mod, unit, aboard, big, refuse, slot, t), out var r));
            Assert.Equal(why, r);
        }

        [Fact]
        public void Order_ConfigBeatsEverything()
        {
            StorageRules.Decide(Ok(cfg: false, mod: false, big: true, slot: -1), out var r);
            Assert.Equal("config off", r);
        }

        [Fact]
        public void Silent_OnlyWhenModMissingAndConfigOn()
        {
            Assert.True(StorageRules.IsSilent(Ok(mod: false)));
            Assert.False(StorageRules.IsSilent(Ok(cfg: false, mod: false)));
            Assert.False(StorageRules.IsSilent(Ok()));
        }

        private static readonly int[] None = new int[0];

        [Fact]
        public void Predict_EmptyMemory_FirstSlot()
            => Assert.Equal(0, StorageRules.PredictSlot(new[] { "INVALID", "INVALID" }, None, "a/x"));

        [Fact]
        public void Predict_StackHitWhenFull()
            => Assert.Equal(1, StorageRules.PredictSlot(new[] { "a/y", "a/x" }, None, "a/x"));

        [Fact]
        public void Predict_FullNoMatch()
            => Assert.Equal(-1, StorageRules.PredictSlot(new[] { "a/y", "a/z" }, None, "a/x"));

        [Fact]
        public void Predict_IgnoredSlotSkipped()
            => Assert.Equal(2, StorageRules.PredictSlot(new[] { "INVALID", "a/y", "INVALID" }, new[] { 0 }, "a/x"));

        [Fact]
        public void Predict_FirstFreeAfterUsed()
            => Assert.Equal(2, StorageRules.PredictSlot(new[] { "a/y", "a/z", "INVALID", "INVALID" }, None, "a/x"));

        [Fact]
        public void Predict_StackBeatsEarlierFree()
            => Assert.Equal(2, StorageRules.PredictSlot(new[] { "INVALID", "a/y", "a/x" }, None, "a/x"));

        [Fact]
        public void Refuse_Blacklist() => Assert.Equal("blacklisted", StorageRules.RefuseReason("clipboard", false, true, new List<string> { "clipboard" }));

        [Fact]
        public void Refuse_BeltBag() => Assert.Equal("belt bag", StorageRules.RefuseReason("Belt bag", false, true, new List<string>()));

        [Fact]
        public void Refuse_ScrapNotAllowed() => Assert.Equal("scrap not allowed", StorageRules.RefuseReason("Cog", true, false, new List<string>()));

        [Fact]
        public void Refuse_ScrapAllowedOrWhitelisted() => Assert.Null(StorageRules.RefuseReason("Cog", true, true, new List<string>()));

        [Fact]
        public void Refuse_NormalItem() => Assert.Null(StorageRules.RefuseReason("Flashlight", false, false, new List<string> { "clipboard" }));
    }
}
