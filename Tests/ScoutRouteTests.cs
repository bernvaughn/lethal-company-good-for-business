using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ScoutRouteTests
    {
        private static ScoutInput Base() => new ScoutInput
        {
            IsScout = true,
            WaitSeconds = 30f,
            DistanceToGoal = 50f,
            Trip = new LanternInput
            {
                GoesInside = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true,
                DistanceToDoor = 30f, NearestMonsterDistance = 100f, TurnBackDistance = 10f,
            },
        };

        private static ScoutInput Inside(ScoutLeg leg) { var i = Base(); i.Trip.InFacility = true; i.Leg = leg; return i; }

        [Fact] public void Outside_GoesToDoor() => Assert.Equal(ScoutAction.GoToDoor, ScoutRoute.Decide(Base()));
        [Fact] public void AtDoor_Enters() { var i = Base(); i.Trip.DistanceToDoor = 1f; Assert.Equal(ScoutAction.Enter, ScoutRoute.Decide(i)); }
        [Fact] public void StuckOutside_Unwatched_JumpsToDoor() { var i = Base(); i.Trip.SecondsGoingToDoor = 91f; Assert.Equal(ScoutAction.TeleportToDoor, ScoutRoute.Decide(i)); }
        [Fact] public void StuckOutside_Watched_KeepsTrying() { var i = Base(); i.Trip.SecondsGoingToDoor = 91f; i.Trip.PlayerNearby = true; Assert.Equal(ScoutAction.GoToDoor, ScoutRoute.Decide(i)); }
        [Fact] public void NotScout_None() { var i = Base(); i.IsScout = false; Assert.Equal(ScoutAction.None, ScoutRoute.Decide(i)); }
        [Fact] public void CompanyMoon_None() { var i = Base(); i.Trip.OnCompanyMoon = true; Assert.Equal(ScoutAction.None, ScoutRoute.Decide(i)); }

        [Fact] public void JustEntered_GoesToMain() => Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(Inside(ScoutLeg.None)));
        [Fact] public void ToMain_Far_KeepsGoing() => Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(Inside(ScoutLeg.ToMain)));
        [Fact] public void ToMain_Arrived_Waits() { var i = Inside(ScoutLeg.ToMain); i.DistanceToGoal = 1f; Assert.Equal(ScoutAction.Wait, ScoutRoute.Decide(i)); }
        [Fact] public void Waiting_BeforeTime_Waits() { var i = Inside(ScoutLeg.Waiting); i.SecondsInLeg = 10f; Assert.Equal(ScoutAction.Wait, ScoutRoute.Decide(i)); }
        [Fact] public void Waiting_AfterTime_GoesToStart() { var i = Inside(ScoutLeg.Waiting); i.SecondsInLeg = 31f; Assert.Equal(ScoutAction.GoToStart, ScoutRoute.Decide(i)); }
        [Fact] public void ToStart_Far_KeepsGoing() => Assert.Equal(ScoutAction.GoToStart, ScoutRoute.Decide(Inside(ScoutLeg.ToStart)));
        [Fact] public void ToStart_Arrived_WalksRouteAgain() { var i = Inside(ScoutLeg.ToStart); i.DistanceToGoal = 1f; Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(i)); }

        [Fact] public void StuckInside_Unwatched_Teleports() { var i = Inside(ScoutLeg.ToMain); i.SecondsInLeg = ScoutRoute.StuckSeconds; Assert.Equal(ScoutAction.TeleportToGoal, ScoutRoute.Decide(i)); }
        [Fact] public void StuckInside_Watched_KeepsGoing() { var i = Inside(ScoutLeg.ToMain); i.SecondsInLeg = ScoutRoute.StuckSeconds; i.PlayerNearby = true; Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(i)); }
        [Fact] public void StuckOnReturnLeg_Unwatched_Teleports() { var i = Inside(ScoutLeg.ToStart); i.SecondsInLeg = ScoutRoute.StuckSeconds; Assert.Equal(ScoutAction.TeleportToGoal, ScoutRoute.Decide(i)); }
        [Fact] public void NotStuckYet_NoTeleport() { var i = Inside(ScoutLeg.ToMain); i.SecondsInLeg = 100f; Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(i)); }

        [Theory]
        [InlineData(ScoutLeg.None)]
        [InlineData(ScoutLeg.ToMain)]
        [InlineData(ScoutLeg.Waiting)]
        [InlineData(ScoutLeg.ToStart)]
        public void Recall_FromAnyLeg_TeleportsHome(ScoutLeg leg) { var i = Inside(leg); i.Trip.RecallActive = true; Assert.Equal(ScoutAction.TeleportHome, ScoutRoute.Decide(i)); }

        [Fact] public void InsideMonster_HoldsBack() { var i = Inside(ScoutLeg.ToMain); i.Trip.NearestMonsterDistance = 3f; Assert.Equal(ScoutAction.HoldBack, ScoutRoute.Decide(i)); }
        [Fact] public void InsideMonster_GaveUp_Flees() { var i = Inside(ScoutLeg.ToMain); i.Trip.NearestMonsterDistance = 3f; i.Trip.GaveUp = true; Assert.Equal(ScoutAction.FleeInside, ScoutRoute.Decide(i)); }
        [Fact] public void OutsideMonster_HoldsBack_AboardNone() { var i = Inside(ScoutLeg.None); i.Trip.InFacility = false; i.Trip.NearestMonsterDistance = 3f; Assert.Equal(ScoutAction.HoldBack, ScoutRoute.Decide(i)); i.Trip.Aboard = true; Assert.Equal(ScoutAction.None, ScoutRoute.Decide(i)); i.Trip.Aboard = false; i.Trip.GaveUp = true; Assert.Equal(ScoutAction.None, ScoutRoute.Decide(i)); }
        [Fact] public void InsideOnCompanyMoon_TeleportsHome() { var i = Inside(ScoutLeg.ToMain); i.Trip.OnCompanyMoon = true; Assert.Equal(ScoutAction.TeleportHome, ScoutRoute.Decide(i)); }

        [Fact] public void PickEntrance_LowestFireExit() => Assert.Equal(1, ScoutRoute.PickEntrance(new[] { 2, 0, 1 }));
        [Fact] public void PickEntrance_SkipsMain() => Assert.Equal(2, ScoutRoute.PickEntrance(new[] { 0, 2, 3 }));
        [Fact] public void PickEntrance_NoFireExit_FallsBackToMain() => Assert.Equal(0, ScoutRoute.PickEntrance(new[] { 0 }));
        [Fact] public void PickEntrance_Empty_FallsBackToMain() => Assert.Equal(0, ScoutRoute.PickEntrance(new int[0]));
    
        [Fact]
        public void LegDistanceOnAnotherLevelIsNoArrival()
        {
            Assert.Equal(float.MaxValue, ScoutRoute.LegDistance(1f, -40f));
            Assert.Equal(1f, ScoutRoute.LegDistance(1f, 0.5f));
        }

        [Fact]
        public void ScoutBelowTheMainEntranceKeepsGoingToMain()
        {
            var i = Inside(ScoutLeg.ToMain);
            i.DistanceToGoal = ScoutRoute.LegDistance(1f, -40f);
            Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(i));
        }
    }

    public class ScoutChirpTests
    {
        [Fact] public void Length_MatchesDuration() => Assert.Equal((int)(ScoutChirp.SampleRate * ScoutChirp.Seconds), ScoutChirp.Samples().Length);
        [Fact] public void Peak_AtOrBelowOne() { float m = 0; foreach (var s in ScoutChirp.Samples()) m = System.Math.Max(m, System.Math.Abs(s)); Assert.InRange(m, 0.1f, 1f); }
        [Fact] public void Aboard_Silent() => Assert.False(ScoutChirp.ShouldPlay(true, false, false, true, false));
        [Fact] public void Outside_Chirps() => Assert.True(ScoutChirp.ShouldPlay(true, false, false, false, false));
        [Fact] public void InFacility_Chirps() { Assert.True(ScoutChirp.ShouldPlay(true, false, true, false, false)); Assert.True(ScoutChirp.ShouldPlay(true, false, true, true, false)); }
        [Fact] public void Aboard_WithChirpOnShip_Chirps() => Assert.True(ScoutChirp.ShouldPlay(true, false, false, true, true));
        [Fact] public void NotScout_Silent() => Assert.False(ScoutChirp.ShouldPlay(false, false, true, false, true));
        [Fact] public void TooBig_Silent() => Assert.False(ScoutChirp.ShouldPlay(true, true, true, false, true));
        [Fact] public void FadesToZero() { var d = ScoutChirp.Samples(); Assert.Equal(0f, d[d.Length - 1]); Assert.Equal(0f, d[0]); }
    }
}
