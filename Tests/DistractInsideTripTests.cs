using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractInsideTripTests
    {
        private static InsideInput Base() => new InsideInput { DoorSize = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true, CrewInside = true, DistanceToDoor = 30f };

        [Fact] public void CrewInside_GoesToDoor() => Assert.Equal(InsideAction.GoToDoor, DistractInsideTrip.Decide(Base()));
        [Fact] public void AtDoor_Enters() { var i = Base(); i.DistanceToDoor = 1f; Assert.Equal(InsideAction.Enter, DistractInsideTrip.Decide(i)); }
        [Fact] public void NobodyInside_StaysOut() { var i = Base(); i.CrewInside = false; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void OutdoorDraw_StaysOut() { var i = Base(); i.HasOutdoorDraw = true; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void TooBig_NeverGoes() { var i = Base(); i.DoorSize = false; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void CompanyMoon_None() { var i = Base(); i.OnCompanyMoon = true; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void WanderOff_None() { var i = Base(); i.SlimesWander = false; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void Recall_StaysOut() { var i = Base(); i.RecallActive = true; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void ShipClosed_StaysOut() { var i = Base(); i.DoorOpen = false; Assert.Equal(InsideAction.None, DistractInsideTrip.Decide(i)); }
        [Fact] public void Inside_WithCrew_Stays() { var i = Base(); i.InFacility = true; Assert.Equal(InsideAction.Stay, DistractInsideTrip.Decide(i)); }
        [Fact] public void Inside_EmptyShortTime_Stays() { var i = Base(); i.InFacility = true; i.CrewInside = false; i.SecondsNoCrew = 3f; Assert.Equal(InsideAction.Stay, DistractInsideTrip.Decide(i)); }
        [Fact] public void Inside_EmptyFiveSeconds_GoesOut() { var i = Base(); i.InFacility = true; i.CrewInside = false; i.SecondsNoCrew = 5f; Assert.Equal(InsideAction.GoOut, DistractInsideTrip.Decide(i)); }
        [Fact] public void Inside_FarFromDoor_WithCrew_Stays() { var i = Base(); i.InFacility = true; i.DistanceToDoor = 450f; Assert.Equal(InsideAction.Stay, DistractInsideTrip.Decide(i)); }
        [Fact] public void Inside_Recall_GoesOut() { var i = Base(); i.InFacility = true; i.RecallActive = true; Assert.Equal(InsideAction.GoOut, DistractInsideTrip.Decide(i)); }
    }
}
