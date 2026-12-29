using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterTrapHuntTests
    {
        private static TrapFacts T(bool turret, float pile = 2f, float slime = 5f, bool given = false, bool gone = false) =>
            new TrapFacts { IsTurret = turret, PileMeters = pile, SlimeMeters = slime, GivenUp = given, Gone = gone };

        private static int Pick(params TrapFacts[] t) => PorterTrapHunt.Pick(new List<TrapFacts>(t), PorterTrapHunt.ReachMeters);

        [Fact]
        public void ReserveOnlySettlingTurretsAndHuntAlreadySettledTurrets()
        {
            var turret = T(true);
            turret.Settling = true;
            var mine = T(false);
            mine.Settling = true;
            Assert.Equal(-1, PorterTrapHunt.Pick(new[] { mine }, 10f, includeWaiting: true));
            Assert.Equal(1, PorterTrapHunt.Pick(new[] { mine, turret }, 10f, includeWaiting: true));
            turret.Settling = false;
            Assert.Equal(0, Pick(turret));
        }

        [Fact] public void Empty_None() => Assert.Equal(-1, Pick());
        [Fact] public void TurretBeforeNearerMine() => Assert.Equal(1, Pick(T(false, slime: 1f), T(true, slime: 9f)));
        [Fact] public void NearestOfTwoTurrets() => Assert.Equal(1, Pick(T(true, slime: 8f), T(true, slime: 3f)));
        [Fact] public void NearestOfTwoMines() => Assert.Equal(0, Pick(T(false, slime: 2f), T(false, slime: 3f)));
        [Fact] public void ReachLimit()
        {
            Assert.Equal(-1, Pick(T(true, pile: 10.1f)));
            Assert.Equal(0, Pick(T(true, pile: 10f)));
        }
        [Fact] public void GivenUpAndGoneSkipped() => Assert.Equal(2, Pick(T(true, given: true), T(true, gone: true), T(false)));

        [Fact]
        public void GiveUpAtFifteenSeconds()
        {
            Assert.False(PorterTrapHunt.GiveUp(10f, 24.9f));
            Assert.True(PorterTrapHunt.GiveUp(10f, 25f));
        }

        [Theory]
        [InlineData(true, true, true, true)]
        [InlineData(false, true, true, false)]
        [InlineData(true, false, true, false)]
        [InlineData(true, true, false, false)]
        [InlineData(false, false, false, false)]
        [InlineData(false, false, true, false)]
        [InlineData(false, true, false, false)]
        [InlineData(true, false, false, false)]
        public void Exempt_OnlyTooBigHuntingSameTurret(bool big, bool hunt, bool same, bool expect) =>
            Assert.Equal(expect, PorterTrapHunt.Exempt(big, hunt, same));

        [Fact]
        public void Lines()
        {
            Assert.Equal("goes to eat a trap (Turret), 4.5 m away.", PorterTrapHunt.GoLine("Turret", 4.5f));
            Assert.Equal("gave up on a trap (Landmine): not reached in 15 s, 12.0 m away; carries on with the items.", PorterTrapHunt.GiveUpLine("Landmine", 12f));
            Assert.Equal("ate the turret; 2 item(s) in its fire are free now.", PorterTrapHunt.FreedLine(2));
        }
    }
}
