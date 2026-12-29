using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HelperJumpTests
    {
        private static MedicPlayer P(int health, float straight, float route = -1f, bool alive = true, bool inside = false, bool claimed = false, bool small = false)
            => new MedicPlayer { Health = health, Alive = alive, Inside = inside, Straight = straight, Route = route < 0f ? straight : route, Claimed = claimed, TooSmall = small };

        [Fact]
        public void ReasonNamesJobAndTarget()
        {
            Assert.Equal("rescue Vaughn", HelperJump.Reason("rescue", "Vaughn"));
            Assert.Equal("heal Vaughn", HelperJump.Reason("heal", "Vaughn"));
            Assert.Equal("distract Forest Giant", HelperJump.Reason("distract", "Forest Giant"));
        }

        [Fact]
        public void ReachCountsTheJumpRange()
        {
            Assert.True(HelperJump.InReach(120f, 70f, 80f, 80f));
            Assert.False(HelperJump.InReach(120f, 70f, 80f, 0f)); // no jump: the route decides
            Assert.False(HelperJump.InReach(120f, 90f, 80f, 80f));
            Assert.True(HelperJump.InReach(50f, 200f, 80f, 0f));
        }

        [Fact]
        public void MedicPicksAHurtPlayerBelowTheLevel()
        {
            Assert.Equal(-1, MedicCall.Pick(new[] { P(50, 10f), P(100, 10f) }, 50, 80f, 0f)); // 50 is not below 50
            Assert.Equal(0, MedicCall.Pick(new[] { P(49, 10f) }, 50, 80f, 0f));
        }

        [Fact]
        public void MedicSkipsDeadInsideClaimedAndTooSmall()
        {
            var ps = new[] { P(10, 5f, alive: false), P(10, 5f, inside: true), P(10, 5f, claimed: true), P(10, 5f, small: true) };
            Assert.Equal(-1, MedicCall.Pick(ps, 50, 80f, 0f));
        }

        [Fact]
        public void MedicTakesTheMostHurtThenTheNearest()
        {
            Assert.Equal(1, MedicCall.Pick(new[] { P(40, 5f), P(10, 30f), P(10, 60f) }, 50, 80f, 0f));
            Assert.Equal(2, MedicCall.Pick(new[] { P(10, 30f), P(10, 60f), P(10, 20f) }, 50, 80f, 0f));
        }

        [Fact]
        public void MedicReachesByJumpOnly()
        {
            var far = new[] { P(10, 70f, route: 140f) };
            Assert.Equal(-1, MedicCall.Pick(far, 50, 80f, 0f));
            Assert.Equal(0, MedicCall.Pick(far, 50, 80f, 80f));
        }

        [Fact]
        public void MedicDecides()
        {
            var i = new MedicInput { HasTarget = true, Alive = true, Health = 20, Level = 50, StayBesideSeconds = 30f };
            Assert.Equal(MedicStep.None, MedicCall.Decide(new MedicInput()));
            Assert.Equal(MedicStep.Go, MedicCall.Decide(i));
            i.Beside = true;
            Assert.Equal(MedicStep.Wait, MedicCall.Decide(i));
            i.SecondsBeside = 30f;
            Assert.Equal(MedicStep.Done, MedicCall.Decide(i));
            i.SecondsBeside = 0f; i.Health = 50;
            Assert.Equal(MedicStep.Done, MedicCall.Decide(i));
            i.Health = 20; i.Alive = false;
            Assert.Equal(MedicStep.Done, MedicCall.Decide(i));
            i.Alive = true; i.Inside = true;
            Assert.Equal(MedicStep.Done, MedicCall.Decide(i));
            i.Inside = false; i.TooSmall = true;
            Assert.Equal(MedicStep.Done, MedicCall.Decide(i));
        }

        [Fact]
        public void BesideRingNeverHasTheCentreAndNearestFirst()
        {
            var ring = HelperJump.BesideRing((50f, 0f), (0f, 0f), 1f);
            Assert.NotEmpty(ring);
            Assert.All(ring, p => Assert.InRange(DistractRoute.Dist(p, (50f, 0f)), 1.9f, 2.8f));
            Assert.DoesNotContain(ring, p => DistractRoute.Dist(p, (50f, 0f)) < 0.5f);
            for (int k = 1; k < ring.Count; k++)
                Assert.True(DistractRoute.Dist(ring[k - 1], (0f, 0f)) <= DistractRoute.Dist(ring[k], (0f, 0f)) + 0.001f);
        }

        [Fact]
        public void DistractMetersClearsTheReach()
        {
            Assert.Equal(DistractRoute.SafeMeters, HelperJump.DistractMeters(2f, 1f));
            Assert.Equal(20f + 1f + 4f, HelperJump.DistractMeters(20f, 1f));
        }

        [Fact]
        public void DistractRingStaysOffTheChaseLineAndCrew()
        {
            var monster = (100f, 0f);
            var player = (60f, 0f);
            var ship = (0f, 0f);
            var players = new[] { player };
            var ring = HelperJump.DistractRing(monster, player, players, ship, 14f, 40f);
            Assert.NotEmpty(ring);
            foreach (var s in ring)
            {
                Assert.True(DistractRoute.Dist(s, monster) >= 13.9f); // out of its reach
                Assert.True((s.Item1 - monster.Item1) * (player.Item1 - monster.Item1) + (s.Item2 - monster.Item2) * (player.Item2 - monster.Item2) <= 0f); // not between
                Assert.True(DistractRoute.CrewDistance(s, players, ship) >= DistractRoute.SafeMeters);
            }
            Assert.True(ring[0].Item1 > monster.Item1); // far side first
        }

        [Fact]
        public void DistractOkRefusesASpotInsideTheReachOrBetween()
        {
            var monster = (100f, 0f);
            var player = (60f, 0f);
            var players = new[] { player };
            Assert.False(HelperJump.DistractOk((105f, 0f), monster, player, players, (0f, 0f), 14f, 40f)); // inside its reach
            Assert.False(HelperJump.DistractOk((86f, 0f), monster, player, players, (0f, 0f), 14f, 40f)); // between
            Assert.True(HelperJump.DistractOk((114f, 0f), monster, player, players, (0f, 0f), 14f, 40f));
        }

        [Fact]
        public void DistractPickTakesAFarChaseByJumpOnly()
        {
            var chase = new DistractMonster { Name = "ForestGiant", Alive = true, Outside = true, Pos = (70f, 0f), Chasing = true, Speed = 10f };
            var calm = chase; calm.Chasing = false;
            var ig = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnored);
            var none = SlimeCombat.ParseNames("");
            var players = new[] { (65f, 0f) };
            int Pick(DistractMonster m, float reach) => DistractRoute.PickTarget(new[] { m }, players, null, (0f, 0f), 0f, true, 40f, ig, none, null, reach);
            Assert.Equal(-1, Pick(chase, 0f));
            Assert.Equal(0, Pick(chase, 80f));
            Assert.Equal(-1, Pick(calm, 80f));
            chase.Pos = (90f, 0f);
            Assert.Equal(-1, Pick(chase, 80f));
        }

        [Fact]
        public void RescueGoesByStraightLineWhenJumpReaches()
        {
            var c = new RescueCandidate { OnGround = true, RouteOk = true, Distance = 120f, Straight = 70f, JumpReach = 80f, SpiderDistance = 999f };
            Assert.Equal(RescueSkip.Goes, RescueRules.Explain(c, 80f, 10f));
            c.JumpReach = 0f;
            Assert.Equal(RescueSkip.OutOfRange, RescueRules.Explain(c, 80f, 10f));
        }

        [Fact]
        public void RescueArrivesBesideTheCocoonByBodyRadius()
        {
            float d = RescueRoute.ArriveRadius + 1.5f;
            var i = new RescueInput
            {
                HasTarget = true, DistanceToGoal = d, BodyRadius = 0f, RescueSeconds = 5f,
                Trip = new LanternInput { GoesInside = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true, NearestMonsterDistance = 100f, TurnBackDistance = 8f, DistanceToDoor = 30f },
            };
            Assert.Equal(RescueAction.GoToTarget, RescueRoute.Decide(i));
            i.BodyRadius = 1.5f;
            Assert.Equal(RescueAction.Wait, RescueRoute.Decide(i));
        }
    }
}
