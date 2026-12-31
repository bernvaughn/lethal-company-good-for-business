using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShaftRouteTests
    {
        private static readonly (float x, float y, float z) JFrom = (-21.5f, -292.8f, 73.5f);
        private static readonly (float x, float y, float z) JNearTop = (-22f, -292.8f, 74f);
        private static readonly (float x, float y, float z) JFarBottom = (-22f, -330.2f, 74f);

        [Fact]
        public void ShaftJumpStartsAtFromAndEndsAtFar()
        {
            var legs = ShaftJump.Durations(JFrom, JNearTop, JFarBottom);
            var start = ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, 0f);
            Assert.Equal(JFrom.x, start.x, 3);
            Assert.Equal(JFrom.y, start.y, 3);
            var mid = ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, legs[0]);
            Assert.Equal(JNearTop.x, mid.x, 3);
            Assert.Equal(JNearTop.y, mid.y, 3);
            Assert.Equal(JFarBottom, ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, ShaftJump.Total(legs)));
            Assert.Equal(JFarBottom, ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, 99f));
        }

        [Fact]
        public void ShaftJumpStaysInColumnOnShaftLeg()
        {
            var legs = ShaftJump.Durations(JFrom, JNearTop, JFarBottom);
            for (float t = legs[0]; t <= ShaftJump.Total(legs); t += 0.1f)
            {
                var p = ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, t);
                Assert.Equal(-22f, p.x, 3);
                Assert.Equal(74f, p.z, 3);
            }
        }

        [Fact]
        public void ShaftJumpUpRisesAndSlowsDown()
        {
            var legs = ShaftJump.Durations(JFrom, JFarBottom, JNearTop);
            float h = legs[0], step = legs[1] / 10f, prevY = JFarBottom.y, prevStep = float.MaxValue;
            for (int i = 1; i <= 10; i++)
            {
                float y = ShaftJump.Position(JFrom, JFarBottom, JNearTop, legs, false, h + step * i).y;
                Assert.True(y > prevY);
                Assert.True(y - prevY <= prevStep + 1e-4f);
                prevStep = y - prevY;
                prevY = y;
            }
        }

        [Fact]
        public void ShaftJumpDownFallsAndSpeedsUp()
        {
            var legs = ShaftJump.Durations(JFrom, JNearTop, JFarBottom);
            float h = legs[0], step = legs[1] / 10f, prevY = JNearTop.y, prevStep = 0f;
            for (int i = 1; i <= 10; i++)
            {
                float y = ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, h + step * i).y;
                Assert.True(y < prevY);
                Assert.True(prevY - y >= prevStep - 1e-4f);
                prevStep = prevY - y;
                prevY = y;
            }
        }

        [Fact]
        public void ShaftJumpClampsBadTimeAndStaysShort()
        {
            var legs = ShaftJump.Durations(JFrom, JNearTop, JFarBottom);
            Assert.Equal(JFrom, ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, float.NaN));
            Assert.Equal(JFrom, ShaftJump.Position(JFrom, JNearTop, JFarBottom, legs, true, -5f));
            Assert.True(ShaftJump.Total(legs) < 3f);
        }

        [Fact]
        public void DirectRouteWins()
        {
            var r = ShaftRoute.Choose(50f, 1f, 1f, 1f, 1f, 5f);
            Assert.Equal(ShaftLeg.Direct, r.leg);
            Assert.Equal(50f, r.meters);
        }

        [Fact]
        public void GoesDownWhenOnlyDownWorks()
        {
            var r = ShaftRoute.Choose(null, 10f, null, null, 20f, 7f);
            Assert.Equal(ShaftLeg.Down, r.leg);
            Assert.Equal(37f, r.meters);
        }

        [Fact]
        public void GoesUpWhenOnlyUpWorks()
        {
            var r = ShaftRoute.Choose(null, null, 12f, 8f, null, 7f);
            Assert.Equal(ShaftLeg.Up, r.leg);
            Assert.Equal(27f, r.meters);
        }

        [Fact]
        public void NoLegsMeansNone()
        {
            Assert.Equal(ShaftLeg.None, ShaftRoute.Choose(null, null, null, null, null, 5f).leg);
            Assert.Equal(ShaftLeg.None, ShaftRoute.Choose(null, 5f, null, 5f, null, 5f).leg);
        }

        [Fact]
        public void ShorterViaWinsWhenBothWork()
        {
            Assert.Equal(ShaftLeg.Up, ShaftRoute.Choose(null, 30f, 5f, 5f, 30f, 5f).leg);
            Assert.Equal(ShaftLeg.Down, ShaftRoute.Choose(null, 5f, 30f, 30f, 5f, 5f).leg);
        }

        [Fact]
        public void ShaftMetresCountInTheCost()
        {
            Assert.Equal(40f, ShaftRoute.Choose(null, 10f, null, null, 20f, 10f).meters);
            Assert.Equal(51f + ShaftRoute.SqueezePenalty, ShaftRoute.ShaftMeters(-182f, -233f) + 0f);
        }

        [Fact]
        public void ExitRefusesTheColumnAndTakesTheOtherSide()
        {
            // Column x -1..1, z -1..1. First candidate inside it, second clear.
            var c = new List<(float x, float z)> { (0f, 0f), (4f, 0f) };
            Assert.Equal(1, ShaftRoute.PickExit(c, -1f, -1f, 1f, 1f, 0.6f, new List<(float, float)>()));
        }

        [Fact]
        public void ExitRefusesAPlayerSpot()
        {
            var c = new List<(float x, float z)> { (4f, 0f), (-4f, 0f) };
            var players = new List<(float x, float z)> { (4.5f, 0f) };
            Assert.Equal(1, ShaftRoute.PickExit(c, -1f, -1f, 1f, 1f, 0.6f, players));
        }

        [Fact]
        public void ExitNoneWhenAllRefused()
        {
            var c = new List<(float x, float z)> { (0f, 0f) };
            Assert.Equal(-1, ShaftRoute.PickExit(c, -1f, -1f, 1f, 1f, 0.6f, new List<(float, float)>()));
        }

        [Fact]
        public void SideCandidatesAreBesideTheLandingNotInTheWay()
        {
            var c = ShaftRoute.SideCandidates(5f, 0f, 0f, 0f, 0.5f);
            Assert.Equal(3, c.Count);
            Assert.Equal(5f, c[0].x, 3);
            Assert.Equal(1.5f, System.Math.Abs(c[0].z), 3);
        }

        [Fact]
        public void LogLineText()
        {
            string s = ShaftRoute.CrossLine("Scout", "up", "scouting", (1f, 2f, 3f), (4f, 5f, 6f));
            Assert.Equal("Slime shaft crossing (Scout): up, for scouting, from (1.0, 2.0, 3.0) to (4.0, 5.0, 6.0).", s);
        }
    
        [Fact]
        public void PickExitSkipsSpotUnderSlime()
        {
            var c = new List<(float x, float z)> { (10f, 0f), (12f, 0f) };
            var slimes = new List<(float x, float z, float r)> { (10.2f, 0f, 0.5f) };
            Assert.Equal(1, ShaftRoute.PickExit(c, -1f, -1f, 1f, 1f, 0.5f, new List<(float x, float z)>(), slimes));
        }

        [Fact]
        public void RingIsUsedWhenSideSpotsAreTaken()
        {
            var sides = ShaftRoute.SideCandidates(10f, 0f, 0f, 0f, 0.5f);
            var all = new List<(float x, float z)>(sides);
            all.AddRange(ShaftRoute.RingCandidates(10f, 0f, 0.5f));
            Assert.Equal(3 + 16, all.Count);
            var slimes = new List<(float x, float z, float r)>();
            foreach (var s in sides) slimes.Add((s.x, s.z, 0.5f));
            int pick = ShaftRoute.PickExit(all, -1f, -1f, 1f, 1f, 0.5f, new List<(float x, float z)>(), slimes);
            Assert.True(pick >= 3);
        }

        [Fact]
        public void OtherLevelLegCases()
        {
            Assert.Equal(ShaftLeg.Down, ShaftRoute.OtherLevelLeg(-290f, -334f, -290f, -334f, 4f));
            Assert.Equal(ShaftLeg.Up, ShaftRoute.OtherLevelLeg(-334f, -290f, -290f, -334f, 4f));
            Assert.Equal(ShaftLeg.None, ShaftRoute.OtherLevelLeg(-290f, -292f, -290f, -334f, 4f));
            Assert.Equal(ShaftLeg.None, ShaftRoute.OtherLevelLeg(-290f, -300f, -290f, -334f, 4f));
        }
    }
}
