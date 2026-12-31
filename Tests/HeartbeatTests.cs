using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HeartbeatTests
    {
        [Fact]
        public void LineHoldsPhaseMoonPlayersSlimesAndCosts()
        {
            string line = Heartbeat.Format("landed", "Gordion", 2, 3, "idle 2, trip 1", 0.4567, 1.2, 0.0123, "");
            Assert.Equal("heartbeat phase=landed moon=Gordion players=2 slimes=3 (idle 2, trip 1) loop=0.46/1.20ms crumbs=0.012ms faults=0", line);
        }

        [Fact]
        public void FaultSummaryShowsAndEmptyStateIsOmitted()
        {
            string line = Heartbeat.Format("orbit", "-", 1, 0, "", 0, 0, 0, "4 (slime AI x4)");
            Assert.Equal("heartbeat phase=orbit moon=- players=1 slimes=0 loop=0.00/0.00ms crumbs=0.000ms faults=4 (slime AI x4)", line);
        }
    }
}
