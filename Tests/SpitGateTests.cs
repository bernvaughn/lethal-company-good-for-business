using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SpitGateTests
    {
        [Fact] public void ReadyWhenLandedAndStanding() => Assert.True(SpitGate.Ready(true, false, false, false));
        [Fact] public void NotBeforeLanding() => Assert.False(SpitGate.Ready(false, false, false, false));
        [Fact] public void NotDuringTheLaunchFlight() => Assert.False(SpitGate.Ready(true, true, false, false));
        [Fact] public void NotInOrbit() => Assert.False(SpitGate.Ready(true, false, true, false));
        [Fact] public void NotMidHop() => Assert.False(SpitGate.Ready(true, false, false, true));
        [Fact] public void GroundSpitReadyWhenDownAndOnGround() => Assert.True(SpitGate.ReadyOnGround(true, false, false, false, false, false, true));
        [Fact] public void GroundSpitNotAboveTheRoof() => Assert.False(SpitGate.ReadyOnGround(true, false, false, false, true, false, true));
        [Fact] public void GroundSpitNotWhileWaitingForASpot() => Assert.False(SpitGate.ReadyOnGround(true, false, false, false, false, true, true));
        [Fact] public void GroundSpitNotWhileFloating() => Assert.False(SpitGate.ReadyOnGround(true, false, true, false, false, false, true));
        [Fact] public void GroundSpitNotOffTheGround() => Assert.False(SpitGate.ReadyOnGround(true, false, false, false, false, false, false));
        [Fact] public void GroundSpitNotBeforeLanding() => Assert.False(SpitGate.ReadyOnGround(false, false, false, false, false, false, true));
        [Fact] public void ClockStopsWhileWaiting()
        {
            Assert.True(SpitGate.ClockPaused(false, true, false));
            Assert.True(SpitGate.ClockPaused(false, false, true));
            Assert.True(SpitGate.ClockPaused(true, false, false));
            Assert.False(SpitGate.ClockPaused(false, false, false));
        }
        [Fact] public void GivesUpAfterTheLimit()
        {
            Assert.False(SpitGate.Expired(10f, 10f + SpitGate.GiveUpSeconds - 1f));
            Assert.True(SpitGate.Expired(10f, 10f + SpitGate.GiveUpSeconds + 1f));
        }
    }
}
