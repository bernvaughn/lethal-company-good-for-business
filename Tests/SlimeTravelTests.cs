using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeTravelTests
    {
        [Theory]
        [InlineData(true, false, true)]
        [InlineData(false, true, true)]
        [InlineData(true, true, true)]
        [InlineData(false, false, false)]
        public void Aboard_Table(bool bounds, bool floor, bool expected) =>
            Assert.Equal(expected, ShipPresence.IsAboard(bounds, floor));

        [Fact] public void NextHopPoint3_CloseCorners_StillGiveAFullHop()
        {
            // The corners are 0.3 m apart on a straight stair. The hop point is a full hop ahead, with the height of the path there.
            var corners = new[] { (0.3f, 0.2f, 0f), (0.6f, 0.4f, 0f), (0.9f, 0.6f, 0f), (3f, 0.6f, 0f) };
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), corners, 0.8f, out var p));
            Assert.Equal(0.8f, p.x, 3);
            Assert.Equal(0.533f, p.y, 2);
        }

        [Fact] public void NextHopPoint3_NearGoal_NeverReturnsTheSlimesOwnSpot()
        {
            // The first node is under the slime. The point must be ahead, not at that node.
            var corners = new[] { (0.1f, 0f, 0f), (0.6f, 0f, 0f), (1.1f, 0f, 0f) };
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), corners, 0.9f, out var p));
            Assert.Equal(0.9f, p.x, 3);
        }

        [Fact] public void NextHopPoint3_FirstCornerBehind_IsSkipped()
        {
            var corners = new[] { (-0.2f, 0f, 0f), (0.5f, 0f, 0f), (1.5f, 0f, 0f) };
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), corners, 0.9f, out var p));
            Assert.True(p.x > 0.5f);
        }

        [Fact] public void NextHopPoint3_StopsAtASharpTurn_AfterAMinimumHop()
        {
            var corners = new[] { (0.6f, 0f, 0f), (0.6f, 0f, 3f) };
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), corners, 0.9f, out var p));
            Assert.Equal(0.6f, p.x, 3);
            Assert.Equal(0f, p.z, 3);
        }

        [Fact] public void NextHopPoint3_PathEnd_IsTheLastCorner()
        {
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), new[] { (0.6f, 1f, 0f) }, 0.9f, out var p));
            Assert.Equal(0.6f, p.x, 3);
            Assert.Equal(1f, p.y, 3);
        }

        [Fact] public void NextHopPoint3_FarCorner_CutsToMaxHop_WithHeight()
        {
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), new[] { (4f, 2f, 0f) }, 1f, out var p));
            Assert.Equal(1f, p.x, 3);
            Assert.Equal(0.5f, p.y, 3);
        }

        [Fact] public void NextHopPoint3_NothingLeft_ReturnsFalse() =>
            Assert.False(SlimeTravel.NextHopPoint3((0f, 0f, 0f), new[] { (0f, 5f, 0f) }, 1f, out _));

        [Fact] public void GoalOnAnotherDeck_IsNotReachedFromBelow()
        {
            var plan = new TravelPlan();
            plan.SetGoal((1f, 1f), false);
            plan.HopLanded((1f, 1f), 5f, sameLevel: false);
            Assert.Equal(TravelMode.Travelling, plan.Mode);
            plan.HopLanded((1f, 1f), 5f);
            Assert.Equal(TravelMode.Resting, plan.Mode);
        }

        [Fact] public void ShipSpot_IsInsideBox_AwayFromDoor_AndFar()
        {
            var rng = new Random(1);
            for (int i = 0; i < 50; i++)
            {
                Assert.True(SlimeTravel.PickShipSpot((5f, 5f), (0f, 0f), (10f, 10f), 1f, 2f, (0f, 5f), 1.5f, rng, out var s));
                Assert.InRange(s.x, 1f, 9f);
                Assert.InRange(s.z, 1f, 9f);
                Assert.True(Math.Abs(s.x - 5f) >= 0f && (s.x - 5f) * (s.x - 5f) + (s.z - 5f) * (s.z - 5f) >= 4f);
                Assert.True(s.x * s.x + (s.z - 5f) * (s.z - 5f) > 1.5f * 1.5f);
            }
        }

        [Fact] public void ShipSpot_TinyBox_Fails() =>
            Assert.False(SlimeTravel.PickShipSpot((0f, 0f), (0f, 0f), (1f, 1f), 1f, 0f, null, 0f, new Random(1), out _));

        [Fact] public void NextHop_Straight_StopsAtMaxHop()
        {
            Assert.True(SlimeTravel.NextHopPoint((0f, 0f), new[] { (10f, 0f) }, 0.8f, out var p));
            Assert.Equal(0.8f, p.x, 3);
            Assert.Equal(0f, p.z, 3);
        }

        [Fact] public void NextHop_StopsAtNearCorner()
        {
            Assert.True(SlimeTravel.NextHopPoint((0f, 0f), new[] { (0.5f, 0f), (0.5f, 5f) }, 0.8f, out var p));
            Assert.Equal((0.5f, 0f), p);
        }

        [Fact] public void NextHop_SkipsReachedCorner()
        {
            Assert.True(SlimeTravel.NextHopPoint((0f, 0f), new[] { (0f, 0f), (0f, 5f) }, 0.8f, out var p));
            Assert.Equal(0.8f, p.z, 3);
        }

        [Fact] public void NextHop_NoPath_False() =>
            Assert.False(SlimeTravel.NextHopPoint((0f, 0f), Array.Empty<(float, float)>(), 0.8f, out _));

        [Fact] public void Plan_RestThenDestination()
        {
            var plan = new TravelPlan();
            plan.Rest(2f);
            Assert.Equal(TravelEvent.None, plan.Tick(1f));
            Assert.Equal(TravelEvent.NeedDestination, plan.Tick(1.5f));
        }

        [Fact] public void Plan_TravelsInHops_ThenRests()
        {
            var plan = new TravelPlan();
            plan.SetGoal((3f, 0f), false);
            Assert.Equal(TravelEvent.NeedHop, plan.Tick(0.1f));
            plan.HopStarted();
            Assert.Equal(TravelEvent.None, plan.Tick(5f));
            plan.HopLanded((1f, 0f), 4f);
            Assert.Equal(TravelMode.Travelling, plan.Mode);
            Assert.Equal(TravelEvent.None, plan.Tick(0.1f));
            Assert.Equal(TravelEvent.NeedHop, plan.Tick(0.5f));
            plan.HopStarted();
            plan.HopLanded((3f, 0f), 4f);
            Assert.Equal(TravelMode.Resting, plan.Mode);
            Assert.Equal(TravelEvent.None, plan.Tick(1f));
        }

        [Fact] public void Plan_GivesUpAfterThreeFailures()
        {
            var plan = new TravelPlan();
            plan.SetGoal((9f, 0f), false);
            plan.HopFailed(2f);
            plan.HopFailed(2f);
            Assert.Equal(TravelMode.Travelling, plan.Mode);
            plan.HopFailed(2f);
            Assert.Equal(TravelMode.Resting, plan.Mode);
        }

        [Fact] public void Plan_ReturnKeepsReturningMode()
        {
            var plan = new TravelPlan();
            plan.SetGoal((9f, 0f), true);
            Assert.Equal(TravelMode.Returning, plan.Mode);
            plan.HopStarted();
            plan.HopLanded((1f, 0f), 2f);
            Assert.Equal(TravelMode.Returning, plan.Mode);
        }

        [Fact] public void Watch_FiresEachEdgeOnce()
        {
            var w = new ShipPhaseWatch();
            Assert.Equal(ShipEdge.None, w.Update(true, false, true, false));
            Assert.Equal(ShipEdge.LandingStart, w.Update(false, false, true, false));
            Assert.Equal(ShipEdge.None, w.Update(false, false, true, false));
            Assert.Equal(ShipEdge.LandingEnd, w.Update(false, true, true, false));
            Assert.Equal(ShipEdge.DoorOpen, w.Update(false, true, false, false));
            Assert.Equal(ShipEdge.TakeOff, w.Update(false, true, false, true));
            Assert.Equal(ShipEdge.None, w.Update(false, true, false, true));
        }
    }
}
