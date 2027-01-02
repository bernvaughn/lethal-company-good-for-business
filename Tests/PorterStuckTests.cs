using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterStuckTests
    {
        private static PorterStuck.Input In(float q, bool big = true, bool tried = false, bool other = true, bool stand = true, float door = 10f, int moves = 0) =>
            new PorterStuck.Input { NoProgressSeconds = q, Carrying = true, TooBig = big, TriedOther = tried, OtherRoute = other, StandRoute = stand, DoorMeters = door, MovesUsed = moves };

        [Fact]
        public void NotCarryingDoesNothing()
        {
            var i = In(60f); i.Carrying = false;
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(i));
        }

        [Fact]
        public void RouteToAStandPointKeepsWalking()
        {
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(In(5f)));
        }

        [Fact]
        public void NoRouteWithinReachSpitsAtOnce()
        {
            Assert.Equal(PorterStuckStep.SpitHere, PorterStuck.Decide(In(0f, other: false, stand: false, door: 20f)));
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(In(0f, other: false, stand: false, door: 40f)));
        }

        [Fact]
        public void StuckWithinReachTriesOtherSideThenSpits()
        {
            Assert.Equal(PorterStuckStep.OtherApproach, PorterStuck.Decide(In(10f)));
            Assert.Equal(PorterStuckStep.SpitHere, PorterStuck.Decide(In(10f, tried: true)));
            Assert.Equal(PorterStuckStep.SpitHere, PorterStuck.Decide(In(30f, tried: true, door: 25f)));
        }

        [Fact]
        public void StuckOutOfReachMovesCloserThenGivesUp()
        {
            Assert.Equal(PorterStuckStep.MoveCloser, PorterStuck.Decide(In(10f, tried: true, door: 40f)));
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(In(10f, tried: true, door: 40f, moves: 2)));
            Assert.Equal(PorterStuckStep.ThrowOutside, PorterStuck.Decide(In(30f, tried: true, door: 40f, moves: 2)));
        }

        [Fact]
        public void GrownPorterTriesOtherSideThenThrowsFromOutside()
        {
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(In(9f, big: false)));
            Assert.Equal(PorterStuckStep.OtherApproach, PorterStuck.Decide(In(10f, big: false)));
            // After the other side was tried, the next quiet stretch ends in a throw: no placement, no 30 s wait.
            Assert.Equal(PorterStuckStep.ThrowOutside, PorterStuck.Decide(In(10f, big: false, tried: true)));
            // No other route: it throws at once.
            Assert.Equal(PorterStuckStep.ThrowOutside, PorterStuck.Decide(In(10f, big: false, other: false)));
        }

        [Fact]
        public void RequeueNeedsARouteAndRetriesLeft()
        {
            Assert.True(PorterStuck.Requeue(true, 0, 2).requeue);
            Assert.Equal("retry 2 of 2", PorterStuck.Requeue(true, 1, 2).why);
            Assert.False(PorterStuck.Requeue(true, 2, 2).requeue);
            Assert.False(PorterStuck.Requeue(false, 0, 2).requeue);
        }

        [Fact]
        public void CargoProgressWatchCountsFromTheLastMetreGained()
        {
            var w = new CargoProgressWatch();
            Assert.Equal(0f, w.Tick(0f, 10f, false));
            Assert.Equal(5f, w.Tick(5f, 9.5f, false));
            Assert.Equal(0f, w.Tick(6f, 8.9f, false));
            Assert.Equal(4f, w.Tick(10f, 8.9f, false));
        }

        [Fact]
        public void CargoProgressWatchPausesOnAHold()
        {
            var w = new CargoProgressWatch();
            w.Tick(0f, 10f, false);
            w.Tick(5f, 10f, false);
            Assert.Equal(5f, w.Tick(15f, 10f, true));
        }

        [Fact]
        public void TenMetresFromTheDoorIsInSpitRange()
        {
            Assert.True(CargoSpit.InRange(10.3f, 3f));
            Assert.False(CargoSpit.InRange(20f, 3f));
            Assert.Equal("spits from 10.3 m (range 15.0 m)", CargoSpit.RangeLine(10.3f, 15f));
        }
    }
}
