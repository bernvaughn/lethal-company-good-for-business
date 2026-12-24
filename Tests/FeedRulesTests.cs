using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FeedRulesTests
    {
        private static FeedVerdict Check(bool grown = false, bool scrap = true, int value = 50, bool deactivated = false,
            bool egg = false, bool body = false, string name = "Gold bar", bool allowHive = false, bool game = true)
            => FeedRules.Check(grown, scrap, value, deactivated, egg, body, name, allowHive, game);

        [Fact] public void PlainScrap_Ok() => Assert.Equal(FeedVerdict.Ok, Check());
        [Fact] public void NotScrap() => Assert.Equal(FeedVerdict.NotScrap, Check(scrap: false));
        [Fact] public void ZeroValue_NotScrap() => Assert.Equal(FeedVerdict.NotScrap, Check(value: 0));
        [Fact] public void Egg() => Assert.Equal(FeedVerdict.Egg, Check(egg: true));
        [Fact] public void Body() => Assert.Equal(FeedVerdict.Body, Check(body: true));
        [Fact] public void ForeignItem() => Assert.Equal(FeedVerdict.ForeignItem, Check(game: false));
        [Fact] public void BeehiveOff() => Assert.Equal(FeedVerdict.SlimedBeehive, Check(name: FeedRules.SlimedBeehiveName));
        [Fact] public void BeehiveOn() => Assert.Equal(FeedVerdict.Ok, Check(name: FeedRules.SlimedBeehiveName, allowHive: true));
        [Fact] public void BeehiveOn_ToggleWinsOverForeignType() => Assert.Equal(FeedVerdict.Ok, Check(name: FeedRules.SlimedBeehiveName, allowHive: true, game: false));
        [Fact] public void Grown_CannotFeed() => Assert.Equal(FeedVerdict.AlreadyGrown, Check(grown: true));
        [Fact] public void Tips()
        {
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok));
            Assert.Equal("Hold scrap to feed", FeedRules.TipFor(FeedVerdict.Egg));
            Assert.Equal("Fully grown", FeedRules.TipFor(FeedVerdict.AlreadyGrown));
        }
    }
}
