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

        [Fact]
        public void StepIsJumpedAtOnceWhenTheSlimeStandsBelowIt()
        {
            Assert.True(CasinoEntrance.JumpAtStep(1.2f, 1.1f));   // the owner's case: (-12.9, -3.0, 4.7) below the door at (-11.8, -1.9)
            Assert.False(CasinoEntrance.JumpAtStep(12f, 1.1f));   // still far away: it walks
            Assert.False(CasinoEntrance.JumpAtStep(1.2f, 0.2f));  // no step to jump
            Assert.False(CasinoEntrance.JumpAtStep(1.2f, 4f));    // not a step
        }

        [Fact]
        public void ACasinoSlimeOffTheShipNeverGetsTheOutOfTheDoorLaunch()
        {
            Assert.False(CasinoEntrance.UnderHullLaunchAllowed(true));
            Assert.True(CasinoEntrance.UnderHullLaunchAllowed(false));
        }

        [Fact]
        public void StallBackoffDoublesToFiveMinutes()
        {
            Assert.Equal(15f, LadderJump.BackoffSeconds(0));
            Assert.Equal(30f, LadderJump.BackoffSeconds(1));
            Assert.Equal(300f, LadderJump.BackoffSeconds(5));
            Assert.Equal(300f, LadderJump.BackoffSeconds(40));
        }

        [Fact]
        public void PlanGivesAnAimedSlimeTheSpotNearestItsAim()
        {
            var hmin = (-5f, -5f); var hmax = (5f, 5f);
            var radii = new[] { 2f };
            (float x, float z)? aim = (-30f, 10f);
            var aims = new (float x, float z)?[] { aim };
            var plain = RingSpots.Plan(radii, hmin, hmax, (1f, 0f), new (float, float, float)[0], (c, r) => true, 4f, 12f, 12f, 2f, 1f, 0.5f);
            var aimed = RingSpots.Plan(radii, hmin, hmax, (1f, 0f), new (float, float, float)[0], (c, r) => true, 4f, 12f, 12f, 2f, 1f, 0.5f, aims: aims);
            Assert.True(aimed.Spots[0].HasValue);
            float Dist((float x, float z) a, (float x, float z) b) => (float)System.Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
            Assert.True(Dist(aimed.Spots[0]!.Value, aim.Value) < Dist(plain.Spots[0]!.Value, aim.Value) + 0.01f);
            Assert.True(aimed.Spots[0]!.Value.x < 0f && aimed.Spots[0]!.Value.z > 0f); // on the aim side of the hull
        }

        [Fact]
        public void AimedSectorOrderStartsAtTheAimAndWidens()
        {
            Assert.Equal(5, RingSpots.NearestFirst(5, 12, 0));
            Assert.Equal(6, RingSpots.NearestFirst(5, 12, 1));
            Assert.Equal(4, RingSpots.NearestFirst(5, 12, 2));
            Assert.Equal(11, RingSpots.NearestFirst(0, 12, 2));
        }

        [Theory]
        [InlineData(0.8f)]
        [InlineData(3.5f)]
        public void SideRestIsOutsideTheLane(float r)
        {
            foreach (int side in new[] { 1, -1 })
            {
                var p = CasinoEntrance.SideRest((0f, 0f), (1f, 0f), 4f, 1.5f, r, side);
                Assert.True(CasinoEntrance.ClearOfLane(p, r, (0f, 0f), (1f, 0f), 1.5f));
                Assert.Equal(4f, p.x, 3);
                Assert.Equal(side * (1.5f + r + CasinoEntrance.LaneGap), p.z, 3);
            }
        }

        [Fact]
        public void TheLaneIsNotClear()
        {
            Assert.False(CasinoEntrance.ClearOfLane((4f, 0f), 1f, (0f, 0f), (1f, 0f), 1.5f));
            Assert.False(CasinoEntrance.ClearOfLane((4f, 2f), 1f, (0f, 0f), (1f, 0f), 1.5f));
        }

        [Fact]
        public void SideRestLeavesTheInsideBagSpotFree()
        {
            var cands = CasinoChipSpot.Candidates((0f, 0f), (1f, 0f), 3f, (5f, 1f));
            foreach (float r in new[] { 0.8f, 3.5f })
            {
                var p = CasinoEntrance.SideRest((0f, 0f), (1f, 0f), 4f, 1.5f, r, 1);
                foreach (var c in cands)
                    Assert.True(CasinoEntrance.ClearOfBag(p, r, (c.X, c.Z)));
            }
        }

        [Fact]
        public void SideRestFollowsTheSlimesSide()
        {
            var a = CasinoEntrance.SideRest((0f, 0f), (1f, 0f), 4f, 1.5f, 1f, 1);
            var b = CasinoEntrance.SideRest((0f, 0f), (1f, 0f), 4f, 1.5f, 1f, -1);
            Assert.True(a.z > 0f);
            Assert.True(b.z < 0f);
        }
    }
}
