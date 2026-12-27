using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoMemberLogTests
    {
        [Fact]
        public void LogsOnceForAGameAndMember()
        {
            var log = new CasinoMemberLog();
            Assert.NotNull(log.Missing("Blackjack", "ShowWarningMessageClientRpc"));
            Assert.Null(log.Missing("Blackjack", "ShowWarningMessageClientRpc"));
            Assert.NotNull(log.Missing("Blackjack", "DealCardClientRpc"));
            Assert.NotNull(log.Missing("Roulette", "ShowWarningMessageClientRpc"));
        }

        [Fact]
        public void LineNamesTheGameAndTheMember()
        {
            var line = new CasinoMemberLog().Missing("Slot Machine", "gamblingPlayer");
            Assert.Contains("Slot Machine", line);
            Assert.Contains("gamblingPlayer", line);
        }

        [Fact]
        public void BrokenGameStopsReactingButOthersKeepWorking()
        {
            var log = new CasinoMemberLog();
            Assert.False(log.IsBroken("Roulette"));
            log.Missing("Roulette", "DisplayResultsClientRpc");
            Assert.True(log.IsBroken("Roulette"));
            Assert.False(log.IsBroken("Slot Machine"));
        }

        [Fact]
        public void ShouldLogIsTrueOnlyOnce()
        {
            var log = new CasinoMemberLog();
            Assert.True(log.ShouldLog("A", "b"));
            Assert.False(log.ShouldLog("A", "b"));
        }
    }
}
