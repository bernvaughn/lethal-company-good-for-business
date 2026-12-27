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
        [Fact] public void GivesUpAfterTheLimit()
        {
            Assert.False(SpitGate.Expired(10f, 10f + SpitGate.GiveUpSeconds - 1f));
            Assert.True(SpitGate.Expired(10f, 10f + SpitGate.GiveUpSeconds + 1f));
        }
    }
}
