using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShaftRouteTests
    {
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
    }
}
