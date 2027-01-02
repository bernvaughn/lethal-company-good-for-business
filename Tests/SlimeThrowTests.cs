using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeThrowTests
    {
        private static readonly IReadOnlyList<(float x, float z)> None = new List<(float x, float z)>();

        private static bool NoneBlocked(float x, float z) => false;

        [Theory]
        [InlineData(true, true, true, true, ThrowFrom.Doorway)]
        [InlineData(false, true, true, true, ThrowFrom.ThroughDoor)]
        [InlineData(false, true, false, true, ThrowFrom.OverHull)]
        [InlineData(false, false, true, true, ThrowFrom.OverHull)]
        [InlineData(true, false, true, true, ThrowFrom.OverHull)]
        [InlineData(true, true, true, false, ThrowFrom.OverHull)]
        [InlineData(true, true, false, true, ThrowFrom.Doorway)]
        public void Decide_Table(bool zone, bool open, bool line, bool spot, ThrowFrom want) =>
            Assert.Equal(want, SlimeThrow.Decide(zone, open, line, spot));

        [Fact]
        public void DoorwayZone_NeedsTheDeckAndTheDistance()
        {
            Assert.True(SlimeThrow.InDoorwayZone(1.5f + 0.6f, 0.6f, true));
            Assert.False(SlimeThrow.InDoorwayZone(1.5f + 0.7f, 0.6f, true));
            Assert.False(SlimeThrow.InDoorwayZone(0.5f, 0.6f, false));
        }

        [Fact]
        public void DoorwayGoal_IsTheThresholdOrJustInsideIt()
        {
            Assert.Equal((4f, 2f), SlimeThrow.DoorwayGoal(4f, 2f, 1f, 0f));
            Assert.Equal((3f, 2f), SlimeThrow.DoorwayGoal(4f, 2f, 1f, 0f, 1f));
        }

        [Fact]
        public void AboardGoal_IsRetargetedOnlyForADoorSizeCarrierOnTheGround()
        {
            Assert.True(SlimeThrow.RetargetsAboardGoal(true, false, false, true));
            Assert.False(SlimeThrow.RetargetsAboardGoal(true, true, false, true));
            Assert.False(SlimeThrow.RetargetsAboardGoal(true, false, true, true));
            Assert.False(SlimeThrow.RetargetsAboardGoal(false, false, false, true));
            Assert.False(SlimeThrow.RetargetsAboardGoal(true, false, false, false));
            Assert.True(CarrierJump.IsCarryHome(CarrierJump.Reason(CarrierLeg.CarryHome, "2 items")));
            Assert.False(CarrierJump.IsCarryHome(CarrierJump.Reason(CarrierLeg.Fetch, "x")));
        }

        [Fact]
        public void PickSpot_RejectsTheDoorLane()
        {
            var keep = new ShipStackSpot();
            keep.SetLane(0f, 0f, 6f, 0f);
            var c = new List<(float x, float z)> { (1.2f, 0f), (1.8f, 0.5f), (2.4f, 2.0f) };
            int i = SlimeThrow.PickSpot(c, (x, z) => keep.Blocked(x, z, SlimeThrow.ItemRadius), None, None, None);
            Assert.Equal(2, i);
        }

        [Fact]
        public void PickSpot_RejectsStations()
        {
            var keep = new ShipStackSpot();
            keep.AddStation(2f, 2f);
            var c = new List<(float x, float z)> { (2f, 2f), (2.5f, 2.2f), (5f, 5f) };
            Assert.Equal(2, SlimeThrow.PickSpot(c, (x, z) => keep.Blocked(x, z, SlimeThrow.ItemRadius), None, None, None));
        }

        [Fact]
        public void PickSpot_KeepsAnEdgeGapFromItemsAndUsedSpots()
        {
            var items = new List<(float x, float z)> { (0f, 0f) };
            var used = new List<(float x, float z)> { (5f, 0f) };
            float min = 2f * SlimeThrow.ItemRadius + SlimeThrow.EdgeGap;
            var c = new List<(float x, float z)> { (min - 0.05f, 0f), (5f + min - 0.05f, 0f), (min + 0.05f, 3f) };
            Assert.Equal(2, SlimeThrow.PickSpot(c, NoneBlocked, items, used, None));
        }

        [Fact]
        public void PickSpot_KeepsClearOfPlayers()
        {
            var players = new List<(float x, float z)> { (1f, 1f) };
            var c = new List<(float x, float z)> { (1.4f, 1f), (4f, 4f) };
            Assert.Equal(1, SlimeThrow.PickSpot(c, NoneBlocked, None, None, players));
        }

        [Fact]
        public void PickSpot_TakesTheNearestFreeAndThenACrowdedSpotWithoutOverlap()
        {
            var c = new List<(float x, float z)> { (0f, 0f), (1f, 0f), (2f, 0f) };
            var items = new List<(float x, float z)> { (0f, 0f) };
            Assert.Equal(2, SlimeThrow.PickSpot(c, NoneBlocked, items, None, None));
            // A crowded deck: no spot keeps the full gap, so the second pass takes the first that does not overlap.
            var crowded = new List<(float x, float z)> { (0.3f, 0f), (0.8f, 0f) };
            var things = new List<(float x, float z)> { (0f, 0f), (1.5f, 0f) };
            Assert.Equal(1, SlimeThrow.PickSpot(crowded, NoneBlocked, things, None, None));
            // Overlap is never accepted.
            Assert.Equal(-1, SlimeThrow.PickSpot(new List<(float x, float z)> { (0.3f, 0f) }, NoneBlocked, things, None, None));
        }

        [Fact]
        public void PickSpot_NoCandidatesIsMinusOne() => Assert.Equal(-1, SlimeThrow.PickSpot(new List<(float x, float z)>(), NoneBlocked, None, None, None));

        [Fact]
        public void LineNamesKindItemPlaceAndSpot()
        {
            Assert.Equal("Porter Slime: throws Belt bag from the doorway to ship-local (-5.78, 0.01, -6.49)",
                SlimeThrow.Line("Porter", "Belt bag", ThrowFrom.Doorway, -5.78f, 0.01f, -6.49f));
            Assert.Contains("from outside, through the door", SlimeThrow.Line("Scavenger", "x", ThrowFrom.ThroughDoor, 0f, 0f, 0f));
            Assert.Contains("from outside, over the hull", SlimeThrow.Line("Forager", "x", ThrowFrom.OverHull, 0f, 0f, 0f));
        }

        [Fact]
        public void TallyCountsByPlaceAndResets()
        {
            var t = new SlimeThrow.ThrowTally();
            t.Count(ThrowFrom.Doorway); t.Count(ThrowFrom.Doorway); t.Count(ThrowFrom.OverHull);
            Assert.Equal("Slime throws: from the doorway 2, through the door 0, over the hull 1", t.Line());
            t.Reset();
            Assert.Equal(0, t.Total);
        }

        [Fact]
        public void TimingUsesTheAgreedConstants()
        {
            Assert.Equal(PorterStuck.OtherApproachSeconds, SlimeThrow.ReachSeconds);
            Assert.Equal(CargoSpit.GapSeconds, SlimeThrow.GapSeconds);
        }
    }
}
