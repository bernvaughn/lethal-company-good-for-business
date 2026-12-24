using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FeedRulesTests
    {
        private static FeedVerdict Check(bool grown = false, bool scrap = true, int value = 50, bool deactivated = false,
            bool egg = false, bool body = false, string name = "Gold bar", bool allowHive = false)
            => FeedRules.Check(grown, scrap, value, deactivated, egg, body, name, allowHive);

        [Fact] public void PlainScrap_Ok() => Assert.Equal(FeedVerdict.Ok, Check());
        [Fact] public void NotScrap() => Assert.Equal(FeedVerdict.NotScrap, Check(scrap: false));
        [Fact] public void ZeroValue_NotScrap() => Assert.Equal(FeedVerdict.NotScrap, Check(value: 0));
        [Fact] public void Egg() => Assert.Equal(FeedVerdict.Egg, Check(egg: true));
        [Fact] public void Body() => Assert.Equal(FeedVerdict.Body, Check(body: true));
        [Fact] public void BeehiveOff() => Assert.Equal(FeedVerdict.SlimedBeehive, Check(name: FeedRules.SlimedBeehiveName));
        [Fact] public void BeehiveOn() => Assert.Equal(FeedVerdict.Ok, Check(name: FeedRules.SlimedBeehiveName, allowHive: true));
        [Fact] public void NeverEat_Refused() => Assert.Equal(FeedVerdict.NeverEat, FeedRules.Check(false, true, 50, false, false, false, "Apparatus", true, true));
        [Fact] public void ModdedScrap_Ok() => Assert.Equal(FeedVerdict.Ok, Check(name: "Meat Pie"));
        [Fact] public void Grown_CannotFeed() => Assert.Equal(FeedVerdict.AlreadyGrown, Check(grown: true));
        [Fact] public void FoodTip()
        {
            Assert.Equal("Feed (food x2): [E]", FeedRules.TipFor(FeedVerdict.Ok, true, 2));
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok, true, 1));
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok, false, 2));
            Assert.Equal("Hold scrap to feed", FeedRules.TipFor(FeedVerdict.Egg, true, 2));
        }
        [Fact] public void Tips()
        {
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok));
            Assert.Equal("Hold scrap to feed", FeedRules.TipFor(FeedVerdict.Egg));
            Assert.Equal("Fully grown", FeedRules.TipFor(FeedVerdict.AlreadyGrown));
        }
        [Fact] public void EmptyHandsTips()
        {
            Assert.Equal("Fully grown", FeedRules.EmptyHandsTip(true));
            Assert.Equal("Hold an item to feed", FeedRules.EmptyHandsTip(false));
        }
        [Fact] public void TriggerOnRule()
        {
            Assert.True(FeedRules.TriggerOn(true, false, false, false));
            Assert.False(FeedRules.TriggerOn(false, false, false, false));
            Assert.True(FeedRules.TriggerOn(false, true, false, false));
            Assert.False(FeedRules.TriggerOn(true, true, true, false));
            Assert.False(FeedRules.TriggerOn(true, true, false, true));
        }
    }
}
