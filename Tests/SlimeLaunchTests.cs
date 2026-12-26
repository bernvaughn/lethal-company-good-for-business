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
    }
}
