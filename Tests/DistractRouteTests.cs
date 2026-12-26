using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractRouteTests
    {
        private static readonly ISet<string> List = SlimeCombat.ParseNames("MouthDog,ForestGiant");
        private static DistractMonster M(string name, float x, float z, bool alive = true, bool outside = true)
            => new DistractMonster { Name = name, Alive = alive, Outside = outside, Pos = (x, z) };
        private static readonly (float x, float z)[] NoPlayers = new (float, float)[0];

        [Fact]
        public void TargetIsListedAliveOutdoorAndInRange()
        {
            var ms = new[] { M("Hoarding bug", 5, 0), M("MouthDog", 10, 0, alive: false), M("ForestGiant", 10, 0, outside: false), M("MouthDog", 60, 0), M("ForestGiant", 30, 0) };
            Assert.Equal(4, DistractRoute.PickTarget(ms, new[] { (0f, 0f) }, null, 40f, List));
            Assert.Equal(-1, DistractRoute.PickTarget(ms, new[] { (0f, 0f) }, null, 20f, List));
        }

        [Fact]
        public void NearestToTheCrewWinsAndTheShipCounts()
        {
            var ms = new[] { M("MouthDog", 30, 0), M("ForestGiant", 0, 20) };
            Assert.Equal(1, DistractRoute.PickTarget(ms, new[] { (0f, 0f) }, null, 40f, List));
            Assert.Equal(0, DistractRoute.PickTarget(ms, NoPlayers, (30f, 5f), 40f, List));
            Assert.Equal(-1, DistractRoute.PickTarget(ms, NoPlayers, null, 40f, List));
        }

        [Fact]
        public void DistractsListControlsTheTarget()
        {
            var ms = new[] { M("MouthDog", 10, 0), M("ForestGiant", 12, 0) };
            var onlyGiant = SlimeCombat.ParseNames("forestgiant");
            Assert.Equal(1, DistractRoute.PickTarget(ms, new[] { (0f, 0f) }, null, 40f, onlyGiant));
            Assert.Equal(-1, DistractRoute.PickTarget(ms, new[] { (0f, 0f) }, null, 40f, SlimeCombat.ParseNames("")));
        }

        [Fact]
        public void HopAwayIsNeverCloserToAPlayerOrTheShip()
        {
            var players = new[] { (0f, 0f) };
            var ship = ((float, float)?)(2f, 0f);
            var cands = new List<(float x, float z)> { (14, 0), (16, 3), (20, 0), (13, 6) };
            Assert.True(DistractRoute.PickAwayHop((15, 0), (30, 0), players, ship, cands, 12f, out var spot));
            Assert.Equal((20f, 0f), spot);
            foreach (var c in new[] { (14f, 0f), (13f, 6f) })
                Assert.False(DistractRoute.IsSafeHop((15, 0), (30, 0), players, ship, c, 12f));
        }

        [Fact]
        public void SpotNearAPlayerIsDroppedEvenWhenFartherThanNow()
        {
            var players = new[] { (0f, 0f), (30f, 0f) };
            Assert.False(DistractRoute.IsSafeHop((10, 0), null, players, null, (25, 0), 12f));
        }

        [Fact]
        public void MonsterPathPastAPlayerIsDropped()
        {
            var players = new[] { (20f, 5f) };
            // the spot is far from the player, but the monster's line to it passes 5 m from the player
            Assert.False(DistractRoute.IsSafeHop((40, 40), (0, 0), players, null, (40, 0), 12f));
            Assert.True(DistractRoute.IsSafeHop((40, 40), (0, 40), players, null, (40, 40), 12f));
        }

        [Fact]
        public void HoldsWhenBoxedIn()
        {
            var players = new[] { (0f, 0f) };
            var cands = new List<(float x, float z)> { (13, 0), (10, 5), (0, 12) };
            Assert.False(DistractRoute.PickAwayHop((15, 0), null, players, null, cands, 12f, out _));
            Assert.False(DistractRoute.PickAwayHop((15, 0), null, players, null, new List<(float x, float z)>(), 12f, out _));
        }

        [Fact]
        public void ShipRuleAloneDropsAShipwardSpot()
        {
            Assert.False(DistractRoute.IsSafeHop((20, 0), null, NoPlayers, (0, 0), (17, 0), 12f));
            Assert.True(DistractRoute.IsSafeHop((20, 0), null, NoPlayers, (0, 0), (24, 0), 12f));
        }

        [Fact]
        public void HoldSecondsAndSegment()
        {
            Assert.Equal(2.5f, DistractRoute.HoldSeconds("MouthDog"));
            Assert.Equal(3f, DistractRoute.HoldSeconds("forestgiant"));
            Assert.Equal(1f, DistractRoute.SegmentDistance((1, 1), (0, 0), (2, 0)), 3);
            Assert.Equal(2f, DistractRoute.SegmentDistance((4, 0), (0, 0), (2, 0)), 3);
        }

        [Fact]
        public void NoLureNearTheShipOrAPlayer()
        {
            var players = new[] { (0f, 0f) };
            Assert.False(DistractRoute.CanLure((0, 0), (50, 0), players, (0, 0), 12f)); // on the ship
            Assert.False(DistractRoute.CanLure((5, 0), (50, 0), players, null, 12f)); // a player 5 m away
            Assert.False(DistractRoute.CanLure((30, 0), (50, 0), NoPlayers, (25, 0), 12f)); // near the ship
        }

        [Fact]
        public void LureWhenFarAndTheMonsterDoesNotPassAPlayer()
        {
            var players = new[] { (0f, 0f) };
            Assert.True(DistractRoute.CanLure((30, 0), (60, 0), players, (0, 0), 12f));
            Assert.True(DistractRoute.CanLure((30, 0), null, players, (0, 0), 12f));
            // the monster is on the far side of the crew: its line to the slime passes the player
            Assert.False(DistractRoute.CanLure((30, 0), (-30, 0), players, (0, 0), 12f));
        }

        [Fact]
        public void BoxedInSlimeStaysQuiet()
        {
            var players = new[] { (0f, 0f), (4f, 4f) };
            var cands = new List<(float x, float z)> { (3, 0), (0, 6), (-5, 5) };
            Assert.False(DistractRoute.PickAwayHop((2, 2), null, players, (0, 0), cands, 12f, out _));
            Assert.False(DistractRoute.CanLure((2, 2), (40, 0), players, (0, 0), 12f));
        }
    }
}
