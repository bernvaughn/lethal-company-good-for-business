using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class RescueRulesTests
    {
        private static RescueCandidate Hung(ulong id, float dist) => new RescueCandidate { Id = id, Distance = dist, Hung = true, RouteOk = true, SpiderDistance = 100f };

        private static int Pick(params RescueCandidate[] list) => RescueRules.PickTarget(list, 40f, 8f);

        private static RescueCandidate Cand(float route, RescueRouteWhy why = RescueRouteWhy.Nav) =>
            new RescueCandidate { Id = 1, Distance = route, Straight = route * 0.8f, Hung = true, RouteOk = true, RouteWhy = why, SpiderDistance = 100f };

        [Theory]
        [InlineData("LetGo", false, false, true)]
        [InlineData("LetGo", false, true, true)]
        [InlineData("HeldAtBurrow", false, false, false)]
        [InlineData("HeldAtBurrow", true, false, false)]
        [InlineData("HeldAtBurrow", false, true, true)]
        [InlineData("HeldAtBurrow", true, true, true)]
        [InlineData("Collapsed", false, false, true)]
        [InlineData("Collapsed", false, true, true)]
        [InlineData("Collapsed", true, false, false)]
        [InlineData("Collapsed", true, true, false)]
        [InlineData("Stumbling", false, false, false)]
        [InlineData("Stumbling", false, true, false)]
        [InlineData("PulledOut", false, false, false)]
        [InlineData("PulledOut", false, true, false)]
        [InlineData("None", false, false, false)]
        [InlineData("None", false, true, false)]
        [InlineData(null, false, false, false)]
        [InlineData(null, false, true, false)]
        public void TarantulaVictimsByStateAndSize(string? state, bool inJaws, bool tooBig, bool target)
            => Assert.Equal(target, RescueRules.IsBittenTarget(state, inJaws, tooBig));

        [Fact] public void DefaultsAre350And500() { Assert.Equal(350f, RescueRules.DefaultRescueRange); Assert.Equal(500f, RescueRules.DefaultRescueRangeTooBig); }

        [Fact] public void RangeForUsesTheTooBigRange() { Assert.Equal(80f, RescueRules.RangeFor(false, 80f, 150f)); Assert.Equal(150f, RescueRules.RangeFor(true, 80f, 150f)); }

        [Fact] public void GrownPlayerAt60MetersIsPickedWithTheNewRange() => Assert.Equal(0, RescueRules.PickTarget(new[] { Cand(60f) }, RescueRules.DefaultRescueRange, 8f));

        [Fact] public void TooBigTakesAPlayerAt120ButGrownDoesNot()
        {
            var list = new[] { Cand(120f) };
            Assert.Equal(-1, RescueRules.PickTarget(list, RescueRules.RangeFor(false, 80f, 150f), 8f));
            Assert.Equal(0, RescueRules.PickTarget(list, RescueRules.RangeFor(true, 80f, 150f), 8f));
        }

        [Fact] public void ExplainNamesEachReason()
        {
            Assert.Equal(RescueSkip.Goes, RescueRules.Explain(Cand(10f), 80f, 8f));
            var carried = Cand(10f); carried.Hung = false;
            Assert.Equal(RescueSkip.Carried, RescueRules.Explain(carried, 80f, 8f));
            var dormant = Cand(10f); dormant.Dormant = true;
            Assert.Equal(RescueSkip.Dormant, RescueRules.Explain(dormant, 80f, 8f));
            var noRoute = Cand(10f); noRoute.RouteOk = false;
            Assert.Equal(RescueSkip.NoRoute, RescueRules.Explain(noRoute, 80f, 8f));
            Assert.Equal(RescueSkip.OutOfRange, RescueRules.Explain(Cand(81f), 80f, 8f));
            var near = Cand(10f); near.SpiderDistance = 1f;
            Assert.Equal(RescueSkip.SpiderNear, RescueRules.Explain(near, 80f, 8f));
        }

        [Fact] public void DescribeHoldsTheNumbersAndTheReason()
        {
            var c = Cand(100f, RescueRouteWhy.StraightNoNav); c.Guard = "Trapdoor Spider"; c.SpiderDistance = 1f;
            string far = RescueRules.Describe(RescueSkip.OutOfRange, c, 80f, 8f, false);
            Assert.Contains("too far", far); Assert.Contains("straight 80 m", far); Assert.Contains("route 100 m", far); Assert.Contains("range 80 m", far); Assert.Contains("StraightNoNav", far); Assert.Contains("grown", far);
            string spider = RescueRules.Describe(RescueSkip.SpiderNear, c, 80f, 8f, true);
            Assert.Contains("Trapdoor Spider 1 m", spider); Assert.Contains("too big", spider);
        }

        [Fact] public void OnlyUnreachableReasonsShowTheSadFace()
        {
            Assert.True(RescueRules.ShowsTried(RescueSkip.OutOfRange)); Assert.True(RescueRules.ShowsTried(RescueSkip.NoRoute)); Assert.True(RescueRules.ShowsTried(RescueSkip.SpiderNear));
            Assert.False(RescueRules.ShowsTried(RescueSkip.Goes)); Assert.False(RescueRules.ShowsTried(RescueSkip.Carried)); Assert.False(RescueRules.ShowsTried(RescueSkip.NotNearest));
        }

        [Fact] public void NoCandidatesIsMinusOne() => Assert.Equal(-1, Pick());

        [Fact] public void PicksTheNearest() => Assert.Equal(1, Pick(Hung(1, 30), Hung(2, 10), Hung(3, 20)));

        [Fact]
        public void TieGoesToTheLowerId() => Assert.Equal(1, Pick(Hung(5, 10), Hung(2, 10)));

        [Fact]
        public void SkipsACarriedPlayer()
        {
            var carried = new RescueCandidate { Id = 1, Distance = 2, RouteOk = true, SpiderDistance = 100f };
            Assert.Equal(1, Pick(carried, Hung(2, 30)));
        }

        [Fact]
        public void SkipsADormantCocoon()
        {
            var dormant = Hung(1, 2);
            dormant.Dormant = true;
            Assert.Equal(1, Pick(dormant, Hung(2, 30)));
        }

        [Theory]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, true)]
        public void GroundAndBuriedAndHungAreTargets(bool hung, bool ground, bool buried)
            => Assert.Equal(0, Pick(new RescueCandidate { Id = 1, Distance = 5, Hung = hung, OnGround = ground, Buried = buried, RouteOk = true, SpiderDistance = 50f }));

        [Fact] public void SkipsOutOfRange() => Assert.Equal(-1, Pick(Hung(1, 40.5f)));
        [Fact] public void RangeEdgeCounts() => Assert.Equal(0, Pick(Hung(1, 40f)));

        [Fact]
        public void SkipsNoRoute()
        {
            var c = Hung(1, 5);
            c.RouteOk = false;
            Assert.Equal(1, Pick(c, Hung(2, 30)));
        }

        [Fact]
        public void SkipsAPlayerWithALiveSpiderTooNear()
        {
            var c = Hung(1, 5);
            c.SpiderDistance = 7.9f;
            Assert.Equal(1, Pick(c, Hung(2, 30)));
            c.SpiderDistance = 8f;
            Assert.Equal(0, Pick(c, Hung(2, 30)));
        }

        [Fact] public void NaNDistanceIsSkipped() => Assert.Equal(-1, Pick(Hung(1, float.NaN)));

        [Theory]
        [InlineData("40-90", 40, 90)]
        [InlineData(" 5 - 7 ", 5, 7)]
        [InlineData("90-40", 40, 90)]
        [InlineData("0-5", 1, 5)]
        [InlineData("1-99999", 1, 10000)]
        [InlineData("55", 55, 55)]
        [InlineData("junk", 40, 90)]
        [InlineData("", 40, 90)]
        [InlineData(null, 40, 90)]
        [InlineData("1-2-3", 40, 90)]
        public void ValueRangeParses(string? text, int min, int max) => Assert.Equal((min, max), RescueRules.ParseValueRange(text));

        [Fact]
        public void ValueFollowsTheRollAndStaysInRange()
        {
            Assert.Equal(40, RescueRules.ValueFor((40, 90), 0.0));
            Assert.Equal(90, RescueRules.ValueFor((40, 90), 1.0));
            Assert.Equal(65, RescueRules.ValueFor((40, 90), 0.5));
            Assert.Equal(90, RescueRules.ValueFor((40, 90), 7.0));
        }

        private static readonly ISet<string> Eats = SlimeCombat.ParseNames(RescueRules.DefaultEats);

        [Fact]
        public void DefaultEatListHasTheBunkerSpiderAndTheHungToDrySpiders()
        {
            Assert.Contains("Bunker Spider", Eats);
            Assert.Contains("Old Tarantula", Eats);
            Assert.DoesNotContain("Jumping Spider", Eats);
        }

        [Fact] public void EatsAListedSpiderInRange() => Assert.True(RescueRules.ShouldEat("Bunker Spider", Eats, 3.9f, 4f, false, -1f, 10f));
        [Fact] public void EatsAListedSpiderThatAttacksFromFar() => Assert.True(RescueRules.ShouldEat("Bunker Spider", Eats, 9f, 4f, true, -1f, 10f));
        [Fact] public void LeavesAListedSpiderOutOfRange() => Assert.False(RescueRules.ShouldEat("Bunker Spider", Eats, 4.1f, 4f, false, -1f, 10f));
        [Fact] public void LeavesAnUnlistedMonster() => Assert.False(RescueRules.ShouldEat("MouthDog", Eats, 1f, 4f, true, -1f, 10f));
        [Fact] public void NameMatchIgnoresCase() => Assert.True(RescueRules.ShouldEat("bunker spider", Eats, 1f, 4f, false, -1f, 10f));
        [Fact] public void NeverEatsASlime() => Assert.False(RescueRules.ShouldEat(GooNames.EnemyName, SlimeCombat.ParseNames(GooNames.EnemyName), 1f, 4f, true, -1f, 10f));

        [Fact]
        public void CannotEatWhileDigesting()
        {
            Assert.False(RescueRules.ShouldEat("Bunker Spider", Eats, 1f, 4f, true, 130f, 129.9f));
            Assert.True(RescueRules.ShouldEat("Bunker Spider", Eats, 1f, 4f, true, 130f, 130f));
        }

        [Fact]
        public void DigestEndsOnTime()
        {
            Assert.False(RescueRules.DigestDone(-1f, 500f));
            Assert.False(RescueRules.DigestDone(130f, 129.9f));
            Assert.True(RescueRules.DigestDone(130f, 130f));
            Assert.True(RescueRules.IsDigesting(130f, 100f));
            Assert.False(RescueRules.IsDigesting(-1f, 100f));
        }

        [Fact]
        public void DigestWindowIsShowPlusDigestSeconds()
        {
            float now = 10f;
            float until = now + RescueRules.EatShowSeconds + RescueRules.DefaultDigestSeconds;
            Assert.True(RescueRules.IsDigesting(until, now + 100f));
            Assert.False(RescueRules.IsDigesting(until, now + 122f));
            Assert.True(RescueRules.DigestDone(until, now + 122f));
        }
    }

    public class RescueRouteTests
    {
        private static RescueInput Outside() => new RescueInput
        {
            HasTarget = true,
            DistanceToGoal = 20f,
            RescueSeconds = 8f,
            Trip = new LanternInput { GoesInside = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true, NearestMonsterDistance = 100f, TurnBackDistance = 8f, DistanceToDoor = 30f },
        };

        [Fact]
        public void AboardWithNoWalkRouteLaunchesWhenTheDoorIsOpen()
        {
            var i = Outside(); i.Aboard = true; i.CanLaunch = true; i.Trip.AboardWithRoute = false;
            Assert.Equal(RescueAction.LaunchOut, RescueRoute.Decide(i));
            i.Trip.DoorOpen = false;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
            i.Trip.DoorOpen = true; i.CanLaunch = false;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
        }

        [Fact] public void NoTargetOutsideDoesNothing() { var i = Outside(); i.HasTarget = false; Assert.Equal(RescueAction.None, RescueRoute.Decide(i)); }

        [Fact] public void NoTargetInsideGoesHome() { var i = Outside(); i.HasTarget = false; i.Trip.InFacility = true; Assert.Equal(RescueAction.TeleportHome, RescueRoute.Decide(i)); }

        [Fact]
        public void RefusedJumpStartsWalkingThisTickAndRetriesPreserveTheHop()
        {
            var plan = new TravelPlan();
            plan.Rest(1f);
            var goal = (57f, 0f);
            Assert.True(RescueRoute.StartWalk(plan, goal, true));
            Assert.Equal(goal, plan.Goal);
            Assert.Equal(TravelEvent.NeedHop, plan.Tick(0f));
            plan.HopStarted();
            Assert.False(RescueRoute.StartWalk(plan, goal, false));
            Assert.Equal(TravelEvent.None, plan.Tick(1f));
        }

        [Fact] public void OutsideTargetIsWalkedTo() => Assert.Equal(RescueAction.GoToTarget, RescueRoute.Decide(Outside()));

        [Fact]
        public void WaitsBesideThenFrees()
        {
            var i = Outside();
            i.DistanceToGoal = 2f;
            i.SecondsBeside = 0f;
            Assert.Equal(RescueAction.Wait, RescueRoute.Decide(i));
            i.SecondsBeside = 7.9f;
            Assert.Equal(RescueAction.Wait, RescueRoute.Decide(i));
            i.SecondsBeside = 8f;
            Assert.Equal(RescueAction.Free, RescueRoute.Decide(i));
        }

        [Fact]
        public void TooBigKeepsWalkingOnALongRouteAfterJumpRefusal()
        {
            var i = Outside();
            i.TooBig = true;
            i.SecondsInLeg = ScoutRoute.StuckSeconds + 1f;
            i.PlayerNearby = false;
            Assert.Equal(RescueAction.GoToTarget, RescueRoute.Decide(i));
        }

        [Fact]
        public void StuckLegJumpsOnlyWhenNoPlayerWatches()
        {
            var i = Outside();
            i.SecondsInLeg = ScoutRoute.StuckSeconds;
            Assert.Equal(RescueAction.TeleportToGoal, RescueRoute.Decide(i));
            i.PlayerNearby = true;
            Assert.Equal(RescueAction.GoToTarget, RescueRoute.Decide(i));
        }

        [Fact]
        public void ADangerNearTheSlimeStopsTheTrip()
        {
            var i = Outside();
            i.Trip.NearestMonsterDistance = 3f;
            Assert.Equal(RescueAction.HoldBack, RescueRoute.Decide(i));
            i.Trip.GaveUp = true;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
            i.Trip.GaveUp = false;
            i.Aboard = true;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
        }

        [Fact]
        public void AboardNeedsALandedShipAnOpenDoorAndARoute()
        {
            var i = Outside();
            i.Aboard = true;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
            i.Trip.AboardWithRoute = true;
            Assert.Equal(RescueAction.GoToTarget, RescueRoute.Decide(i));
            i.Trip.DoorOpen = false;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
        }

        [Fact]
        public void InsideTargetUsesTheLanternDoorTrip()
        {
            var i = Outside();
            i.TargetInside = true;
            Assert.Equal(RescueAction.GoToDoor, RescueRoute.Decide(i));
            i.Trip.DistanceToDoor = 1f;
            Assert.Equal(RescueAction.Enter, RescueRoute.Decide(i));
        }

        [Fact]
        public void InsideTargetNeedsGoesInside()
        {
            var i = Outside();
            i.TargetInside = true;
            i.Trip.GoesInside = false;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
        }

        [Fact]
        public void InsideSlimeWalksThenWaitsThenFrees()
        {
            var i = Outside();
            i.TargetInside = true;
            i.Trip.InFacility = true;
            Assert.Equal(RescueAction.GoToTarget, RescueRoute.Decide(i));
            i.DistanceToGoal = 1f;
            Assert.Equal(RescueAction.Wait, RescueRoute.Decide(i));
            i.SecondsBeside = 9f;
            Assert.Equal(RescueAction.Free, RescueRoute.Decide(i));
        }

        [Fact]
        public void InsideSlimeFleesFromANearMonster()
        {
            var i = Outside();
            i.TargetInside = true;
            i.Trip.InFacility = true;
            i.Trip.NearestMonsterDistance = 2f;
            Assert.Equal(RescueAction.HoldBack, RescueRoute.Decide(i));
            i.Trip.GaveUp = true;
            Assert.Equal(RescueAction.FleeInside, RescueRoute.Decide(i));
        }

        [Fact]
        public void InsideSlimeWithAnOutsideTargetGoesHome()
        {
            var i = Outside();
            i.Trip.InFacility = true;
            Assert.Equal(RescueAction.TeleportHome, RescueRoute.Decide(i));
        }

        [Fact]
        public void RecallSendsAnInsideSlimeHome()
        {
            var i = Outside();
            i.TargetInside = true;
            i.Trip.InFacility = true;
            i.Trip.RecallActive = true;
            Assert.Equal(RescueAction.TeleportHome, RescueRoute.Decide(i));
        }

        [Fact]
        public void NeverGoesOnTheCompanyMoon()
        {
            var i = Outside();
            i.Trip.OnCompanyMoon = true;
            Assert.Equal(RescueAction.None, RescueRoute.Decide(i));
        }
    }
}
