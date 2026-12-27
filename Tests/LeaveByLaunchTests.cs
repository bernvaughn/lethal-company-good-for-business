using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LeaveByLaunchTests
    {
        private static LeaveInput Base() => new LeaveInput
        {
            LaunchOn = true, Aboard = true, GoalOutside = true, Landed = true, DoorOpen = true, HasWalkRoute = true, SecondsSinceLastLeaveLaunch = 99f,
        };

        [Fact] public void NoRoute_Launches()
        {
            var i = Base(); i.HasWalkRoute = false;
            var d = LeaveByLaunch.Decide(i);
            Assert.Equal(LeaveStep.Launch, d.step);
            Assert.Equal(LeaveReason.NoWalkRoute, d.reason);
        }

        [Fact] public void RouteAndMoving_DoesNothing() => Assert.Equal(LeaveStep.None, LeaveByLaunch.Decide(Base()).step);

        [Fact] public void StalledOrGaveUp_Launches()
        {
            var i = Base(); i.Leaving = true; i.StalledSeconds = 12f;
            Assert.Equal(LeaveReason.StuckLeaving, LeaveByLaunch.Decide(i).reason);
            i.StalledSeconds = 1f; i.GaveUpLeaving = true;
            Assert.Equal(LeaveStep.Launch, LeaveByLaunch.Decide(i).step);
        }

        [Fact] public void IdleWithActiveRun_GoalOutside_StalledLaunches()
        {
            // Mode Idle at the door with a Porter run active: Leaving mirrors GoalOutside, so the stall counts.
            var i = Base(); i.Leaving = true; i.StalledSeconds = 13f;
            Assert.Equal(LeaveStep.Launch, LeaveByLaunch.Decide(i).step);
        }

        [Fact] public void GaveUp_DoorShut_WaitsAndShipWhyNamesIt()
        {
            var i = Base(); i.GaveUpLeaving = true; i.DoorOpen = false;
            Assert.Equal(LeaveStep.Wait, LeaveByLaunch.Decide(i).step);
            Assert.Equal("door shut", LeaveByLaunch.ShipWhy(true, false, false, false));
            Assert.Equal("ship in orbit", LeaveByLaunch.ShipWhy(false, true, true, false));
            Assert.Equal("recall", LeaveByLaunch.ShipWhy(true, true, false, true));
            Assert.Null(LeaveByLaunch.ShipWhy(true, true, false, false));
        }

        [Fact] public void DoorShutOrNotLanded_Waits()
        {
            var i = Base(); i.HasWalkRoute = false; i.DoorOpen = false;
            Assert.Equal(LeaveStep.Wait, LeaveByLaunch.Decide(i).step);
            i.DoorOpen = true; i.Landed = false;
            Assert.Equal(LeaveStep.Wait, LeaveByLaunch.Decide(i).step);
        }

        [Fact] public void LaunchOff_CannotLeave()
        {
            var i = Base(); i.HasWalkRoute = false; i.LaunchOn = false;
            Assert.Equal(LeaveStep.CannotLeave, LeaveByLaunch.Decide(i).step);
        }

        [Fact] public void CooldownTooBigNoGoalAndShipPhase_DoNotLaunch()
        {
            var i = Base(); i.HasWalkRoute = false;
            i.SecondsSinceLastLeaveLaunch = 3f;
            Assert.Equal(LeaveStep.Wait, LeaveByLaunch.Decide(i).step);
            i = Base(); i.HasWalkRoute = false; i.TooBig = true;
            Assert.Equal(LeaveStep.None, LeaveByLaunch.Decide(i).step);
            i = Base(); i.HasWalkRoute = false; i.GoalOutside = false;
            Assert.Equal(LeaveStep.None, LeaveByLaunch.Decide(i).step);
            i = Base(); i.HasWalkRoute = false; i.InShipPhase = true;
            Assert.Equal(LeaveStep.None, LeaveByLaunch.Decide(i).step);
        }

        [Fact] public void Stall_NeedsNoGainInTwelveSeconds()
        {
            var s = new LeaveStall();
            s.Note(0f, 5f); s.Note(6f, 4f);
            Assert.True(s.Stalled(17f) < 12f);
            s.Note(18f, 4f);
            Assert.True(s.Stalled(18f) >= 12f);
        }
    }
}
