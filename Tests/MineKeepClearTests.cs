using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MineKeepClearTests
    {
        private static readonly MineDisk Disk = new MineDisk(0f, 0f, 1.5f);

        [Fact] public void RangeIncludesBlastBodyAndMargin() => Assert.Equal(MineKeepClear.BlastMeters + 1.5f + MineKeepClear.MarginMeters, Disk.Range);

        [Fact]
        public void InsideAndBlocks()
        {
            Assert.True(Disk.Inside(Disk.Range - 0.1f, 0f));
            Assert.False(Disk.Inside(Disk.Range + 0.1f, 0f));
            Assert.True(Disk.Blocks(-20f, 0f, 20f, 0f));   // crosses
            Assert.False(Disk.Blocks(-20f, 20f, 20f, 20f)); // passes by
            Assert.True(Disk.Blocks(-20f, 20f, 0f, 1f));    // target inside
        }

        [Fact] public void FetchTargetInsideWaits() => Assert.Equal(MineStep.Wait, MineKeepClear.Step(MineLeg.Fetch, false, true, false, true, true));
        [Fact] public void FetchCrossingGoesAround() => Assert.Equal(MineStep.Around, MineKeepClear.Step(MineLeg.Fetch, false, true, false, false, true));
        [Fact] public void CarryCrossingGoesAround() => Assert.Equal(MineStep.Around, MineKeepClear.Step(MineLeg.Carry, false, true, false, false, true));
        [Fact] public void HomeCrossingGoesAround() => Assert.Equal(MineStep.Around, MineKeepClear.Step(MineLeg.Home, true, true, false, false, true));
        [Fact] public void CarryTargetIsNeverDeferred() => Assert.NotEqual(MineStep.Wait, MineKeepClear.Step(MineLeg.Carry, false, true, false, true, true));
        [Fact] public void CleanLegGoes() => Assert.Equal(MineStep.Go, MineKeepClear.Step(MineLeg.Fetch, false, true, false, false, false));

        [Theory]
        [InlineData(MineLeg.Fetch)]
        [InlineData(MineLeg.Carry)]
        [InlineData(MineLeg.Home)]
        [InlineData(MineLeg.TrapWait)]
        public void InsideWalksOut(MineLeg leg) => Assert.Equal(MineStep.WalkOut, MineKeepClear.Step(leg, true, false, true, false, false));

        [Fact]
        public void EatOnlyForTheEaterOnceSettled()
        {
            Assert.Equal(MineStep.Go, MineKeepClear.Step(MineLeg.TrapEat, true, true, true, true, true));
            Assert.NotEqual(MineStep.Go, MineKeepClear.Step(MineLeg.TrapEat, true, false, false, true, true));
            Assert.NotEqual(MineStep.Go, MineKeepClear.Step(MineLeg.TrapEat, false, true, false, true, true));
            Assert.Equal(MineStep.WalkOut, MineKeepClear.Step(MineLeg.TrapEat, false, true, true, true, true));
        }

        [Fact] public void TrapWaitHoldsWhileOutside() => Assert.Equal(MineStep.Wait, MineKeepClear.Step(MineLeg.TrapWait, true, false, false, true, true));

        [Fact]
        public void WaitSpotLiesOutsideOnTheSlimesSide()
        {
            var (x, z) = MineKeepClear.WaitSpot(0f, 0f, 20f, 0f, Disk.Range);
            Assert.False(Disk.Inside(x, z));
            Assert.True(x > 0f);
            Assert.False(Disk.Inside(MineKeepClear.WaitSpot(0f, 0f, 0f, 0f, Disk.Range).x, 0f));
        }

        [Fact]
        public void LastStepNeverPassesEatReach()
        {
            Assert.Equal(3.5f, MineKeepClear.LastStep(5f, 1.5f));
            Assert.Equal(0f, MineKeepClear.LastStep(1f, 1.5f));
        }

        [Fact]
        public void SpentLineIsNotSafely()
        {
            var line = MineKeepClear.SpentLine("Landmine(Clone)");
            Assert.DoesNotContain("safely", line);
            Assert.Contains("went off", line);
        }
    }
}
