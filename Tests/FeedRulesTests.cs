using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FeedRulesTests
    {
        private static FeedVerdict Check(bool grown = false, bool egg = false, bool body = false,
            string name = "Gold bar", bool allowHive = false, bool never = false)
            => FeedRules.Check(grown, egg, body, name, allowHive, never);

        [Fact] public void AnyItem_Ok() => Assert.Equal(FeedVerdict.Ok, Check());
        [Fact] public void Egg() => Assert.Equal(FeedVerdict.Egg, Check(egg: true));
        [Fact] public void Body() => Assert.Equal(FeedVerdict.Body, Check(body: true));
        [Fact] public void BeehiveOff() => Assert.Equal(FeedVerdict.SlimedBeehive, Check(name: FeedRules.SlimedBeehiveName));
        [Fact] public void BeehiveOn() => Assert.Equal(FeedVerdict.Ok, Check(name: FeedRules.SlimedBeehiveName, allowHive: true));
        [Fact] public void NeverEat_Refused() => Assert.Equal(FeedVerdict.NeverEat, Check(name: "Apparatus", never: true));
        [Fact] public void StoreTool_Refused() => Assert.Equal(FeedVerdict.StoreTool, FeedRules.Check(false, false, false, "Flashlight", false, false, true));
        [Fact] public void StoreTool_Grown_StillFull() => Assert.Equal(FeedVerdict.AlreadyGrown, FeedRules.Check(true, false, false, "Flashlight", false, false, true));
        [Fact] public void StoreTool_Tip() => Assert.Equal("Slime won't eat this", FeedRules.TipFor(FeedVerdict.StoreTool, 0, false, 1));
        [Fact] public void WorthlessScrap_StillEaten() => Assert.Equal("Eat worthless item: Hold [E]", FeedRules.TipFor(FeedVerdict.Ok, 0, false, 1));
        [Theory]
        [InlineData(false, false, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, true, false)]
        public void IsStoreTool(bool scrap, bool key, bool expected) => Assert.Equal(expected, FeedRules.IsStoreTool(scrap, key));
        [Fact] public void Grown_CannotFeed() => Assert.Equal(FeedVerdict.AlreadyGrown, Check(grown: true));

        [Fact] public void FeedValue()
        {
            Assert.Equal(50, FeedRules.FeedValue(true, 50, false));
            Assert.Equal(0, FeedRules.FeedValue(false, 50, false));
            Assert.Equal(0, FeedRules.FeedValue(true, 50, true));
            Assert.Equal(0, FeedRules.FeedValue(true, 0, false));
            Assert.Equal(0, FeedRules.FeedValue(true, -5, false));
        }
        [Fact] public void WorthlessFood_StaysZero() => Assert.Equal(0, FoodRules.FedAmount(FeedRules.FeedValue(false, 0, false), true, 2));

        [Fact] public void Tips_HealWhenHurt()
        {
            Assert.Equal("Heal: [E]", FeedRules.TipFor(FeedVerdict.Ok, 50, false, 2, false, true));
            Assert.Equal("Heal (food x2): [E]", FeedRules.TipFor(FeedVerdict.Ok, 50, true, 2, false, true));
        }

        [Fact] public void Tips_WarnWhenTooBigNext()
        {
            Assert.Equal("Feed: [E] - it will be too big for the ship", FeedRules.TipFor(FeedVerdict.Ok, 50, false, 2, true));
            Assert.Equal("Feed (food x2): [E] - it will be too big for the ship", FeedRules.TipFor(FeedVerdict.Ok, 50, true, 2, true));
            Assert.Equal("Eat worthless item: Hold [E]", FeedRules.TipFor(FeedVerdict.Ok, 0, false, 2, true));
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok, 50, false, 2, false));
        }

        [Fact] public void Tips()
        {
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok, 50, false, 2));
            Assert.Equal("Feed: [E]", FeedRules.TipFor(FeedVerdict.Ok, 50, true, 1));
            Assert.Equal("Feed (food x2): [E]", FeedRules.TipFor(FeedVerdict.Ok, 50, true, 2));
            Assert.Equal("Eat worthless item: Hold [E]", FeedRules.TipFor(FeedVerdict.Ok, 0, false, 2));
            Assert.Equal("Eat worthless item: Hold [E]", FeedRules.TipFor(FeedVerdict.Ok, 0, true, 2));
            Assert.Equal("Hold an item to feed", FeedRules.TipFor(FeedVerdict.NothingHeld, 0, false, 1));
            Assert.Equal("Slime won't eat this", FeedRules.TipFor(FeedVerdict.Egg, 10, false, 1));
            Assert.Equal("Slime won't eat this", FeedRules.TipFor(FeedVerdict.NeverEat, 10, false, 1));
            Assert.Equal("Fully grown", FeedRules.TipFor(FeedVerdict.AlreadyGrown, 10, false, 1));
        }
        [Fact] public void FedNote()
        {
            Assert.Equal(" (no value)", FeedRules.FedNote(0, false, 2));
            Assert.Equal(" (food x2)", FeedRules.FedNote(40, true, 2));
            Assert.Equal("", FeedRules.FedNote(20, false, 2));
        }
        [Fact] public void DeadThumperBody_IsScrap_FeedsAtScrapValue()
        {
            // A Sell Bodies body is a PhysicsProp scrap item, not a RagdollGrabbableObject. Found by code reading, not a play test.
            Assert.Equal(FeedVerdict.Ok, FeedRules.Check(false, false, false, "Dead Thumper", false, false, FeedRules.IsStoreTool(true, false)));
            Assert.Equal(140, FeedRules.FeedValue(true, 140, false));
        }

        [Fact] public void TriggerOn_WithClinger()
        {
            Assert.True(FeedRules.TriggerOn(false, false, false, false, false, true));
            Assert.False(FeedRules.TriggerOn(false, false, true, false, false, true));
            Assert.False(FeedRules.TriggerOn(false, false, false, true, false, true));
        }

        [Fact] public void TriggerOnRule()
        {
            Assert.True(FeedRules.TriggerOn(true, false, false, false));
            Assert.False(FeedRules.TriggerOn(false, false, false, false));
            Assert.True(FeedRules.TriggerOn(false, true, false, false));
            Assert.False(FeedRules.TriggerOn(true, true, true, false));
            Assert.False(FeedRules.TriggerOn(true, true, false, true));
            Assert.False(FeedRules.TriggerOn(true, true, false, false, true));
        }
    
        [Theory]
        [InlineData(true, FeedVerdict.Ok, 0, true)]
        [InlineData(true, FeedVerdict.Ok, 5, false)]
        [InlineData(true, FeedVerdict.Egg, 0, false)]
        [InlineData(false, FeedVerdict.Ok, 0, false)]
        public void NeedsHold(bool held, FeedVerdict v, int value, bool expected) => Assert.Equal(expected, FeedRules.NeedsHold(held, v, value));

        [Fact] public void WithHold_ChangesTail()
        {
            Assert.Equal("Cook: Hold [E]", FeedRules.WithHold("Cook: [E]", true));
            Assert.Equal("Cook: [E]", FeedRules.WithHold("Cook: [E]", false));
            Assert.Equal("Fully grown", FeedRules.WithHold("Fully grown", true));
            Assert.Equal("Feed: [E] - it will be too big for the ship", FeedRules.WithHold("Feed: [E] - it will be too big for the ship", true));
        }
}
}
