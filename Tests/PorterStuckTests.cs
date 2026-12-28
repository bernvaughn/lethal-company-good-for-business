using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterStuckTests
    {
        [Fact]
        public void TenSecondsTriesAnotherApproachOnce()
        {
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(9f, true, true, false, true));
            Assert.Equal(PorterStuckStep.OtherApproach, PorterStuck.Decide(10f, true, true, false, true));
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(12f, true, true, true, true));
        }

        [Fact]
        public void ThirtySecondsSpitsOrSetsDown()
        {
            Assert.Equal(PorterStuckStep.Spit, PorterStuck.Decide(30f, true, true, true, true));
            Assert.Equal(PorterStuckStep.SetDown, PorterStuck.Decide(30f, true, true, true, false));
            Assert.Equal(PorterStuckStep.SetDown, PorterStuck.Decide(30f, true, false, true, true));
            Assert.Equal(PorterStuckStep.None, PorterStuck.Decide(60f, false, true, true, true));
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
