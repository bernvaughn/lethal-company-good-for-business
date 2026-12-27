using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LanternTripTests
    {
        private static LanternInput Base() => new LanternInput
        {
            IsLantern = true, GoesInside = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true,
            DistanceToDoor = 30f, NearestMonsterDistance = 100f, TurnBackDistance = 10f,
        };

        [Fact] public void FarFromDoor_GoesToDoor() => Assert.Equal(LanternAction.GoToDoor, LanternTrip.Decide(Base()));
        [Fact] public void AtDoor_Enters() { var i = Base(); i.DistanceToDoor = 1f; Assert.Equal(LanternAction.Enter, LanternTrip.Decide(i)); }
        [Fact] public void StuckTooLong_Unwatched_JumpsToDoor() { var i = Base(); i.SecondsGoingToDoor = 91f; Assert.Equal(LanternAction.TeleportToDoor, LanternTrip.Decide(i)); }
        [Fact] public void StuckTooLong_AboardWithRoute_NeverJumps() { var i = Base(); i.SecondsGoingToDoor = 500f; i.AboardWithRoute = true; Assert.Equal(LanternAction.GoToDoor, LanternTrip.Decide(i)); }
        [Fact] public void AboardWithRoute_NoProgress_Unwatched_JumpsAsFallback() { var i = Base(); i.SecondsGoingToDoor = 100f; i.AboardWithRoute = true; i.NoProgressSeconds = 95f; Assert.Equal(LanternAction.TeleportToDoor, LanternTrip.Decide(i)); }
        [Fact] public void AboardWithRoute_NoProgress_Watched_KeepsTrying() { var i = Base(); i.SecondsGoingToDoor = 100f; i.AboardWithRoute = true; i.NoProgressSeconds = 95f; i.PlayerNearby = true; Assert.Equal(LanternAction.GoToDoor, LanternTrip.Decide(i)); }
        [Fact] public void AboardWithRoute_Progressing_NeverJumps() { var i = Base(); i.SecondsGoingToDoor = 500f; i.AboardWithRoute = true; i.NoProgressSeconds = 10f; Assert.Equal(LanternAction.GoToDoor, LanternTrip.Decide(i)); }
        [Fact] public void StuckTooLong_Watched_KeepsTrying() { var i = Base(); i.SecondsGoingToDoor = 91f; i.PlayerNearby = true; Assert.Equal(LanternAction.GoToDoor, LanternTrip.Decide(i)); }
        [Fact] public void NotStuck_NeverJumps() { var i = Base(); i.SecondsGoingToDoor = 30f; Assert.Equal(LanternAction.GoToDoor, LanternTrip.Decide(i)); }
        [Fact] public void NotLantern_None() { var i = Base(); i.IsLantern = false; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void CompanyMoon_None() { var i = Base(); i.OnCompanyMoon = true; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void NotLanded_None() { var i = Base(); i.ShipLanded = false; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void DoorsClosed_None() { var i = Base(); i.DoorOpen = false; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void DoorMissing_None() { var i = Base(); i.DoorsFound = false; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void GoesInsideOff_None() { var i = Base(); i.GoesInside = false; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void MonsterNearOutside_HoldsBack() { var i = Base(); i.NearestMonsterDistance = 3f; Assert.Equal(LanternAction.HoldBack, LanternTrip.Decide(i)); }
        [Fact] public void MonsterNearOutside_AboardOrGaveUp_None() { var i = Base(); i.NearestMonsterDistance = 3f; i.Aboard = true; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); i.Aboard = false; i.GaveUp = true; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void InsideRoute_Monster_HoldsBackUnlessGaveUp() { var i = Base(); i.InFacility = true; i.InsideRoute = true; i.NearestMonsterDistance = 3f; Assert.Equal(LanternAction.HoldBack, LanternTrip.Decide(i)); i.GaveUp = true; Assert.Equal(LanternAction.FleeInside, LanternTrip.Decide(i)); }
        [Fact] public void InsideLeaving_Monster_NotDelayed() { var i = Base(); i.InFacility = true; i.InsideRoute = true; i.LeavingFacility = true; i.NearestMonsterDistance = 3f; Assert.Equal(LanternAction.Wander, LanternTrip.Decide(i)); }
        [Fact] public void RecallOutside_None() { var i = Base(); i.RecallActive = true; Assert.Equal(LanternAction.None, LanternTrip.Decide(i)); }
        [Fact] public void Inside_Wanders() { var i = Base(); i.InFacility = true; Assert.Equal(LanternAction.Wander, LanternTrip.Decide(i)); }
        [Fact] public void InsideRecall_TeleportsHome() { var i = Base(); i.InFacility = true; i.RecallActive = true; Assert.Equal(LanternAction.TeleportHome, LanternTrip.Decide(i)); }
        [Fact] public void InsideMonster_Flees() { var i = Base(); i.InFacility = true; i.NearestMonsterDistance = 3f; Assert.Equal(LanternAction.FleeInside, LanternTrip.Decide(i)); }
        [Fact] public void InsideOnCompanyMoon_TeleportsHome() { var i = Base(); i.InFacility = true; i.OnCompanyMoon = true; Assert.Equal(LanternAction.TeleportHome, LanternTrip.Decide(i)); }
    }
}
