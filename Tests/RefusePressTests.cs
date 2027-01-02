using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class RefusePressTests
    {
        [Theory]
        [InlineData(FeedVerdict.Egg)]
        [InlineData(FeedVerdict.Body)]
        [InlineData(FeedVerdict.NeverEat)]
        [InlineData(FeedVerdict.StoreTool)]
        [InlineData(FeedVerdict.SlimedBeehive)]
        [InlineData(FeedVerdict.AlreadyGrown)]
        [InlineData(FeedVerdict.TooSmall)]
        public void RefusedItemShakesWhenTheTriggerIsNotInteractable(FeedVerdict v)
            => Assert.Equal(RefuseIgnore.None, RefusePress.Decide(true, false, v, false, false, false));

        [Fact]
        public void BabyInHandNeverShakes()
            => Assert.Equal(RefuseIgnore.BabyInHand, RefusePress.Decide(true, false, FeedVerdict.Egg, true, false, false));

        [Fact]
        public void IgnoredPressesGiveTheirReason()
        {
            Assert.Equal(RefuseIgnore.NotRefused, RefusePress.Decide(true, false, FeedVerdict.Ok, false, false, false));
            Assert.Equal(RefuseIgnore.NothingHeld, RefusePress.Decide(true, false, FeedVerdict.NothingHeld, false, false, false, false));
            Assert.Equal(RefuseIgnore.Interactable, RefusePress.Decide(true, true, FeedVerdict.Egg, false, false, false));
            Assert.Equal(RefuseIgnore.OtherPrompt, RefusePress.Decide(true, false, FeedVerdict.Egg, false, true, false));
            Assert.Equal(RefuseIgnore.EatingOff, RefusePress.Decide(false, false, FeedVerdict.Egg, false, false, false));
            Assert.Equal(RefuseIgnore.Cooldown, RefusePress.Decide(true, false, FeedVerdict.Egg, false, false, true));
        }

        [Fact]
        public void LogLinesNameTheParts()
        {
            Assert.Contains("TooBig", RefusePress.ShownLine("Scout", SlimeForm.TooBig, "Egg", FeedVerdict.Egg));
            Assert.Contains("Cooldown", RefusePress.IgnoredLine("Scout", SlimeForm.Baby, "Egg", RefuseIgnore.Cooldown));
        }
    }
}
