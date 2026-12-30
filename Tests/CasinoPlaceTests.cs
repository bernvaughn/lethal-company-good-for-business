using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoPlaceTests
    {
        private static readonly (float, float, float) Player = (5f, -1.6f, 20f);

        [Fact]
        public void OriginFallsBackToPlayer()
        {
            var r = CasinoPlace.Pick((0f, 0f, 0f), null, Player);
            Assert.Equal(CasinoPlaceSource.Player, r.Source);
            Assert.Equal(Player, r.Pos);
        }

        [Fact]
        public void ContainerOriginFallsBackToPlayer()
        {
            var r = CasinoPlace.Pick((100f, 2f, 100f), (100f, 2f, 100.1f), Player);
            Assert.Equal(CasinoPlaceSource.Player, r.Source);
        }

        [Fact]
        public void RealMachineBeatsPlayer()
        {
            var r = CasinoPlace.Pick((-20.9f, -2.5f, 11.3f), null, Player);
            Assert.Equal(CasinoPlaceSource.Machine, r.Source);
            Assert.Equal((-20.9f, -2.5f, 11.3f), r.Pos);
        }

        [Fact]
        public void NothingUsableGivesNone()
        {
            Assert.Equal(CasinoPlaceSource.None, CasinoPlace.Pick(null, null, null).Source);
            Assert.Equal(CasinoPlaceSource.None, CasinoPlace.Pick((0f, 0f, 0f), null, (0f, 0f, 0f)).Source);
        }

        [Fact]
        public void NaNIsNotUsable() => Assert.False(CasinoPlace.Usable((float.NaN, 1f, 5f)));

        [Fact]
        public void SpotsKeepsGamesWithAPositionAndNamesTheRest()
        {
            var games = new List<(string, (float, float, float)?)> { ("A", (10f, 0f, 10f)), ("B", null), ("C", (-8f, 1f, 3f)) };
            var kept = CasinoPlace.Spots(games, null, out var dropped);
            Assert.Equal(new[] { 0, 2 }, kept);
            Assert.Equal(new[] { "B" }, dropped);
        }

        [Fact]
        public void DeathRouletteWinAndLossReactAtARealPosition()
        {
            Assert.Equal(CasinoReact.BigWin, CasinoReaction.ForResult(50, 150, false));
            var loss = CasinoReaction.ForResult(150, 0, false);
            Assert.Equal(CasinoReact.BigLoss, loss);
            Assert.True(CasinoReaction.IsLoss(loss));
        }
    }
}
