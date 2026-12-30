using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FacilityStateTests
    {
        [Fact]
        public void ChangedOnNewLandingOnly()
        {
            int seen = int.MinValue;
            int clears = 0;
            foreach (int landing in new[] { 3, 3, 3, 4, 4, 5 })
                if (FacilityState.Changed(seen, landing)) { seen = landing; clears++; }
            Assert.Equal(3, clears);
        }

        [Fact]
        public void LadderRepeatForgetsAcrossLandings()
        {
            var r = new LadderRepeat();
            var top = (1f, 0f, 1f);
            for (int i = 0; i < LadderRepeat.Count; i++) r.Note(top, i, 1);
            Assert.True(r.Blocked(top, 5, 1));
            Assert.False(r.Blocked(top, 6, 2));
        }

        [Fact]
        public void JumpRefusalsResetForgets()
        {
            var r = new JumpRefusals();
            r.Note(10f, 10f, "too far", 0f);
            r.Note(10f, 10f, "too far", 1f);
            r.Reset();
            Assert.False(r.IsHeld(10f, 10f, 2f));
        }
    }

    public class IndoorRetryTests
    {
        [Fact]
        public void OneRefusalRePaths() => Assert.Equal(IndoorRetryStep.RePath, IndoorRetry.Next(0, false, true, true));

        [Fact]
        public void SecondTriesAnotherDirection() => Assert.Equal(IndoorRetryStep.OtherDirection, IndoorRetry.Next(1, false, true, true));

        [Fact]
        public void NoOtherNodeSkipsToLastResort() => Assert.Equal(IndoorRetryStep.LastResort, IndoorRetry.Next(1, false, false, true));

        [Fact]
        public void ThirdIsLastResort() => Assert.Equal(IndoorRetryStep.LastResort, IndoorRetry.Next(2, false, true, true));

        [Fact]
        public void HomeOnlyAfterAllThree() => Assert.Equal(IndoorRetryStep.Home, IndoorRetry.Next(IndoorRetry.Steps, false, true, true));

        [Fact]
        public void TripTimeUpGoesHome() => Assert.Equal(IndoorRetryStep.Home, IndoorRetry.Next(0, true, true, true));
    }

    public class TripDoorTests
    {
        [Fact]
        public void PreferredWithinLimitJumps()
        {
            var m = TripDoor.Pick(new[] { new TripDoorOption(1, 339f, false), new TripDoorOption(0, 200f, false) }, 350f, 1, out int id);
            Assert.Equal(TripDoorMode.Jump, m);
            Assert.Equal(1, id);
        }

        [Fact]
        public void PreferredBeyondLimitPicksTheOther()
        {
            var m = TripDoor.Pick(new[] { new TripDoorOption(0, 360f, false), new TripDoorOption(1, 339f, false) }, 350f, 0, out int id);
            Assert.Equal(TripDoorMode.Jump, m);
            Assert.Equal(1, id);
        }

        [Fact]
        public void PreferredBeyondLimitButWalkableWalks()
        {
            var m = TripDoor.Pick(new[] { new TripDoorOption(0, 360f, true), new TripDoorOption(1, 339f, false) }, 350f, 0, out int id);
            Assert.Equal(TripDoorMode.Walk, m);
            Assert.Equal(0, id);
        }

        [Fact]
        public void BothBeyondLimitStages()
        {
            var m = TripDoor.Pick(new[] { new TripDoorOption(0, 420f, false), new TripDoorOption(1, 380f, false) }, 350f, 0, out int id);
            Assert.Equal(TripDoorMode.Stage, m);
            Assert.Equal(0, id);
        }

        [Fact]
        public void TwoScoutsPickTheSameDoor()
        {
            var doors = new[] { new TripDoorOption(0, 360f, false), new TripDoorOption(1, 339f, false) };
            TripDoor.Pick(doors, 350f, 0, out int a);
            TripDoor.Pick(doors, 350f, 0, out int b);
            Assert.Equal(a, b);
        }
    }

    public class SuperJumpStageTests
    {
        [Fact]
        public void WaypointStaysWithinLimitAndOnRoute()
        {
            var route = new[] { (100f, 0f, 0f), (200f, 0f, 0f), (400f, 0f, 0f) };
            var w = SuperJumpStage.Waypoint((0f, 0f, 0f), route, 350f);
            Assert.True(w.HasValue);
            Assert.InRange(w!.Value.x, 329f, 330.01f);
            Assert.Equal(0f, w.Value.z);
        }

        [Fact]
        public void NoWaypointWhenLimitTooSmall() =>
            Assert.Null(SuperJumpStage.Waypoint((0f, 0f, 0f), new[] { (100f, 0f, 0f) }, 10f));
    }

    public class TripEndTests
    {
        [Fact]
        public void LineNamesReasonAndPlace() =>
            Assert.Equal("Slime trip ended (Scout): no reachable door, 64 s, never inside", TripEnd.Line("Scout", TripEndReason.NoReachableDoor, 64f, false));

        [Fact]
        public void AbandonReasonShowsInTally()
        {
            var t = new JobTally();
            t.Start("Scout");
            t.Abandon("Scout", TripEndReason.NoReachableDoor.Text());
            Assert.Contains("no reachable door 1", t.Line());
        }
    }

    public class BeyondReachTests
    {
        [Theory]
        [InlineData(60f, true)]
        [InlineData(70f, true)]
        [InlineData(10f, false)]
        [InlineData(17f, false)]
        public void LongGoalIsNoLadderJump(float meters, bool beyond) =>
            Assert.Equal(beyond, LadderJump.BeyondReach((0f, 0f, 0f), (meters, 0f, 0f), LadderJump.ReachDefault));
    }
}
