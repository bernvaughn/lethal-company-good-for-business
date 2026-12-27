using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoReactionTests
    {
        [Theory]
        [InlineData(100, 150, CasinoReact.SmallWin)]
        [InlineData(100, 299, CasinoReact.SmallWin)]
        [InlineData(100, 300, CasinoReact.BigWin)]
        [InlineData(100, 999, CasinoReact.BigWin)]
        [InlineData(100, 1000, CasinoReact.Jackpot)]
        [InlineData(10, 20, CasinoReact.SmallWin)]
        public void WinSizeFollowsPayoutOverBet(int bet, int payout, CasinoReact expected)
            => Assert.Equal(expected, CasinoReaction.ForResult(bet, payout, false));

        [Fact]
        public void JackpotFlagWinsEvenForASmallRatio()
            => Assert.Equal(CasinoReact.Jackpot, CasinoReaction.ForResult(100, 150, true));

        [Fact]
        public void JackpotFlagWithoutPayoutIsNotAJackpot()
            => Assert.Equal(CasinoReact.BigLoss, CasinoReaction.ForResult(100, 0, true));

        [Theory]
        [InlineData(50, 0, CasinoReact.Loss)]
        [InlineData(50, 20, CasinoReact.Loss)]
        [InlineData(100, 0, CasinoReact.BigLoss)]
        [InlineData(300, 150, CasinoReact.BigLoss)]
        [InlineData(300, 250, CasinoReact.Loss)]
        public void LossAndBigLoss(int bet, int payout, CasinoReact expected)
            => Assert.Equal(expected, CasinoReaction.ForResult(bet, payout, false));

        [Fact]
        public void TieGivesNothing() => Assert.Equal(CasinoReact.None, CasinoReaction.ForResult(40, 40, false));

        [Theory]
        [InlineData(0, 0, CasinoReact.None)]
        [InlineData(0, 30, CasinoReact.SmallWin)]
        [InlineData(-1, 100, CasinoReact.BigWin)]
        [InlineData(0, 500, CasinoReact.Jackpot)]
        public void UnknownBetSizesTheWinByPayout(int bet, int payout, CasinoReact expected)
            => Assert.Equal(expected, CasinoReaction.ForResult(bet, payout, false));

        [Theory]
        [InlineData(CasinoEventKind.Start)]
        [InlineData(CasinoEventKind.Running)]
        public void RunningGameIsWatched(CasinoEventKind kind)
            => Assert.Equal(CasinoReact.Watch, CasinoReaction.Decide(new CasinoGameEvent { Kind = kind, Bet = 10, Payout = 99 }));

        [Fact]
        public void EndGivesNothing() => Assert.Equal(CasinoReact.None, CasinoReaction.Decide(new CasinoGameEvent { Kind = CasinoEventKind.End }));

        [Fact]
        public void ResultUsesBetPayoutAndFlag()
        {
            var e = new CasinoGameEvent { Kind = CasinoEventKind.Result, Bet = 20, Payout = 0 };
            Assert.Equal(CasinoReact.Loss, CasinoReaction.Decide(e));
            e.Payout = 70;
            Assert.Equal(CasinoReact.BigWin, CasinoReaction.Decide(e));
            e.Jackpot = true;
            Assert.Equal(CasinoReact.Jackpot, CasinoReaction.Decide(e));
        }

        [Fact]
        public void DurationsGrowWithTheReaction()
        {
            Assert.Equal(3f, CasinoReaction.Seconds(CasinoReact.Loss));
            Assert.True(CasinoReaction.Seconds(CasinoReact.BigLoss) > CasinoReaction.Seconds(CasinoReact.Loss));
            Assert.True(CasinoReaction.Seconds(CasinoReact.BigWin) > CasinoReaction.Seconds(CasinoReact.SmallWin));
            Assert.Equal(SlimeDance.Seconds, CasinoReaction.Seconds(CasinoReact.Jackpot));
            Assert.Equal(0f, CasinoReaction.Seconds(CasinoReact.None));
        }

        [Theory]
        [InlineData(0.0, 0f)]
        [InlineData(0.5, 0.2f)]
        [InlineData(1.0, 0.4f)]
        [InlineData(7.0, 0.4f)]
        [InlineData(-3.0, 0f)]
        [InlineData(double.NaN, 0f)]
        public void DelayStaysInRange(double roll, float expected) => Assert.Equal(expected, CasinoReaction.Delay(roll), 3);

        [Fact]
        public void ChimeLevelsOnlyForWins()
        {
            Assert.Equal(1, CasinoReaction.ChimeLevel(CasinoReact.SmallWin));
            Assert.Equal(2, CasinoReaction.ChimeLevel(CasinoReact.BigWin));
            Assert.Equal(3, CasinoReaction.ChimeLevel(CasinoReact.Jackpot));
            Assert.Equal(0, CasinoReaction.ChimeLevel(CasinoReact.Loss));
        }

        [Fact]
        public void ResultBeatsWatchButWatchDoesNotBeatResult()
        {
            Assert.True(CasinoReaction.Overrides(CasinoReact.Loss, CasinoReact.Watch));
            Assert.False(CasinoReaction.Overrides(CasinoReact.Watch, CasinoReact.Loss));
            Assert.True(CasinoReaction.Overrides(CasinoReact.Watch, CasinoReact.None));
            Assert.False(CasinoReaction.Overrides(CasinoReact.None, CasinoReact.None));
        }

        [Theory]
        [InlineData(5f, 5f, 10f, true)]
        [InlineData(5f, 3f, 10f, false)]
        [InlineData(5f, -1f, 10f, true)]
        [InlineData(12f, -1f, 10f, false)]
        public void OnlyTheNearestGameInRangeCounts(float dist, float nearest, float meters, bool expected)
            => Assert.Equal(expected, CasinoReaction.IsNearestGame(dist, nearest, meters));
    }
}
