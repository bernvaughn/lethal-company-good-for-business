using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoEntranceTests
    {
        // Porch at -1.6 for x <= -14 (the landing); the dock at -2.7 for x > -13.
        private static float? Ground((float x, float z) p) => p.x <= -14f ? -1.6f : p.x < -13f ? -2.1f : -2.7f;

        [Fact]
        public void LandingWhenTheBodyFitsAndTheClimbHolds()
        {
            Assert.Equal(EntranceSpot.Landing, CasinoEntrance.Choose(true, false));
            Assert.Equal(EntranceSpot.FootOfSteps, CasinoEntrance.Choose(false, false));
            Assert.Equal(EntranceSpot.FootOfSteps, CasinoEntrance.Choose(true, true));
        }

        [Fact]
        public void BelowTheStepsIsNotArrivedAtTheLanding()
        {
            Assert.False(CasinoEntrance.Arrived(2f, -1.1f));
            Assert.True(CasinoEntrance.Arrived(2f, -0.3f));
            Assert.False(CasinoEntrance.Arrived(3.5f, 0f));
        }

        [Fact]
        public void FootIsOnTheDockBeyondTheSteps()
        {
            Assert.True(CasinoEntrance.FindFoot((-16f, -1.6f, 3f), (-5f, 3f), 1.1f, Ground, out var foot));
            Assert.Equal(-2.7f, foot.y, 2);
            Assert.True(foot.x > -13f);
            Assert.Equal(3f, foot.z, 2);
        }

        [Fact]
        public void NoFootWhenThereIsNoDrop()
        {
            Assert.False(CasinoEntrance.FindFoot((-16f, -1.6f, 3f), (-5f, 3f), 1.1f, p => -1.6f, out _));
            Assert.False(CasinoEntrance.FindFoot((-16f, -1.6f, 3f), (-16f, 3f), 1.1f, Ground, out _));
        }

        [Fact]
        public void ChipWaitsUntilStoppedAtTheEntrance()
        {
            Assert.Equal(ChipPlan.None, CasinoEntrance.DecideChip(false, true, true, 10f));
            Assert.Equal(ChipPlan.Wait, CasinoEntrance.DecideChip(true, false, true, 10f));
            Assert.Equal(ChipPlan.SpitAtEntrance, CasinoEntrance.DecideChip(true, true, true, 10f));
        }

        [Fact]
        public void ChipFallsBackBesideTheSlimeWhenNoVisitStarts()
        {
            Assert.Equal(ChipPlan.Wait, CasinoEntrance.DecideChip(true, false, false, 100f));
            Assert.Equal(ChipPlan.SpitBeside, CasinoEntrance.DecideChip(true, false, false, 181f));
            Assert.Equal(ChipPlan.Wait, CasinoEntrance.DecideChip(true, false, true, 500f));
            Assert.Contains("no visit has started", CasinoEntrance.ChipWhyNot(false, false, 100f));
        }

        [Fact]
        public void WaitingLineSaysWhereItStopped()
        {
            Assert.Equal("waiting at the entrance (too big to fit): stopped at the foot of the steps at (-9.0, -2.7, 3.0)",
                CasinoEntrance.WaitingLine(true, "too big to fit", EntranceSpot.FootOfSteps, (-9f, -2.7f, 3f), false));
            Assert.Contains("short of its spot", CasinoEntrance.WaitingLine(true, "too big to fit", EntranceSpot.Landing, (0f, 0f, 0f), true));
        }
    }
}
