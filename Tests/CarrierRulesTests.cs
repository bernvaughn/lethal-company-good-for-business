using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CarrierRulesTests
    {
        [Fact]
        public void IdleSlimeYields_BusyOrCarryingOrHoppingDoNot()
        {
            Assert.True(RightOfWay.Yields(false, false, false));
            Assert.False(RightOfWay.Yields(true, false, false));
            Assert.False(RightOfWay.Yields(false, true, false));
            Assert.False(RightOfWay.Yields(false, false, true));
        }

        [Fact]
        public void CarrierPassesIdleSlimesOnlyInTheLastHops()
        {
            Assert.False(RightOfWay.RefusalApplies(true, 3f, true));
            Assert.True(RightOfWay.RefusalApplies(true, 20f, true));
            Assert.True(RightOfWay.RefusalApplies(true, 3f, false));
            Assert.True(RightOfWay.RefusalApplies(false, 3f, true));
        }

        [Fact]
        public void CarrierOnAJobAimsAtTheRampFoot_ASlimeThatFliesDoesNot()
        {
            bool fly = HomeWalk.WillFlyHome(true, false, true, false, true);
            Assert.False(fly);
            Assert.True(HomeWalk.AimsAtRampFoot(true, false, fly, true, false));
            Assert.True(HomeWalk.WillFlyHome(true, false, true, false, false));
            Assert.False(HomeWalk.AimsAtRampFoot(true, false, true, true, false));
            Assert.False(HomeWalk.AimsAtRampFoot(true, true, false, true, false));
        }

        [Fact]
        public void RefusalIsReportedOnceAfterFiveSeconds_AgainForANewReason()
        {
            var w = new RefusalWatch();
            Assert.False(w.Tick(0f, "OtherSlime", out _));
            Assert.False(w.Tick(4f, "OtherSlime", out _));
            Assert.True(w.Tick(5.5f, "OtherSlime", out float s));
            Assert.True(s >= 5f);
            Assert.False(w.Tick(9f, "OtherSlime", out _));
            Assert.False(w.Tick(10f, "DoorKeepOut", out _));
            Assert.True(w.Tick(15.5f, "DoorKeepOut", out _));
            Assert.False(w.Tick(16f, null, out _));
        }

        [Fact]
        public void TakeOffPullIsCountedApartFromADelivery()
        {
            var t = new JobTally();
            t.Start("Scavenger"); t.Start("Scavenger");
            t.Finish("Scavenger");
            t.PulledAtTakeOff("Scavenger");
            Assert.Equal("Jobs this landing: Scavenger started 2, delivered 1, pulled aboard at take-off 1, abandoned 0; doors reached: on foot 0, by fallback 0", t.Line());
        }
    }
}
