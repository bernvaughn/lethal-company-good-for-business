using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoFollowTests
    {
        private const float Far = 1000f;

        [Fact]
        public void KeepsThePlayerAfterAResult()
            => Assert.Equal(7UL, CasinoFollow.Pick(new[] { new CasinoPlayerState(7, Far, 3f, 10f) }, 7));

        [Fact]
        public void DropsThemAfterSixtySecondsOrBeyondFourMetres()
        {
            Assert.Null(CasinoFollow.Pick(new[] { new CasinoPlayerState(7, Far, 3f, 61f) }, 7));
            Assert.Null(CasinoFollow.Pick(new[] { new CasinoPlayerState(7, Far, 4.5f, 10f) }, 7));
        }

        [Fact]
        public void FollowsThemToANewGame()
            => Assert.Equal(7UL, CasinoFollow.Pick(new[] { new CasinoPlayerState(7, 2f, 2f, 0f) }, 7));

        [Fact]
        public void NullWhenNobodyPlays()
        {
            Assert.Null(CasinoFollow.Pick(new[] { new CasinoPlayerState(7, Far, 1f, Far) }, null));
            Assert.Null(CasinoFollow.Pick(new CasinoPlayerState[0], null));
        }

        [Fact]
        public void CurrentPlayerWinsOverAnotherWhoQualifies()
        {
            var ps = new[] { new CasinoPlayerState(1, 2f, 2f, 0f), new CasinoPlayerState(2, Far, 2f, 5f) };
            Assert.Equal(2UL, CasinoFollow.Pick(ps, 2));
            Assert.Equal(1UL, CasinoFollow.Pick(ps, null));
        }

        [Fact]
        public void StallInsideRepicksAndOutsideDoesNot()
        {
            Assert.True(CasinoStall.RepickInstead(true, true));
            Assert.False(CasinoStall.RepickInstead(false, true));
            Assert.False(CasinoStall.RepickInstead(true, false));
        }

        [Fact]
        public void StartOfAGameCountsAtOnceEvenFarFromIt()
            => Assert.Equal(7UL, CasinoFollow.Pick(new[] { new CasinoPlayerState(7, 7f, 7f, Far, true) }, null));

        [Fact]
        public void FarWithoutOwningDoesNotQualify()
            => Assert.Null(CasinoFollow.Pick(new[] { new CasinoPlayerState(7, 7f, 7f, Far) }, null));
    }
}
