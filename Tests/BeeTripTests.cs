using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BeeTripTests
    {
        [Theory]
        [InlineData(BeeTripPhase.Home, true, false)]
        [InlineData(BeeTripPhase.Leaving, false, false)]
        [InlineData(BeeTripPhase.Away, false, true)]
        [InlineData(BeeTripPhase.Returning, false, false)]
        public void PhaseFlags(BeeTripPhase phase, bool on, bool hidden)
        {
            Assert.Equal(on, BeeTrip.PromptOn(phase));
            Assert.Equal(on, BeeTrip.CollidersOn(phase));
            Assert.Equal(hidden, BeeTrip.Hidden(phase));
            Assert.Equal(!on, BeeTrip.IsAway(phase));
        }

        [Theory]
        [InlineData(true, 0)]
        [InlineData(false, 0)]
        [InlineData(false, 1)]
        public void TipFor_Off_ShowsNothing(bool leaving, int spat) => Assert.Null(BeeTrip.TipFor(leaving, spat, false));

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(3)]
        public void TipFor_On_ShowsBothTips(int spat)
        {
            Assert.Equal(BeeTrip.LeaveTip, BeeTrip.TipFor(true, spat, true));
            Assert.Equal(BeeTrip.ReturnTip(spat), BeeTrip.TipFor(false, spat, true));
        }

        [Fact] public void AwayPoint_FollowsHiveDirection()
        {
            var p = BeeTrip.AwayPoint((10f, 2f, 5f), (0f, 4f), (1f, 0f));
            Assert.Equal(10f, p.x, 3);
            Assert.Equal(35f, p.z, 3);
            Assert.Equal(14f, p.y, 3);
        }

        [Fact] public void AwayPoint_ZeroDirectionUsesFallback()
        {
            var p = BeeTrip.AwayPoint((0f, 0f, 0f), (0f, 0f), (-2f, 0f));
            Assert.Equal(-30f, p.x, 3);
            Assert.Equal(0f, p.z, 3);
        }

        [Fact] public void AwayPoint_NoDirectionAtAll_StillMoves()
        {
            var p = BeeTrip.AwayPoint((0f, 0f, 0f), (0f, 0f), (0f, 0f));
            Assert.Equal(30f, p.x, 3);
        }

        [Theory]
        [InlineData(false, true, false)]
        [InlineData(true, true, true)]
        [InlineData(false, false, true)]
        public void EarlyReturn(bool leaving, bool landed, bool expected) => Assert.Equal(expected, BeeTrip.EarlyReturn(leaving, landed));

        [Fact] public void Tips()
        {
            Assert.Equal("The Bee Lover Slime is back without a beehive.", BeeTrip.ReturnTip(0));
            Assert.Equal("The Bee Lover Slime is back with a Slimed Beehive.", BeeTrip.ReturnTip(1));
            Assert.Equal("The Bee Lover Slime is back with 3 Slimed Beehives.", BeeTrip.ReturnTip(3));
            Assert.Contains("gone after a hive", BeeTrip.LeaveTip);
        }
    }
}
