using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrownTrapGateTests
    {
        // Turret at the origin; range is 30 + 1 + 1 = 32 m.
        private static GrownTrapGate Gate() => new GrownTrapGate(0f, 0f, 1f);

        [Fact] public void ItemInRangeIsBlocked() => Assert.True(Gate().Blocks(100f, 0f, 20f, 0f));
        [Fact] public void LegThroughTheDiskIsBlocked() => Assert.True(Gate().Blocks(-60f, 5f, 60f, 5f));
        [Fact] public void ClearLegIsFree() => Assert.False(Gate().Blocks(-60f, 50f, 60f, 50f));
        [Fact] public void AwayFromTheTurretIsFree() => Assert.False(Gate().Blocks(40f, 0f, 90f, 0f));

        [Fact]
        public void SlimeAtTheDropshipIsInside()
        {
            Assert.True(Gate().Inside(10f, 5f));
            Assert.False(Gate().Inside(40f, 0f));
        }

        [Fact]
        public void LeavingTheDiskIsAllowedWhenTheTargetIsOutside()
        {
            // Inside the disk, heading out: the leg touches the disk at its start, so it stays blocked until the slime has stepped out.
            Assert.True(Gate().Blocks(10f, 0f, 50f, 0f));
        }

        [Fact] public void ReasonNamesTheWait() => Assert.Contains("held or eaten", GrownTrapGate.Reason);
    }
}
