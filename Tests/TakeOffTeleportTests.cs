using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TakeOffTeleportTests
    {
        [Theory]
        [InlineData(false, false)] [InlineData(false, true)] [InlineData(true, false)] [InlineData(true, true)]
        public void ATooBigSlimeIsNeverTeleportedAboardWhileTheChainIsOnAtTakeOff(bool held, bool onShell)
        {
            foreach (bool facility in new[] { false })
            foreach (bool active in new[] { true, false })
            {
                var d = TakeOffTeleport.Decide(true, facility, held, onShell, true, active);
                if (active || held || onShell) Assert.NotEqual(TakeOffTeleportDecision.Teleport, d);
            }
        }

        [Fact]
        public void ASlimeThatTheChainHoldsOrThatIsInOrbitIsSkipped()
        {
            Assert.Equal(TakeOffTeleportDecision.Skip, TakeOffTeleport.Decide(true, false, true, false, true, true));
            Assert.Equal(TakeOffTeleportDecision.Skip, TakeOffTeleport.Decide(true, false, false, true, true, true));
        }

        [Fact]
        public void ALooseTooBigSlimeAtTakeOffIsHandedToTheChain()
            => Assert.Equal(TakeOffTeleportDecision.HandToChain, TakeOffTeleport.Decide(true, false, false, false, true, true));

        [Fact]
        public void ADoorSizeSlimeStillTeleports()
        {
            foreach (bool held in new[] { false, true })
            foreach (bool shell in new[] { false, true })
                Assert.Equal(TakeOffTeleportDecision.Teleport, TakeOffTeleport.Decide(false, false, held, shell, true, true));
        }

        [Fact]
        public void WithTheChainOffOrInsideTheFacilityTheOldRuleHolds()
        {
            Assert.Equal(TakeOffTeleportDecision.Teleport, TakeOffTeleport.Decide(true, false, false, false, false, true));
            Assert.Equal(TakeOffTeleportDecision.Teleport, TakeOffTeleport.Decide(true, true, false, false, true, true));
        }
    }
}
