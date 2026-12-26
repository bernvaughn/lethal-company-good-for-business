using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BananaRulesTests
    {
        [Theory]
        [InlineData(0, 1)]
        [InlineData(1, 2)]
        [InlineData(2, 3)]
        [InlineData(3, 4)]
        [InlineData(9, 4)]
        public void DefaultCountsPerStage(int stage, int want)
            => Assert.Equal(want, BananaRules.BananasFor(BananaRules.DefaultBananasPerStage, stage));

        [Fact]
        public void ShortListUsesDefaultForMissingStages()
        {
            Assert.Equal(7, BananaRules.BananasFor("7", 0));
            Assert.Equal(3, BananaRules.BananasFor("7", 2));
        }

        [Fact]
        public void BadTextGivesDefaultsAndBigValuesAreDropped()
        {
            Assert.Equal(2, BananaRules.BananasFor("x,y", 1));
            Assert.Equal(2, BananaRules.BananasFor("99,2", 1)); // 99 is out of range, so the list is "2"
            Assert.Equal(0, BananaRules.BananasFor("0,0,0,0", 3));
        }

        [Fact]
        public void PickGivenTakesNearestUncalmGorillaWithinThreeMetres()
        {
            var list = new[] { new GorillaNear(1, 2.5f, false), new GorillaNear(2, 1f, true), new GorillaNear(3, 2f, false) };
            Assert.Equal(2, BananaRules.PickGiven(list));
        }

        [Fact]
        public void PickGivenIgnoresFarGorillas()
        {
            Assert.Equal(-1, BananaRules.PickGiven(new[] { new GorillaNear(1, 3.1f, false) }));
            Assert.Equal(0, BananaRules.PickGiven(new[] { new GorillaNear(1, 3f, false) }));
            Assert.Equal(-1, BananaRules.PickGiven(new GorillaNear[0]));
        }

        [Fact]
        public void PeaceRange()
        {
            Assert.True(BananaRules.InPeace(30f, 30f));
            Assert.False(BananaRules.InPeace(30.1f, 30f));
            Assert.False(BananaRules.InPeace(1f, 0f));
        }

        [Fact]
        public void BananaCalmLastsTheSetTime()
        {
            var t = new CalmTimers();
            Assert.True(t.CalmByBanana(5, 10f, 90f));
            Assert.True(t.IsCalm(5, 99.9f));
            Assert.False(t.IsCalm(5, 100f));
            Assert.Equal(40f, t.BananaLeft(5, 60f), 3);
        }

        [Fact]
        public void SecondBananaRefreshesTheTimer()
        {
            var t = new CalmTimers();
            t.CalmByBanana(5, 0f, 90f);
            t.CalmByBanana(5, 80f, 90f);
            Assert.True(t.IsCalm(5, 150f));
            Assert.False(t.IsCalm(5, 170f));
        }

        [Fact]
        public void AuraHoldsOnlyWhileRefreshed()
        {
            var t = new CalmTimers();
            Assert.True(t.RefreshAura(7, 0f));
            Assert.True(t.IsCalm(7, 1.9f));
            Assert.False(t.IsCalm(7, 2.1f));
            Assert.False(t.IsCalmByBanana(7, 1f));
        }

        [Fact]
        public void HitEndsBananaCalmAndBlocksAuraForTheBlockTime()
        {
            var t = new CalmTimers();
            t.CalmByBanana(5, 0f, 90f);
            t.RefreshAura(5, 0f);
            t.Hit(5, 10f, 90f);
            Assert.False(t.IsCalm(5, 10.1f));
            Assert.False(t.RefreshAura(5, 50f));
            Assert.False(t.IsCalm(5, 50f));
            Assert.True(t.RefreshAura(5, 100f));
            Assert.True(t.IsCalm(5, 100.5f));
        }

        [Fact]
        public void ExpireDropsFinishedEntries()
        {
            var t = new CalmTimers();
            t.CalmByBanana(1, 0f, 5f);
            t.Hit(2, 0f, 5f);
            t.Expire(10f);
            Assert.False(t.IsBlocked(2, 1f));
            Assert.False(t.IsCalm(1, 1f));
        }

        [Fact]
        public void ZeroSecondsDoesNotCalm()
            => Assert.False(new CalmTimers().CalmByBanana(1, 0f, 0f));
    }
}
