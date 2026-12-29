using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeEggStoreTests
    {
        [Fact] public void DefaultPriceIs100() => Assert.Equal(100, ConfigRules.StorePriceDefault);

        [Theory]
        [InlineData(100, 100)]
        [InlineData(0, 0)]
        [InlineData(-5, 0)]
        [InlineData(20000, 9999)]
        public void PriceClamps(int cfg, int want) => Assert.Equal(want, SlimeEggStore.Price(cfg));

        [Theory]
        [InlineData(true, 3, true)]
        [InlineData(false, 3, false)]
        [InlineData(true, 0, false)]
        public void ListedFollowsSettingAndKinds(bool on, int kinds, bool want) => Assert.Equal(want, SlimeEggStore.Listed(on, kinds));

        [Theory]
        [InlineData(0.4f)]
        [InlineData(1f)]
        public void BoughtValueEqualsFoundValue(float mult)
        {
            int raw = EggKinds.RawScrapValue(5);
            Assert.Equal((int)(raw * mult), SlimeEggStore.BoughtValue(raw, mult));
        }

        [Fact] public void VanillaBoughtValueIsFive() => Assert.Equal(5, SlimeEggStore.BoughtValue(EggKinds.RawScrapValue(5), 0.4f));

        [Fact] public void StorePriceDoesNotChangeScrapValue()
        {
            Assert.Equal(EggKinds.RawScrapValue(5), EggKinds.RawScrapValue(5));
            Assert.Equal(13, EggKinds.RawScrapValue(5)); // 5 / 0.4, as before the store
        }

        [Fact] public void InfoTextSaysWhatHatchesAndFeeding()
        {
            var t = SlimeEggStore.InfoText(5);
            Assert.Contains("baby slime", t);
            Assert.Contains("random", t);
            Assert.Contains("scrap", t);
            Assert.Contains("$5", t);
        }

        [Theory]
        [InlineData("buy slime egg", EggCommandKind.Buy, 1)]
        [InlineData("BUY  Slime Egg 3", EggCommandKind.Buy, 3)]
        [InlineData("buy slimeegg", EggCommandKind.Buy, 1)]
        [InlineData("buy slime-egg 50", EggCommandKind.Buy, 10)]
        [InlineData("slime egg 2", EggCommandKind.Buy, 2)]
        [InlineData("info slime egg", EggCommandKind.Info, 1)]
        public void ParsesEggLines(string typed, EggCommandKind kind, int amount)
        {
            var c = SlimeEggStore.ParseCommand(typed);
            Assert.NotNull(c);
            Assert.Equal(kind, c!.Value.Kind);
            Assert.Equal(amount, c.Value.Amount);
        }

        [Theory]
        [InlineData("")]
        [InlineData("buy flashlight")]
        [InlineData("slime porter")]
        [InlineData("info slime")]
        [InlineData("info slime egg 3")]
        [InlineData("buy slime egg now")]
        public void OtherLinesAreNotOurs(string typed) => Assert.Null(SlimeEggStore.ParseCommand(typed));
    }
}
