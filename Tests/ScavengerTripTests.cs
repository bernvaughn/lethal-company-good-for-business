using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ScavengerTripTests
    {
        private static ScavengerInput Base(ScavPhase phase) => new ScavengerInput
        {
            Phase = phase, ShipLanded = true, HasCandidate = true, TargetAvailable = true, RouteOk = true, ReachSeconds = 20f
        };

        [Fact]
        public void NoOutsideRoute_SwitchesOnlyWhenTheBodyNowLiesInside()
        {
            Assert.True(ScavengerTrip.AfterNoRoute(false, true));
            Assert.False(ScavengerTrip.AfterNoRoute(false, false));
            Assert.False(ScavengerTrip.AfterNoRoute(true, true));
        }

        [Fact]
        public void GrownCanClaimAnInsideDeathWithoutLosingAnOlderOutsideDeath()
        {
            var deaths = new DeathQueue();
            deaths.Add(4, 1f);
            deaths.Add(5, 2f);
            deaths.Add(6, 3f);
            Assert.Equal(5, deaths.Next(id => id != 4));
            deaths.Remove(5);
            Assert.Equal(4, deaths.Next());
            Assert.Equal(-1, deaths.Next(id => id == 5));
        }

        [Fact]
        public void Idle_StaysOnTheCompanyMoon()
        {
            var i = Base(ScavPhase.Idle);
            Assert.Equal(ScavAction.GoToTarget, ScavengerTrip.Decide(i));
            i.OnCompanyMoon = true;
            Assert.Equal(ScavAction.Stay, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void RunningTrip_IgnoresTheCompanyFlag()
        {
            var i = Base(ScavPhase.ToTarget);
            var before = ScavengerTrip.Decide(i);
            i.OnCompanyMoon = true;
            Assert.Equal(before, ScavengerTrip.Decide(i));
        }

        [Theory]
        [InlineData(0, false, true)] [InlineData(1, false, false)] [InlineData(0, true, false)] [InlineData(2, true, false)]
        public void LoadGone_OnlyWhenNothingIsLeft(int items, bool player, bool gone)
            => Assert.Equal(gone, ScavengerTrip.LoadGone(items, player));

        [Fact]
        public void Idle_StartsWhenLandedWithRoute()
        {
            Assert.Equal(ScavAction.GoToTarget, ScavengerTrip.Decide(Base(ScavPhase.Idle)));
        }

        [Fact]
        public void Idle_NoRouteStaysAndSaysSo()
        {
            var i = Base(ScavPhase.Idle); i.RouteOk = false;
            Assert.Equal(ScavAction.NoRoute, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void Idle_StaysWhenNothingQueuedShipGoneOrMonsterNear()
        {
            var a = Base(ScavPhase.Idle); a.HasCandidate = false;
            var b = Base(ScavPhase.Idle); b.ShipLanded = false;
            var c = Base(ScavPhase.Idle); c.MonsterNear = true;
            var d = Base(ScavPhase.Idle); d.RecallActive = true;
            foreach (var i in new[] { a, b, c, d }) Assert.Equal(ScavAction.Stay, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void Outside_WalksThenTakes()
        {
            var i = Base(ScavPhase.ToTarget);
            Assert.Equal(ScavAction.GoToTarget, ScavengerTrip.Decide(i));
            i.AtTarget = true;
            Assert.Equal(ScavAction.Take, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void Inside_WaitsAtDoorThenReachesThenTakes()
        {
            var i = Base(ScavPhase.ToTarget); i.TargetInside = true;
            Assert.Equal(ScavAction.GoToTarget, ScavengerTrip.Decide(i));
            i.AtTarget = true;
            Assert.Equal(ScavAction.StartReach, ScavengerTrip.Decide(i));
            i.Phase = ScavPhase.Reach; i.ReachElapsed = 5f;
            Assert.Equal(ScavAction.KeepReaching, ScavengerTrip.Decide(i));
            i.ReachElapsed = 20f;
            Assert.Equal(ScavAction.Take, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void NoBody_StillMakesTheTripForItems()
        {
            Assert.False(ScavengerLoad.FetchBody(false, false));
            Assert.False(ScavengerLoad.FetchBody(true, true));
            Assert.True(ScavengerLoad.FetchBody(true, false));
            // The trip itself is the same as with a body: the target is the place of death.
            var i = Base(ScavPhase.ToTarget); i.AtTarget = true;
            Assert.Equal(ScavAction.Take, ScavengerTrip.Decide(i));
            Assert.Equal("no body, 2 items", ScavengerLoad.Describe(false, false, 2));
        }

        [Fact]
        public void TakeOff_DuringTripAbortsOrDeliversTheLoad()
        {
            foreach (var p in new[] { ScavPhase.ToTarget, ScavPhase.Reach })
            {
                var i = Base(p); i.RecallActive = true;
                Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(i));
                i = Base(p); i.ShipLanded = false;
                Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(i));
            }
            var carry = Base(ScavPhase.Carry); carry.RecallActive = true;
            Assert.Equal(ScavAction.PulledAboard, ScavengerTrip.Decide(carry));
        }

        [Fact]
        public void Carry_StuckNearTheShipUsesTheSharedFallback()
        {
            var i = Base(ScavPhase.Carry);
            i.StuckSeconds = 3f;
            Assert.Equal(ScavAction.CarryOn, ScavengerTrip.Decide(i));
            i.StuckSeconds = PorterStuck.OtherApproachSeconds;
            Assert.Equal(ScavAction.Unstick, ScavengerTrip.Decide(i));
            i.AtDeliver = true;
            Assert.Equal(ScavAction.Deliver, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void SlimeDies_DuringTripDropsLoadOrAborts()
        {
            var carry = Base(ScavPhase.Carry); carry.SlimeDead = true;
            Assert.Equal(ScavAction.Drop, ScavengerTrip.Decide(carry));
            var reach = Base(ScavPhase.Reach); reach.SlimeDead = true;
            Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(reach));
            var idle = Base(ScavPhase.Idle); idle.SlimeDead = true;
            Assert.Equal(ScavAction.Stay, ScavengerTrip.Decide(idle));
        }

        [Fact]
        public void Flee_DropsTheBody()
        {
            var carry = Base(ScavPhase.Carry); carry.Fleeing = true;
            Assert.Equal(ScavAction.Drop, ScavengerTrip.Decide(carry));
        }

        [Fact]
        public void Carry_HopsToShipThenDelivers()
        {
            var carry = Base(ScavPhase.Carry); carry.MonsterNear = true;
            Assert.Equal(ScavAction.CarryOn, ScavengerTrip.Decide(carry));
            carry.AtDeliver = true;
            Assert.Equal(ScavAction.Deliver, ScavengerTrip.Decide(carry));
        }

        [Fact]
        public void Trip_TurnsBackForMonstersOrLostTarget()
        {
            var a = Base(ScavPhase.ToTarget); a.MonsterNear = true;
            var b = Base(ScavPhase.ToTarget); b.TargetAvailable = false;
            Assert.Equal(ScavAction.HoldBack, ScavengerTrip.Decide(a));
            a.GaveUp = true;
            Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(a));
            Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(b));
        }

        [Fact]
        public void HaulRangeDefaultsFollowTheSuperJumpLimits()
        {
            Assert.Equal(350f, ScavengerTrip.DefaultHaulRangeMeters);
            Assert.Equal(500f, ScavengerTrip.DefaultHaulRangeMetersTooBig);
            Assert.Equal(350f, ScavengerTrip.RangeFor(false, 350f, 500f));
            Assert.Equal(500f, ScavengerTrip.RangeFor(true, 350f, 500f));
            var bodies = new List<ScavengerTrip.Body> { new ScavengerTrip.Body { Id = 7, X = 62 }, new ScavengerTrip.Body { Id = 8, X = 450 } };
            Assert.Equal(7, ScavengerTrip.PickBody(bodies, 0, 0, 0, ScavengerTrip.DefaultHaulRangeMeters, 0, 0, 0));
            Assert.Equal(8, ScavengerTrip.PickBody(bodies, 0, 0, 0, ScavengerTrip.DefaultHaulRangeMetersTooBig, 400, 0, 0));
        }

        [Fact]
        public void PickBody_NearestFreeOutsideInRange()
        {
            var bodies = new List<ScavengerTrip.Body>
            {
                new ScavengerTrip.Body { Id = 1, X = 10 },
                new ScavengerTrip.Body { Id = 2, X = 5, Held = true },
                new ScavengerTrip.Body { Id = 3, X = 4, InShip = true },
                new ScavengerTrip.Body { Id = 4, X = 100 },
                new ScavengerTrip.Body { Id = 5, X = 20 },
            };
            Assert.Equal(1, ScavengerTrip.PickBody(bodies, 0, 0, 0, 60f, 0, 0, 0));
            Assert.Equal(5, ScavengerTrip.PickBody(bodies, 0, 0, 0, 60f, 25, 0, 0));
            Assert.Equal(-1, ScavengerTrip.PickBody(bodies, 0, 0, 0, 5f, 0, 0, 0));
            Assert.Equal(-1, ScavengerTrip.PickBody(new List<ScavengerTrip.Body>(), 0, 0, 0, 60f, 0, 0, 0));
        }

        [Fact]
        public void DeathQueue_OldestFirstOneAtATimeNoDuplicates()
        {
            var q = new DeathQueue();
            q.Add(2, 30f); q.Add(1, 10f); q.Add(1, 50f); q.Add(3, 20f);
            Assert.Equal(3, q.Count);
            Assert.Equal(1, q.Next());
            q.Remove(1);
            Assert.Equal(3, q.Next());
            q.Remove(3);
            Assert.Equal(2, q.Next());
            q.Clear();
            Assert.Equal(-1, q.Next());
        }

        [Fact]
        public void PickBody_PassesOverSkippedBody()
        {
            var list = new List<ScavengerTrip.Body>
            {
                new ScavengerTrip.Body { Id = 0, X = 1f, Skip = true },
                new ScavengerTrip.Body { Id = 1, X = 9f },
            };
            Assert.Equal(1, ScavengerTrip.PickBody(list, 0f, 0f, 0f, 60f, 0f, 0f, 0f));
        }

        [Fact]
        public void LeftWhy_Reasons()
        {
            var b = new ScavengerTrip.Body();
            Assert.Equal("held", ScavengerTrip.LeftWhy(new ScavengerTrip.Body { Held = true }, 1f, 60f, false, 0f, null));
            Assert.Equal("in the ship", ScavengerTrip.LeftWhy(new ScavengerTrip.Body { InShip = true }, 1f, 60f, false, 0f, null));
            Assert.Equal("inside the facility", ScavengerTrip.LeftWhy(new ScavengerTrip.Body { Inside = true }, 1f, 60f, false, 0f, null));
            Assert.Equal("out of haul range (70 m, limit 60 m)", ScavengerTrip.LeftWhy(b, 70f, 60f, false, 0f, null));
            Assert.Equal("claimed by another Scavenger", ScavengerTrip.LeftWhy(b, 5f, 60f, true, 0f, null));
            Assert.Equal("tried and failed, retry in 12 s", ScavengerTrip.LeftWhy(b, 5f, 60f, false, 12f, null));
            Assert.Equal(TurretItemRules.WaitReason, ScavengerTrip.LeftWhy(new ScavengerTrip.Body { Skip = true }, 5f, 60f, false, 0f, TurretItemRules.WaitReason));
            Assert.Null(ScavengerTrip.LeftWhy(b, 5f, 60f, false, 0f, null));
            Assert.Equal("leaves Baboon hawk: held.", ScavengerTrip.SkipLine("Baboon hawk", "held"));
        }

        [Fact]
        public void BodyInFire_IsSkippedAndNeverPicked_ThenPickedWhenTheTurretIsOff()
        {
            var covered = TurretItemRules.Decide(new TurretItemFacts { Covered = true });
            Assert.Equal(TurretItemAction.Wait, covered.Action);
            var list = new[] { new ScavengerTrip.Body { Id = 0, X = 5f, Skip = covered.Action == TurretItemAction.Wait } };
            Assert.Equal(-1, ScavengerTrip.PickBody(list, 0f, 0f, 0f, 60f, 0f, 0f, 0f));
            Assert.Equal(TurretItemRules.WaitReason, ScavengerTrip.LeftWhy(list[0], 5f, 60f, false, 0f, covered.Reason));
            var off = TurretItemRules.Decide(new TurretItemFacts { Covered = false });
            Assert.Equal(TurretItemAction.Take, off.Action);
            var free = new[] { new ScavengerTrip.Body { Id = 0, X = 5f, Skip = off.Action == TurretItemAction.Wait } };
            Assert.Equal(0, ScavengerTrip.PickBody(free, 0f, 0f, 0f, 60f, 0f, 0f, 0f));
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class BoneMeshTests
    {
        [Fact]
        public void Bones_StayInsideTheBody()
        {
            Assert.NotEmpty(BoneMesh.Bones);
            foreach (var b in BoneMesh.Bones)
            {
                Assert.True(b.Length > 0f && b.Radius > 0f);
                Assert.True(BoneMesh.Reach(b) < 0.8f, "bone pokes out of the body");
            }
        }

        [Fact]
        public void ClassicScavenger_IsBoneWhiteGreyGreen()
        {
            var c = SlimeShape.BodyColor(GoodForBusiness.Core.SlimeType.Scavenger, 0.3f, 0.3f, classic: true);
            Assert.True(c.R > 0.6f && c.G > 0.6f && c.B > 0.55f);
            Assert.True(c.G >= c.R && c.G > c.B, "grey-green tint");
            foreach (var k in new[] { GoodForBusiness.Core.SlimeType.Medic, GoodForBusiness.Core.SlimeType.Scout })
                Assert.NotEqual(c, SlimeShape.BodyColor(k, 0.3f, 0.3f));
        }
    
        [Fact]
        public void Describe_NamesTheBodyItCarries()
        {
            Assert.Equal("1 monster body, 0 items", ScavengerLoad.Describe(false, true, 0));
            Assert.Equal("1 crewmate body, 2 items", ScavengerLoad.Describe(true, false, 2));
            Assert.Equal("1 crewmate body, 1 item", ScavengerLoad.Describe(true, false, 1));
            Assert.DoesNotContain("no body", ScavengerLoad.Describe(false, true, 3));
        }

        private static ScavengerInput Base(ScavPhase phase) => new ScavengerInput
        {
            Phase = phase, ShipLanded = true, HasCandidate = true, TargetAvailable = true, RouteOk = true, ReachSeconds = 20f
        };

        private static ScavengerTrip.Body B(int id, float x, bool slime = false, bool inside = false, bool held = false, bool inShip = false) =>
            new ScavengerTrip.Body { Id = id, X = x, DeadSlime = slime, Inside = inside, Held = held, InShip = inShip };

        [Fact]
        public void PickBody_MonsterBodyBeforeNearerDeadSlime()
        {
            var list = new List<ScavengerTrip.Body> { B(0, 2, slime: true), B(1, 30) };
            Assert.Equal(1, ScavengerTrip.PickBody(list, 0, 0, 0, 60, 0, 0, 0));
        }

        [Fact]
        public void PickBody_NearestWithinAClass()
        {
            var list = new List<ScavengerTrip.Body> { B(0, 20, slime: true), B(1, 5, slime: true), B(2, 9, slime: true) };
            Assert.Equal(1, ScavengerTrip.PickBody(list, 0, 0, 0, 60, 0, 0, 0));
        }

        [Fact]
        public void PickBody_SkipsHeldShipInsideAndFar()
        {
            var list = new List<ScavengerTrip.Body> { B(0, 1, slime: true, held: true), B(1, 2, slime: true, inShip: true), B(2, 3, inside: true), B(3, 100) };
            Assert.Equal(-1, ScavengerTrip.PickBody(list, 0, 0, 0, 60, 0, 0, 0));
        }

        [Fact]
        public void PickBody_DeadSlimeOutsideIsFair()
        {
            var list = new List<ScavengerTrip.Body> { B(0, 4, slime: true) };
            Assert.Equal(0, ScavengerTrip.PickBody(list, 0, 0, 0, 60, 0, 0, 0));
        }

        [Fact]
        public void GoesInside_Rules()
        {
            Assert.True(ScavengerTrip.GoesInside(true, false, true, false, true, true, false, true));
            Assert.False(ScavengerTrip.GoesInside(true, false, true, true, true, true, false, true));
            Assert.False(ScavengerTrip.GoesInside(true, false, false, false, true, true, false, true));
            Assert.False(ScavengerTrip.GoesInside(true, true, true, false, true, true, false, true));
            Assert.False(ScavengerTrip.GoesInside(true, false, true, false, true, true, true, true));
            Assert.False(ScavengerTrip.GoesInside(true, false, true, false, true, true, false, false));
        }

        [Fact]
        public void PickInside_SkipsLongAndNoRouteAndOrdersByClass()
        {
            var list = new List<ScavengerTrip.InsideBody>
            {
                new ScavengerTrip.InsideBody { Id = 0, RouteMeters = 130f, TotalMeters = 140f },
                new ScavengerTrip.InsideBody { Id = 1, RouteMeters = null, TotalMeters = 1f },
                new ScavengerTrip.InsideBody { Id = 2, DeadSlime = true, RouteMeters = 20f, TotalMeters = 30f },
                new ScavengerTrip.InsideBody { Id = 3, RouteMeters = 100f, TotalMeters = 110f },
            };
            Assert.Equal(3, ScavengerTrip.PickInside(list, 120f));
            Assert.Equal(2, ScavengerTrip.PickInside(list, 50f));
            Assert.Equal(-1, ScavengerTrip.PickInside(list, 10f));
        }

        [Fact]
        public void OutsideLeg_WalkWinsThenJumpInRangeThenNone()
        {
            Assert.Equal((40f, false), ScavengerTrip.OutsideLeg(40f, 30f, true, 350f));
            Assert.Equal((61f, true), ScavengerTrip.OutsideLeg(null, 61f, true, 350f));
            Assert.Null(ScavengerTrip.OutsideLeg(null, 400f, true, 350f).meters);
            Assert.Null(ScavengerTrip.OutsideLeg(null, 61f, false, 350f).meters);
            var legs = new List<(float?, float?)> { (ScavengerTrip.OutsideLeg(null, 61f, true, 350f).meters, 20f) };
            Assert.Equal(0, ScavengerTrip.PickEntrance(legs));
        }

        [Fact]
        public void PickEntrance_NeedsBothLegsAndPicksShortest()
        {
            var legs = new List<(float?, float?)> { (10f, 80f), (null, 5f), (30f, 30f), (5f, null) };
            Assert.Equal(2, ScavengerTrip.PickEntrance(legs));
            Assert.Equal(-1, ScavengerTrip.PickEntrance(new List<(float?, float?)> { (null, 1f) }));
        }

        [Fact]
        public void Decide_IndoorFlow()
        {
            var toDoor = Base(ScavPhase.ToDoor);
            Assert.Equal(ScavAction.GoToDoor, ScavengerTrip.Decide(toDoor));
            toDoor.AtDoor = true;
            Assert.Equal(ScavAction.EnterFacility, ScavengerTrip.Decide(toDoor));
            var inside = Base(ScavPhase.Inside);
            Assert.Equal(ScavAction.GoToTarget, ScavengerTrip.Decide(inside));
            inside.AtTarget = true;
            Assert.Equal(ScavAction.Take, ScavengerTrip.Decide(inside));
            var carry = Base(ScavPhase.CarryOut);
            Assert.Equal(ScavAction.GoToExit, ScavengerTrip.Decide(carry));
            carry.AtDoor = true;
            Assert.Equal(ScavAction.ExitFacility, ScavengerTrip.Decide(carry));
        }

        [Fact]
        public void Decide_CarryOutDropsOnFleeDeathAndRecall()
        {
            var f = Base(ScavPhase.CarryOut); f.Fleeing = true;
            var d = Base(ScavPhase.CarryOut); d.SlimeDead = true;
            var r = Base(ScavPhase.CarryOut); r.RecallActive = true;
            foreach (var i in new[] { f, d, r }) Assert.Equal(ScavAction.Drop, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void Decide_StuckInsideJumpsOnlyUnseen()
        {
            var i = Base(ScavPhase.Inside); i.StuckSeconds = 61f;
            Assert.Equal(ScavAction.TeleportToGoal, ScavengerTrip.Decide(i));
            i.PlayerNearby = true;
            Assert.Equal(ScavAction.GoToTarget, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void Decide_InsideAbortsOnRecallOrLostTarget()
        {
            var r = Base(ScavPhase.Inside); r.RecallActive = true;
            var t = Base(ScavPhase.Inside); t.TargetAvailable = false;
            foreach (var i in new[] { r, t }) Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void Describe_NamesADeadSlime()
        {
            Assert.Equal("1 Dead Slime, 0 items", ScavengerLoad.Describe(false, true, 0, true));
        }
}
}

namespace GoodForBusiness.Tests
{
    public class ScavengerDoorStuckTests
    {
        private static ScavengerInput ToDoor(float stuck, bool player, bool other) => new ScavengerInput
        {
            Phase = ScavPhase.ToDoor, ShipLanded = true, HasCandidate = true, TargetAvailable = true,
            StuckSeconds = stuck, PlayerNearby = player, HasOtherEntrance = other
        };

        [Fact]
        public void Walking_KeepsGoingToTheDoor() =>
            Assert.Equal(ScavAction.GoToDoor, ScavengerTrip.Decide(ToDoor(10f, false, true)));

        [Fact]
        public void AtTheDoor_Enters()
        {
            var i = ToDoor(100f, false, true);
            i.AtDoor = true;
            Assert.Equal(ScavAction.EnterFacility, ScavengerTrip.Decide(i));
        }

        [Fact]
        public void StuckWithAnotherEntrance_SwitchesEntrance()
        {
            Assert.Equal(ScavAction.OtherEntrance, ScavengerTrip.Decide(ToDoor(ScavengerTrip.DoorNoProgressSeconds, false, true)));
            Assert.Equal(ScavAction.GoToDoor, ScavengerTrip.Decide(ToDoor(ScavengerTrip.DoorNoProgressSeconds, false, false)));
        }

        [Fact]
        public void StuckLong_JumpsUnseenOrWaitsForNoOneToWatch()
        {
            Assert.Equal(ScavAction.TeleportToDoor, ScavengerTrip.Decide(ToDoor(ScavengerTrip.DoorTeleportSeconds, false, true)));
            Assert.Equal(ScavAction.OtherEntrance, ScavengerTrip.Decide(ToDoor(ScavengerTrip.DoorTeleportSeconds, true, true)));
            Assert.Equal(ScavAction.GoToDoor, ScavengerTrip.Decide(ToDoor(ScavengerTrip.DoorTeleportSeconds, true, false)));
        }

        [Fact]
        public void StuckTooLong_GivesTheJobUp() =>
            Assert.Equal(ScavAction.Abort, ScavengerTrip.Decide(ToDoor(ScavengerTrip.DoorAbortSeconds, true, false)));

        [Fact]
        public void StageLines_NameTheStage()
        {
            Assert.Equal("reached the main entrance (by jump).", ScavengerTrip.ReachedDoorLine("main entrance", "by jump"));
            Assert.Equal("inside, walking to Dead Slime (route 64 m).", ScavengerTrip.InsideLine("Dead Slime", 64f));
            Assert.Equal("at Dead Slime.", ScavengerTrip.AtBodyLine("Dead Slime"));
            Assert.Equal("out by the fire exit 1.", ScavengerTrip.OutLine("fire exit 1"));
            Assert.Equal("delivered Dead Slime.", ScavengerTrip.DeliveredLine("Dead Slime"));
            Assert.Contains("cannot reach the main entrance", ScavengerTrip.AbortDoorReason("main entrance", 180f));
        }
    }
}
