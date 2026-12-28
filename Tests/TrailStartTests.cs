using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TrailStartTests
    {
        private static List<(float x, float y, float z)> P(params (float, float, float)[] c) => new List<(float, float, float)>(c);

        private static TrailTry Complete(string l) => new TrailTry { Label = l, Sampled = true, Complete = true, Corners = P((0, 0, 0), (1, 0, 0)) };
        private static TrailTry Partial(string l, float endX) => new TrailTry { Label = l, Sampled = true, Partial = true, Corners = P((0, 0, 0), (endX, 0, 0)) };
        private static TrailTry Miss(string l) => new TrailTry { Label = l };

        [Fact]
        public void Radius_IsAtLeastFourAndBodyPlusFour()
        {
            Assert.Equal(4.5f, TrailStart.SampleRadius(0.5f));
            Assert.Equal(4f, TrailStart.SampleRadius(0f));
            Assert.Equal(7f, TrailStart.SampleRadius(3f));
        }

        [Fact]
        public void Pick_UsesFireExitWhenFirstStartFails()
        {
            var tries = new List<TrailTry> { Miss("fire exit 1"), Complete("fire exit 2"), Complete("far node") };
            Assert.Equal(1, TrailStart.Pick(tries, (10, 0, 0), out bool partial));
            Assert.False(partial);
        }

        [Fact]
        public void Pick_FarNodeComesAfterAllFireExits()
        {
            var tries = new List<TrailTry> { Miss("fire exit 1"), Miss("fire exit 2"), Complete("far node") };
            Assert.Equal(2, TrailStart.Pick(tries, (10, 0, 0), out _));
        }

        [Fact]
        public void Pick_TakesNearestPartialWhenNoneComplete()
        {
            var tries = new List<TrailTry> { Partial("a", 3f), Miss("b"), Partial("c", 8f) };
            Assert.Equal(2, TrailStart.Pick(tries, (10, 0, 0), out bool partial));
            Assert.True(partial);
        }

        [Fact]
        public void Pick_NoneWhenNothingUsable()
            => Assert.Equal(-1, TrailStart.Pick(new List<TrailTry> { Miss("a") }, (0, 0, 0), out _));

        [Fact]
        public void Join_WithinReachAndRiseAppendsReversedBack()
        {
            var fwd = P((0, 0, 0), (5, 0, 0));
            var back = P((9, 3, 0), (7, 3, 0));
            Assert.True(TrailStart.Join(fwd, back, 3f, 4f, out var route));
            Assert.Equal(4, route.Count);
            Assert.Equal((7f, 3f, 0f), route[2]);
            Assert.Equal((9f, 3f, 0f), route[3]);
        }

        [Fact]
        public void Join_BeyondReachOrRiseKeepsPartialOnly()
        {
            var fwd = P((0, 0, 0), (5, 0, 0));
            Assert.False(TrailStart.Join(fwd, P((20, 0, 0), (12, 0, 0)), 3f, 4f, out var r1));
            Assert.Equal(2, r1.Count);
            Assert.False(TrailStart.Join(fwd, P((9, 9, 0), (7, 9, 0)), 3f, 4f, out var r2));
            Assert.Equal(2, r2.Count);
        }

        [Fact]
        public void MissLog_LogsOncePerKeyUntilReset()
        {
            var log = new TrailMissLog();
            Assert.True(log.ShouldLog("a"));
            Assert.False(log.ShouldLog("a"));
            Assert.True(log.ShouldLog("b"));
            log.Reset();
            Assert.True(log.ShouldLog("a"));
        }

        [Fact]
        public void MissLine_Text()
        {
            Assert.Equal("Scent trail not started: doors unknown", TrailStart.MissLine(TrailMiss.DoorsUnknown, ""));
            Assert.Equal("Scent trail not started: no NavMesh near the main entrance within 4 m", TrailStart.MissLine(TrailMiss.NoMeshNearDoor, "within 4 m"));
            Assert.Equal("Scent trail not started: path from far node invalid", TrailStart.MissLine(TrailMiss.PathInvalid, "far node"));
        }
    }
}
