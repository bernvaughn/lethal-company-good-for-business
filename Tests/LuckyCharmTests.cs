using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LuckyCharmTests
    {
        private static CharmInput Ok(bool on = true, bool grown = true, bool tooBig = false, bool alive = true, bool held = false,
            bool inside = true, bool spot = true, bool player = true, bool playerInside = true, float meters = 3f)
            => new CharmInput(on, grown, tooBig, alive, held, inside, spot, player, playerInside, meters);

        [Fact]
        public void ACharmingSlimeCharms() => Assert.True(LuckyCharm.Charms(Ok()));

        [Fact]
        public void TheWatchGateNeedsEveryPart()
        {
            Assert.False(LuckyCharm.Charms(Ok(on: false)));
            Assert.False(LuckyCharm.Charms(Ok(grown: false)));
            Assert.False(LuckyCharm.Charms(Ok(tooBig: true)));
            Assert.False(LuckyCharm.Charms(Ok(alive: false)));
            Assert.False(LuckyCharm.Charms(Ok(held: true)));
            Assert.False(LuckyCharm.Charms(Ok(inside: false)));
            Assert.False(LuckyCharm.Charms(Ok(spot: false)));
            Assert.False(LuckyCharm.Charms(Ok(player: false)));
            Assert.False(LuckyCharm.Charms(Ok(playerInside: false)));
            Assert.False(LuckyCharm.Charms(Ok(meters: LuckyCharm.PlayerMeters + 0.1f)));
            Assert.True(LuckyCharm.Charms(Ok(meters: LuckyCharm.PlayerMeters)));
        }

        [Fact]
        public void BiggerStagesGiveMore()
        {
            Assert.Equal(0.12f, LuckyCharm.Share(0), 4);
            Assert.Equal(0.16f, LuckyCharm.Share(1), 4);
            Assert.True(LuckyCharm.Share(1) > LuckyCharm.Share(0));
        }

        [Fact]
        public void ShareHasALimitAndIgnoresNegativeStages()
        {
            Assert.Equal(LuckyCharm.MaxShare, LuckyCharm.Share(50));
            Assert.Equal(LuckyCharm.Share(0), LuckyCharm.Share(-3));
        }

        [Fact]
        public void TwoSlimesAddWithDiminishingReturns()
        {
            float one = LuckyCharm.Total(new[] { 0.16f }, 1f);
            float two = LuckyCharm.Total(new[] { 0.16f, 0.16f }, 1f);
            float three = LuckyCharm.Total(new[] { 0.16f, 0.16f, 0.16f }, 1f);
            Assert.Equal(0.24f, two, 4);
            Assert.True(two > one && two < one * 2f);
            Assert.True(three - two < two - one);
        }

        [Fact]
        public void OrderOfSharesDoesNotMatter()
            => Assert.Equal(LuckyCharm.Total(new[] { 0.2f, 0.1f }, 1f), LuckyCharm.Total(new[] { 0.1f, 0.2f }, 1f), 6);

        [Fact]
        public void ManySlimesStayBelowTwiceTheBiggest()
            => Assert.True(LuckyCharm.Total(Enumerable.Repeat(0.24f, 40), 1f) < 0.48f);

        [Fact]
        public void StrengthScalesAndZeroTurnsItOff()
        {
            Assert.Equal(0f, LuckyCharm.Total(new[] { 0.16f }, 0f));
            Assert.Equal(0.32f, LuckyCharm.Total(new[] { 0.16f }, 2f), 4);
            Assert.Equal(0f, LuckyCharm.Total(new float[0], 1f));
        }

        [Fact]
        public void TheLevelIsNeverAboveTheCap()
        {
            Assert.Equal(LuckyCharm.Cap, LuckyCharm.Total(new[] { 5f }, 2f));
            Assert.Equal(1.0f, LuckyCharm.Cap);
            Assert.Equal(0f, LuckyCharm.Total(new[] { 0.2f }, float.NaN));
        }

        [Fact]
        public void StepClimbsSlowlyAndStopsAtTheLevel()
        {
            float luck = 0f;
            luck = LuckyCharm.Step(luck, 0.16f, 1f);
            Assert.Equal(LuckyCharm.RatePerSecond, luck, 5);
            for (int i = 0; i < 1000; i++) luck = LuckyCharm.Step(luck, 0.16f, 0.1f);
            Assert.Equal(0.16f, luck, 5);
        }

        [Fact]
        public void StepNeverLowersLuck()
        {
            Assert.Equal(0.6f, LuckyCharm.Step(0.6f, 0.16f, 1f));
            Assert.Equal(0.16f, LuckyCharm.Step(0.16f, 0.16f, 1f));
        }

        [Fact]
        public void PipePlusSlimeNeverPassesTheCap()
        {
            Assert.Equal(1f, LuckyCharm.Step(1f, 1f, 5f));
            Assert.Equal(0.99f, LuckyCharm.Step(0.99f, 0.5f, 5f));
            Assert.True(LuckyCharm.Step(0.999f, 5f, 10f) <= LuckyCharm.Cap);
        }

        [Fact]
        public void StepIgnoresBadTime()
        {
            Assert.Equal(0.1f, LuckyCharm.Step(0.1f, 0.5f, 0f));
            Assert.Equal(0.1f, LuckyCharm.Step(0.1f, 0.5f, -1f));
        }

        [Fact]
        public void TheRaiseBeatsTheCasinoFade()
        {
            const float casinoFadePerSecond = 0.0025f;
            Assert.True(LuckyCharm.RatePerSecond > casinoFadePerSecond);
            Assert.True(LuckyCharm.RatePerSecond < 0.02f); // slower than the pipe
        }

        [Fact]
        public void TickIsNotNeededWithNoCasinoAndNoCharm()
        {
            Assert.False(LuckyCharm.TickNeeded(false, false));
            Assert.True(LuckyCharm.TickNeeded(true, false));
            Assert.True(LuckyCharm.TickNeeded(false, true));
        }
    }
}
