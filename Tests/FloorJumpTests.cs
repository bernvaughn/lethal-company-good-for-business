using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FloorJumpTests
    {
        private static readonly (float x, float y, float z) From = (0f, 5f, 0f);
        private static List<(float x, float y, float z)> Cands() => new List<(float, float, float)>
        {
            (0.5f, 0f, 0f),   // too close
            (2f, 5f, 0f),     // same floor
            (2f, 0f, 0f),     // ok, far from the goal
            (2.5f, 0f, 2.5f), // ok, near the goal
            (9f, 0f, 0f),     // too far
        };

        [Fact] public void RouteLeadsDown_OnlyForAFloorBelow()
        {
            Assert.True(FloorJump.RouteLeadsDown(5f, 0f));
            Assert.False(FloorJump.RouteLeadsDown(5f, 4.5f));
        }

        [Fact] public void Pick_TakesTheLandingNearestTheGoal_SkippingSameFloorTooCloseAndTooFar()
        {
            Assert.Equal(3, FloorJump.Pick(Cands(), From, (2.5f, 3f), _ => true));
        }

        [Fact] public void Pick_SkipsLandingsTheCheckRefuses_PlayerSlimeFurnitureOrBlockedArc()
        {
            Assert.Equal(2, FloorJump.Pick(Cands(), From, (2.5f, 3f), c => c.z < 1f));
            Assert.Equal(-1, FloorJump.Pick(Cands(), From, (2.5f, 3f), _ => false));
        }

        [Fact] public void Pick_NoLandingBelow_ReturnsMinusOne() =>
            Assert.Equal(-1, FloorJump.Pick(new List<(float, float, float)> { (2f, 5f, 0f) }, From, (0f, 0f), _ => true));

        [Fact] public void Arc_ClearsAOneMetreRailNearTheStart()
        {
            float peak = FloorJump.Peak(5f);
            Assert.True(FloorJump.ArcHeight(0.25f, peak) > 1.2f);
            Assert.Equal(0f, FloorJump.ArcHeight(1f, peak), 3);
        }
    }
}
