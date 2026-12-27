using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoDoorwayTests
    {
        // Rays from inside the room go south (-z) and leave through the gap in the south wall.
        private static List<CasinoDoorway.Exit> Gap(float x0, float x1, float z, float dirZ = -1f)
        {
            var l = new List<CasinoDoorway.Exit>();
            for (float x = x0; x <= x1 + 0.001f; x += 0.4f) l.Add(new CasinoDoorway.Exit(x, z, 0f, dirZ));
            return l;
        }

        [Fact]
        public void OneThreeMeterGapGivesOneDoor()
        {
            var o = CasinoDoorway.Openings(Gap(-13.5f, -10.5f, 4f));
            var d = Assert.Single(o);
            Assert.InRange(d.Width, 2.7f, 3.1f);
            Assert.InRange(d.X, -12.2f, -11.8f);
            Assert.Equal(4f, d.Z, 2);
            Assert.True(d.NormalZ < -0.99f); // faces out, south
        }

        [Fact]
        public void TheGapNearestTheShipWins()
        {
            var all = Gap(-13.5f, -10.5f, 4f);
            all.AddRange(Gap(20f, 23f, 6f));
            var o = CasinoDoorway.Openings(all);
            Assert.Equal(2, o.Count);
            Assert.True(CasinoDoorway.Choose(o, 1f, -3f, out var near));
            Assert.InRange(near.X, -13f, -11f);
            Assert.True(CasinoDoorway.Choose(o, 25f, 0f, out var far));
            Assert.InRange(far.X, 20f, 23f);
        }

        [Fact]
        public void AThinGapIsRefused()
        {
            Assert.Empty(CasinoDoorway.Openings(Gap(-12f, -11.2f, 4f)));
        }

        [Fact]
        public void NoPointsGiveNoDoor()
        {
            Assert.Empty(CasinoDoorway.Openings(new List<CasinoDoorway.Exit>()));
            Assert.False(CasinoDoorway.Choose(new List<CasinoOpening>(), 0f, 0f, out _));
        }

        [Fact]
        public void TheNormalFollowsTheRayDirection()
        {
            var o = CasinoDoorway.Openings(Gap(0f, 3f, 0f, 1f));
            Assert.True(Assert.Single(o).NormalZ > 0.99f);
        }
    }
}
