using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoVisitTests
    {
        private static CasinoVisitInput Base() => new CasinoVisitInput
        {
            Phase = CasinoVisitPhase.Idle, CasinoPresent = true, VisitEnabled = true, AloneDelaySeconds = 45f,
        };

        [Fact]
        public void FollowsAPlayerWhoWalksToTheCasino()
        {
            var i = Base();
            i.PlayerGoing = true;
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(i));
        }

        [Fact]
        public void StaysAtHomeWithoutAPlayerAtFirst()
        {
            var i = Base();
            i.SecondsSinceLanding = 10f;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
        }

        [Fact]
        public void GoesAloneAfterTheWait()
        {
            var i = Base();
            i.SecondsSinceLanding = 46f;
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(i));
        }

        [Fact]
        public void DoesNotGoAloneAgainAfterAVisit()
        {
            var i = Base();
            i.SecondsSinceLanding = 300f;
            i.VisitedThisLanding = true;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
            i.PlayersInside = 1; // a player enters: visit again
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(i));
        }

        [Fact]
        public void LeavesWithTheLastPlayer()
        {
            var i = Base();
            i.Phase = CasinoVisitPhase.Inside;
            i.SawPlayerInside = true;
            i.PlayersInside = 1;
            Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(i));
            i.PlayersInside = 0;
            Assert.Equal(CasinoVisitAction.Leave, CasinoVisit.Decide(i));
        }

        [Fact]
        public void AloneVisitEndsAfterTheTimeout()
        {
            var i = Base();
            i.Phase = CasinoVisitPhase.Inside;
            i.EmptySeconds = 119f;
            Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(i));
            i.EmptySeconds = 120f;
            Assert.Equal(CasinoVisitAction.Leave, CasinoVisit.Decide(i));
            i.PlayerGoing = true; // somebody comes
            Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(i));
        }

        [Fact]
        public void TooBigGoesToTheEntrance()
        {
            var i = Base();
            i.TooBig = true;
            i.PlayerGoing = true;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
        }

        [Fact]
        public void FailedDoorHopsFallBackToTheEntrance()
        {
            var i = Base();
            i.Phase = CasinoVisitPhase.ToCasino;
            i.FailedHops = 2;
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(i));
            i.FailedHops = 3;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
        }

        [Fact]
        public void RecallEndsTheVisit()
        {
            foreach (var phase in new[] { CasinoVisitPhase.ToCasino, CasinoVisitPhase.Inside, CasinoVisitPhase.AtEntrance })
            {
                var i = Base();
                i.Phase = phase;
                i.Recall = true;
                Assert.Equal(CasinoVisitAction.Abort, CasinoVisit.Decide(i));
            }
            var idle = Base();
            idle.Recall = true;
            idle.PlayerGoing = true;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(idle));
        }

        [Fact]
        public void MonsterTurnsBackOnTheWayAndBlocksStarting()
        {
            var i = Base();
            i.PlayerGoing = true;
            i.MonsterNear = true;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
            i.Phase = CasinoVisitPhase.ToCasino;
            Assert.Equal(CasinoVisitAction.Abort, CasinoVisit.Decide(i));
        }

        [Fact]
        public void SettingOffOrNoCasinoMeansNoVisit()
        {
            var i = Base();
            i.PlayerGoing = true;
            i.VisitEnabled = false;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
            i.VisitEnabled = true;
            i.CasinoPresent = false;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
        }

        [Theory]
        [InlineData(0.0, 30f)]
        [InlineData(1.0, 60f)]
        [InlineData(2.0, 60f)]
        [InlineData(-1.0, 30f)]
        public void AloneDelayIsThirtyToSixty(double roll, float expected) => Assert.Equal(expected, CasinoVisit.AloneDelay(roll), 3);

        [Fact]
        public void StartsWhileAPlayerIsInside()
        {
            var i = Base();
            i.PlayersInside = 1;
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(i));
        }

        [Fact]
        public void LeavesWhenTheLastPlayerLeavesTheBuilding()
        {
            var i = Base();
            i.Phase = CasinoVisitPhase.Inside;
            i.SawPlayerInside = true;
            i.PlayersInside = 1;
            Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(i));
            i.PlayersInside = 0;
            Assert.Equal(CasinoVisitAction.Leave, CasinoVisit.Decide(i));
        }

        [Theory]
        [InlineData(CasinoBlock.NoRoute, "no route to the casino door")]
        [InlineData(CasinoBlock.DoorBlocked, "door blocked")]
        [InlineData(CasinoBlock.DoorUnreachable, "could not reach the door")]
        [InlineData(CasinoBlock.NoDoor, "no door found")]
        public void WaitsAtTheEntranceWithAReason(CasinoBlock block, string text)
        {
            var i = Base();
            i.PlayersInside = 1;
            i.Block = block;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
            i.Phase = CasinoVisitPhase.ToCasino;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
            Assert.Equal(text, CasinoVisit.Why(false, block));
        }

        [Fact]
        public void TooBigKeepsItsOwnReason() => Assert.Equal("too big to fit", CasinoVisit.Why(true, CasinoBlock.NoRoute));
    }
}
