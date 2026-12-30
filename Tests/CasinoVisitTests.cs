using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoVisitTests
    {
        private static CasinoVisitInput Base() => new CasinoVisitInput
        {
            Phase = CasinoVisitPhase.Idle, CasinoPresent = true, VisitEnabled = true,
        };

        private static CasinoVisitInput Inside() { var i = Base(); i.Phase = CasinoVisitPhase.Inside; return i; }

        [Fact]
        public void GoesInAtOnceWithNoPlayer()
            => Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(Base()));

        [Fact]
        public void StaysWhenNoPlayerIsInside()
            => Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(Inside()));

        [Fact]
        public void LastPlayerLeavingDoesNotEndTheVisit()
        {
            // The rule has no player input at all: it cannot end a visit for that reason.
            Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(Inside()));
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(Base()));
        }

        [Fact]
        public void LandingLaunchDoesNotEndTheVisit()
        {
            Assert.False(CasinoVisit.EndsVisit("landing launch"));
            Assert.False(CasinoVisit.EndsVisit("late landing launch"));
            Assert.False(CasinoVisit.EndsVisit("leftover at landing start"));
            Assert.True(CasinoVisit.EndsVisit("ship taking off"));
            Assert.True(CasinoVisit.EndsVisit(null));
        }

        [Fact]
        public void TakeOffEndsTheVisitForGood()
        {
            var i = Inside(); i.Recall = true;
            Assert.Equal(CasinoVisitAction.Abort, CasinoVisit.Decide(i));
            Assert.True(CasinoVisit.RetryAfter(CasinoVisitEnd.TakeOff) < 0f);
            var idle = Base(); idle.Recall = true;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(idle));
        }

        [Fact]
        public void CarriedOutSlimeGoesBackInAfterItIsPutDown()
        {
            var i = Inside(); i.Held = true;
            Assert.Equal(CasinoVisitAction.Abort, CasinoVisit.Decide(i));
            Assert.True(CasinoVisit.RetryAfter(CasinoVisitEnd.PickedUp) >= 0f);
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(Base())); // put down, outside
        }

        [Fact]
        public void PushedOutsideGoesStraightBackIn()
        {
            var i = Base(); i.Phase = CasinoVisitPhase.ToCasino; // the runner sets ToCasino when it finds the slime outside
            Assert.Equal(CasinoVisitAction.GoInside, CasinoVisit.Decide(i));
        }

        [Fact]
        public void TooBigGoesToTheEntranceAndStays()
        {
            var i = Base(); i.TooBig = true;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
            i.Phase = CasinoVisitPhase.AtEntrance;
            Assert.Equal(CasinoVisitAction.Stay, CasinoVisit.Decide(i));
        }

        [Fact]
        public void FailedDoorHopsFallBackToTheEntrance()
        {
            var i = Base(); i.FailedHops = CasinoVisit.MaxFailedHops;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
        }

        [Fact]
        public void SettingOffOrNoCasinoMeansNoVisit()
        {
            var i = Base(); i.VisitEnabled = false;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
            i = Base(); i.CasinoPresent = false;
            Assert.Equal(CasinoVisitAction.None, CasinoVisit.Decide(i));
        }

        [Fact]
        public void EveryEndHasText()
        {
            foreach (CasinoVisitEnd e in System.Enum.GetValues(typeof(CasinoVisitEnd)))
                Assert.False(string.IsNullOrEmpty(CasinoVisit.EndText(e)));
        }

        [Theory]
        [InlineData(CasinoBlock.NoRoute, "no route to the casino door")]
        [InlineData(CasinoBlock.DoorBlocked, "door blocked")]
        [InlineData(CasinoBlock.DoorUnreachable, "could not reach the door")]
        [InlineData(CasinoBlock.NoDoor, "no door found")]
        public void WaitsAtTheEntranceWithAReason(CasinoBlock block, string text)
        {
            var i = Base(); i.Block = block;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
            i.Phase = CasinoVisitPhase.ToCasino;
            Assert.Equal(CasinoVisitAction.GoToEntrance, CasinoVisit.Decide(i));
            Assert.Equal(text, CasinoVisit.Why(false, block));
        }

        [Fact]
        public void TooBigKeepsItsOwnReason() => Assert.Equal("too big to fit", CasinoVisit.Why(true, CasinoBlock.NoRoute));

        [Fact]
        public void TakeOffPlan_CountsTheLeadOfARoutedSlime()
        {
            var plan = TakeOffFlight.Plan(new[] { 10f }, 0f, new[] { 1.0f });
            Assert.True(plan[0].Fly);
            Assert.True(plan[0].Delay + 1.0f + plan[0].Duration <= TakeOffFlight.WindowSeconds + 0.001f);
            var late = TakeOffFlight.Plan(new[] { 10f }, 0f, new[] { 10f });
            Assert.False(late[0].Fly);
        }
    }
}
