using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeLaunchTests
    {
        [Theory]
        [InlineData(SlimeType.Lantern)] [InlineData(SlimeType.Scout)] [InlineData(SlimeType.Porter)] [InlineData(SlimeType.Scavenger)]
        [InlineData(SlimeType.BeeLover)] [InlineData(SlimeType.Prospector)] [InlineData(SlimeType.Rescue)] [InlineData(SlimeType.Battery)]
        public void AwayKinds_PopOut(SlimeType kind)
        {
            Assert.Equal(DoorPlan.PopOut, LaunchRules.DoorSizePlan(kind, false));
            Assert.Equal(DoorPlan.PopOut, LaunchRules.DoorSizePlan(kind, true));
        }

        [Theory]
        [InlineData(SlimeType.Medic)] [InlineData(SlimeType.Equipment)] [InlineData(SlimeType.Cooking)]
        [InlineData(SlimeType.Casino)] [InlineData(SlimeType.Banana)]
        public void OnShipKinds_StayAboard_ExceptOnCompanyMoon(SlimeType kind)
        {
            Assert.Equal(DoorPlan.StayAboard, LaunchRules.DoorSizePlan(kind, false));
            Assert.Equal(DoorPlan.PopOut, LaunchRules.DoorSizePlan(kind, true));
        }

        [Fact]
        public void Distraction_StaysNearShip() =>
            Assert.Equal(DoorPlan.PopOutNearShip, LaunchRules.DoorSizePlan(SlimeType.Distraction, false));

        [Fact]
        public void TooBig_NearShipAndRoamSets()
        {
            foreach (var k in new[] { SlimeType.Distraction, SlimeType.Lantern, SlimeType.Battery, SlimeType.Porter, SlimeType.Scavenger, SlimeType.Cooking, SlimeType.Scout })
                Assert.Equal(TooBigPlan.NearShip, LaunchRules.TooBigPlanFor(k));
            foreach (var k in new[] { SlimeType.BeeLover, SlimeType.Banana, SlimeType.Rescue, SlimeType.Medic, SlimeType.Equipment, SlimeType.Casino, SlimeType.Prospector })
                Assert.Equal(TooBigPlan.Roam, LaunchRules.TooBigPlanFor(k));
        }

        private static readonly IReadOnlyList<(float x, float z, float r)> NoOthers = new List<(float, float, float)>();

        [Fact]
        public void Pick_ChoosesPointInRing()
        {
            var c = new List<(float x, float z)> { (0f, 0f), (10f, 0f), (100f, 0f) };
            Assert.True(LaunchSpots.Pick((0f, 0f), 5f, 40f, c, NoOthers, 1f, new Random(1), out var s));
            Assert.Equal((10f, 0f), s);
        }

        [Fact]
        public void Pick_AllOutsideRing_Fails()
        {
            var c = new List<(float x, float z)> { (1f, 0f), (80f, 0f) };
            Assert.False(LaunchSpots.Pick((0f, 0f), 5f, 40f, c, NoOthers, 1f, new Random(1), out _));
        }

        [Fact]
        public void Pick_AllCrowded_Fails()
        {
            var c = new List<(float x, float z)> { (10f, 0f) };
            var others = new List<(float x, float z, float r)> { (10.5f, 0f, 1f) };
            Assert.False(LaunchSpots.Pick((0f, 0f), 5f, 40f, c, others, 1f, new Random(1), out _));
        }

        [Fact]
        public void Pick_NoGround_Fails() =>
            Assert.False(LaunchSpots.Pick((0f, 0f), 5f, 40f, new List<(float x, float z)>(), NoOthers, 1f, new Random(1), out _));

        [Fact]
        public void Pick_MaxBelowMin_Fails() =>
            Assert.False(LaunchSpots.Pick((0f, 0f), 30f, 10f, new List<(float x, float z)> { (20f, 0f) }, NoOthers, 1f, new Random(1), out _));

        [Fact]
        public void RingPoints_StayInRing()
        {
            var pts = LaunchSpots.RingPoints((3f, 4f), 8f, 40f, 16, 4);
            Assert.Equal(64, pts.Count);
            foreach (var p in pts)
            {
                float d = (float)Math.Sqrt((p.x - 3f) * (p.x - 3f) + (p.z - 4f) * (p.z - 4f));
                Assert.InRange(d, 7.99f, 40.01f);
            }
            Assert.Empty(LaunchSpots.RingPoints((0f, 0f), 10f, 5f, 16, 4));
        }

        [Fact]
        public void Arc_EndsMatch_PeakAtMid_TimeClamped()
        {
            var a = (0f, 5f, 0f);
            var b = (20f, 0f, 0f);
            Assert.Equal(a, LaunchPath.Position(a, b, 0f, 2f, 6f));
            Assert.Equal(b, LaunchPath.Position(a, b, 2f, 2f, 6f));
            Assert.Equal(b, LaunchPath.Position(a, b, 99f, 2f, 6f));
            Assert.Equal(a, LaunchPath.Position(a, b, -3f, 2f, 6f));
            var mid = LaunchPath.Position(a, b, 1f, 2f, 6f);
            Assert.Equal(10f, mid.Item1, 3);
            Assert.Equal(2.5f + 6f, mid.Item2, 3);
            Assert.Equal(b, LaunchPath.Position(a, b, 1f, 0f, 6f));
        }

        [Fact]
        public void DurationAndPeak_GrowAndCap()
        {
            Assert.True(LaunchPath.Duration(40f) > LaunchPath.Duration(5f));
            Assert.Equal(LaunchPath.MaxSeconds, LaunchPath.Duration(1000f));
            Assert.Equal(LaunchPath.MinSeconds, LaunchPath.Duration(0f));
            Assert.Equal(LaunchPath.PeakMax, LaunchPath.Peak(1000f));
            Assert.True(LaunchPath.Peak(30f) > LaunchPath.Peak(3f));
        }

        [Theory]
        [InlineData("9:00 PM", 1260)] [InlineData("21:00", 1260)] [InlineData("9 PM", 1260)] [InlineData("12:00 AM", 0)]
        [InlineData("12:30 PM", 750)] [InlineData("6:05 am", 365)]
        public void ParseClock_Forms(string text, int minutes) => Assert.Equal(minutes, HeadHome.ParseClock(text));

        [Theory]
        [InlineData("")] [InlineData(null)] [InlineData("late")] [InlineData("25:00")] [InlineData("13 PM")] [InlineData("9:75 PM")] [InlineData("-3")]
        public void ParseClock_BadInput(string? text) => Assert.Equal(-1, HeadHome.ParseClock(text));

        [Fact]
        public void Default_IsNormalized0_8333()
        {
            Assert.Equal(HeadHome.DefaultMinutes, HeadHome.ParseClock(HeadHome.DefaultTime));
            Assert.Equal(0.8333f, HeadHome.Normalized(HeadHome.DefaultMinutes, 18f), 3);
            Assert.Equal(0f, HeadHome.Normalized(360, 18f), 5);
        }

        [Fact]
        public void Due_NeedsRunningClock()
        {
            Assert.True(HeadHome.Due(0.9f, 0.8333f, true));
            Assert.False(HeadHome.Due(0.5f, 0.8333f, true));
            Assert.False(HeadHome.Due(0.9f, 0.8333f, false));
        }

        [Fact]
        public void LogOncePerLanding()
        {
            Assert.True(LaunchLog.ShouldLog(0, 1));
            Assert.False(LaunchLog.ShouldLog(1, 1));
            Assert.True(LaunchLog.ShouldLog(1, 2));
            Assert.False(LaunchLog.ShouldLog(0, 0));
        }
    
        // ---- Door-size launch per landing ----
        private static DoorLaunchInput Ready() => new DoorLaunchInput
        {
            Enabled = true, Landed = true, DoorsClosed = false, LandingKey = 1, DoneKey = 0, Aboard = true, OnShipParent = true,
            Plan = DoorPlan.PopOut,
        };

        [Fact] public void DoorAlreadyOpenAtLanding_Launches() =>
            Assert.Equal(DoorLaunchStep.Launch, DoorLaunch.Decide(Ready(), out _));

        [Fact] public void DoorClosed_Waits()
        {
            var i = Ready(); i.DoorsClosed = true;
            Assert.Equal(DoorLaunchStep.Wait, DoorLaunch.Decide(i, out _));
        }

        [Fact] public void SameLandingAfterDone_DoesNotLaunchAgain_NewLandingDoes()
        {
            var i = Ready(); i.DoneKey = 1;
            Assert.Equal(DoorLaunchStep.Wait, DoorLaunch.Decide(i, out _));
            i.LandingKey = 2;
            Assert.Equal(DoorLaunchStep.Launch, DoorLaunch.Decide(i, out _));
        }

        [Fact] public void LandingKey_JoinedLate_IsMinusOne()
        {
            Assert.Equal(-1, DoorLaunch.LandingKey(0));
            Assert.Equal(3, DoorLaunch.LandingKey(3));
        }

        [Fact] public void NotLanded_OrInOrbit_OrLeaving_Waits()
        {
            var i = Ready(); i.Landed = false;
            Assert.Equal(DoorLaunchStep.Wait, DoorLaunch.Decide(i, out _));
            i = Ready(); i.InShipPhase = true;
            Assert.Equal(DoorLaunchStep.Wait, DoorLaunch.Decide(i, out _));
            i = Ready(); i.Leaving = true;
            Assert.Equal(DoorLaunchStep.Wait, DoorLaunch.Decide(i, out _));
        }

        [Fact] public void WaitsWhileHopping()
        {
            var i = Ready(); i.Hopping = true;
            Assert.Equal(DoorLaunchStep.Wait, DoorLaunch.Decide(i, out _));
        }

        [Fact] public void SkipReasons()
        {
            var i = Ready(); i.Plan = DoorPlan.StayAboard;
            Assert.Equal(DoorLaunchStep.Skip, DoorLaunch.Decide(i, out var r)); Assert.NotNull(r);
            i = Ready(); i.Aboard = false;
            Assert.Equal(DoorLaunchStep.Skip, DoorLaunch.Decide(i, out r)); Assert.Equal("not aboard", r);
            i = Ready(); i.Errand = true;
            Assert.Equal(DoorLaunchStep.Skip, DoorLaunch.Decide(i, out r)); Assert.Equal("on an errand", r);
            i = Ready(); i.PorterActive = true;
            Assert.Equal(DoorLaunchStep.Skip, DoorLaunch.Decide(i, out r)); Assert.NotNull(r);
        }

        [Fact] public void Pending_FalseForStayAboard_AndAfterDone()
        {
            Assert.True(DoorLaunch.Pending(true, DoorPlan.PopOut, false, 1, 0));
            Assert.False(DoorLaunch.Pending(true, DoorPlan.StayAboard, false, 1, 0));
            Assert.False(DoorLaunch.Pending(true, DoorPlan.PopOut, false, 1, 1));
            Assert.False(DoorLaunch.Pending(true, DoorPlan.PopOut, true, 1, 0));
            Assert.False(DoorLaunch.Pending(false, DoorPlan.PopOut, false, 1, 0));
        }

        // ---- Ship hull ring ----
        [Fact] public void HullDistance_InsideEdgeCorner()
        {
            var lo = (-3f, -6f); var hi = (3f, 6f);
            Assert.Equal(0f, ShipHull.Distance((0f, 0f), lo, hi));
            Assert.Equal(4f, ShipHull.Distance((7f, 0f), lo, hi), 3);
            Assert.Equal(5f, ShipHull.Distance((6f, 10f), lo, hi), 3);
        }

        [Theory]
        [InlineData(-3f, -6f, 3f, 6f)]
        [InlineData(-8f, -6f, 8f, 14f)]
        public void HullRing_PointsStayInBand(float x0, float z0, float x1, float z1)
        {
            var pts = ShipHull.RingPoints((x0, z0), (x1, z1), 10f, 20f, 16, 4);
            Assert.Equal(64, pts.Count);
            foreach (var p in pts)
            {
                float d = ShipHull.Distance(p, (x0, z0), (x1, z1));
                Assert.InRange(d, 9.99f, 20.01f);
            }
        }

        [Fact] public void Pick_WithHullDistance_RejectsNearPoint()
        {
            var lo = (-3f, -6f); var hi = (3f, 6f);
            var cand = new List<(float x, float z)> { (6f, 0f), (20f, 0f) }; // 3 m and 17 m from the hull
            Assert.True(LaunchSpots.Pick(p => ShipHull.Distance(p, lo, hi), 10f, 20f, cand, new List<(float x, float z, float r)>(), 1f, new Random(1), out var spot));
            Assert.Equal(20f, spot.x);
            var near = new List<(float x, float z)> { (6f, 0f) };
            Assert.False(LaunchSpots.Pick(p => ShipHull.Distance(p, lo, hi), 10f, 20f, near, new List<(float x, float z, float r)>(), 1f, new Random(1), out _));
        }

        [Fact] public void IsGround_RejectsShipAndNearHull()
        {
            Assert.True(LaunchSpots.IsGround(false, 12f, 10f));
            Assert.False(LaunchSpots.IsGround(true, 12f, 10f));
            Assert.False(LaunchSpots.IsGround(false, 3f, 10f));
        }

        [Theory]
        [InlineData(0f)] [InlineData(1f)] [InlineData(61f)] [InlineData(float.NaN)]
        public void TooBigTiming_BadMeasureUsesDefault(float measured) =>
            Assert.Equal(TooBigLaunchTiming.DefaultDescentSeconds, TooBigLaunchTiming.ExpectedDescent(measured));

        [Fact]
        public void TooBigTiming_MeasuredWins() => Assert.Equal(25f, TooBigLaunchTiming.ExpectedDescent(25f));

        [Fact]
        public void NearShipRing_BiggerSlimeStandsFurtherBack()
        {
            var small = NearShipRing.Band(15f, 25f, 0.5f);
            var big = NearShipRing.Band(15f, 25f, 4.5f);
            Assert.Equal((15.5f, 25.5f), small);
            Assert.Equal((19.5f, 29.5f), big);
        }

        [Fact]
        public void NearShipRing_MaxBelowMinIsRaised() =>
            Assert.Equal((10f + 2f, 11f + 2f), NearShipRing.Band(10f, 5f, 2f));

        [Fact]
        public void DoorLane_BlocksStraightOutFromDoor() =>
            Assert.True(DoorLane.Blocks((20f, 0f), (5f, 0f), (1f, 0f), 1f));

        [Fact]
        public void DoorLane_EdgeDependsOnRadius()
        {
            Assert.True(DoorLane.Blocks((20f, 4f), (5f, 0f), (1f, 0f), 2f));
            Assert.False(DoorLane.Blocks((20f, 4f), (5f, 0f), (1f, 0f), 0.5f));
        }

        [Fact]
        public void DoorLane_BehindShipIsFree() =>
            Assert.False(DoorLane.Blocks((-20f, 0f), (5f, 0f), (1f, 0f), 1f));

        [Fact]
        public void DoorLane_FilteredRingPointsLeaveNoneInLane()
        {
            var ring = ShipHull.RingPoints((-5f, -3f), (5f, 3f), 15f, 25f, 16, 4);
            var kept = ring.FindAll(p => !DoorLane.Blocks(p, (5f, 0f), (1f, 0f), 2f));
            Assert.NotEmpty(kept);
            Assert.True(kept.Count < ring.Count);
            foreach (var p in kept) Assert.False(DoorLane.Blocks(p, (5f, 0f), (1f, 0f), 2f));
        }
    
        [Fact] public void PeakClearing_ReachesTheRoofPlusOne()
        {
            float peak = LaunchPath.PeakClearing(20f, 0f, 0f, 6f);
            Assert.True(peak >= 7f);
            Assert.True(peak >= LaunchPath.Peak(20f));
            Assert.Equal(LaunchPath.Peak(20f), LaunchPath.PeakClearing(20f, 0f, 0f, 0f));
            Assert.Equal(20f, LaunchPath.PeakClearing(20f, 0f, 0f, 90f));
        }
    
        [Fact]
        public void AvoidCircles_DropsInsidePoints_FallsBackWhenAllInside()
        {
            var circles = new List<((float x, float z) c, float r)> { ((0f, 0f), 12f) };
            var pts = new List<(float x, float z)> { (1f, 1f), (20f, 0f), (0f, 30f) };
            var kept = LaunchSpots.AvoidCircles(pts, circles);
            Assert.Equal(2, kept.Count);
            Assert.DoesNotContain((1f, 1f), kept);
            var inside = new List<(float x, float z)> { (1f, 1f), (2f, 2f) };
            Assert.Equal(2, LaunchSpots.AvoidCircles(inside, circles).Count);
            Assert.Equal(3, LaunchSpots.AvoidCircles(pts, new List<((float x, float z) c, float r)>()).Count);
        }

        [Fact]
        public void OnlyTheCasinoSlimeLaunchesTooBigOnCompany()
        {
            foreach (SlimeType k in System.Enum.GetValues(typeof(SlimeType)))
                Assert.Equal(k == SlimeType.Casino, LaunchRules.TooBigLaunchesOnCompany(k));
        }
    }
}
