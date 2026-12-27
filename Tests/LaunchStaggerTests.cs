using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LaunchStaggerTests
    {
        [Fact]
        public void NearestToTheDoorGoesFirst()
        {
            var d = LaunchStagger.Plan(new[] { 5f, 1f, 3f }, 0.15f, 0f);
            Assert.Equal(0.30f, d[0], 3);
            Assert.Equal(0f, d[1], 3);
            Assert.Equal(0.15f, d[2], 3);
        }

        [Fact]
        public void TiesKeepInputOrder()
        {
            var d = LaunchStagger.Plan(new[] { 2f, 2f, 2f }, 0.5f, 0f);
            Assert.Equal(new[] { 0f, 0.5f, 1f }, d);
        }

        [Fact]
        public void SmallGroupUsesTheSetting() => Assert.Equal(0.15f, LaunchStagger.Gap(5, 0.15f), 4);

        [Fact]
        public void ManySlimesFitInFourSeconds()
        {
            var dist = new List<float>();
            for (int i = 0; i < 30; i++) dist.Add(i);
            var d = LaunchStagger.Plan(dist, 2f, 0f);
            float max = 0f;
            foreach (var x in d) if (x > max) max = x;
            Assert.True(max <= LaunchStagger.MaxTotalSeconds + 1e-4f);
            Assert.Equal(4f, max, 3);
        }

        [Fact]
        public void ZeroLaunchesAllAtOnce()
        {
            var d = LaunchStagger.Plan(new[] { 3f, 1f, 2f }, 0f, 0f);
            Assert.All(d, x => Assert.Equal(0f, x));
        }

        [Fact]
        public void SettingAboveTwoIsClamped() => Assert.Equal(2f, LaunchStagger.Gap(2, 9f));

        [Fact]
        public void StartOffsetShiftsEveryDelay()
        {
            var d = LaunchStagger.Plan(new[] { 1f, 2f }, 0.2f, 1f);
            Assert.Equal(1f, d[0], 4);
            Assert.Equal(1.2f, d[1], 4);
        }

        [Fact]
        public void NanAndNegativeDistancesCountAsZero()
        {
            var d = LaunchStagger.Plan(new[] { float.NaN, -3f, 1f }, 0.1f, 0f);
            Assert.Equal(0f, d[0]);
            Assert.Equal(0.1f, d[1], 4);
            Assert.Equal(0.2f, d[2], 4);
        }

        [Fact]
        public void RoutePassesThroughBothDoorPoints()
        {
            var pts = new[] { (0f, 0f, 0f), (4f, 0f, 0f), (6f, 0f, 0f), (20f, 0f, 0f) };
            var legs = DoorRoute.Durations(pts[0], pts[1], 1.2f);
            var peaks = DoorRoute.Peaks(3f);
            Assert.Equal(4f, DoorRoute.Position(pts, legs, peaks, legs[0]).x, 3);
            Assert.Equal(6f, DoorRoute.Position(pts, legs, peaks, legs[0] + legs[1]).x, 3);
            Assert.Equal(20f, DoorRoute.Position(pts, legs, peaks, 99f).x, 3);
            Assert.Equal(0f, DoorRoute.Position(pts, legs, peaks, -5f).x, 3);
            Assert.Equal(legs[0] + legs[1] + 1.2f, DoorRoute.Total(legs), 3);
        }

        [Fact]
        public void SoundGateAllowsThreeInAWindow()
        {
            var recent = new List<float>();
            Assert.True(LaunchSoundGate.Allow(recent, 0f));
            Assert.True(LaunchSoundGate.Allow(recent, 0.05f));
            Assert.True(LaunchSoundGate.Allow(recent, 0.1f));
            Assert.False(LaunchSoundGate.Allow(recent, 0.15f));
            Assert.True(LaunchSoundGate.Allow(recent, 0.31f));
        }
    }
}
