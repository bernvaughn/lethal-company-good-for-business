using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoRestTests
    {
        // Door at the origin, the normal points out (+z); inside is -z.
        private static readonly (float x, float z) Door = (0f, 0f);
        private static readonly (float x, float z) Normal = (0f, 1f);
        private static readonly (float x, float z) Bag = (0f, -1f);
        private const float Lane = 1.5f, R = 0.6f;

        private static List<(float x, float y, float z)> Grid()
        {
            var cells = new List<(float x, float y, float z)>();
            for (float x = -12f; x <= 12f; x += 0.75f)
                for (float z = -15f; z <= 2f; z += 0.75f) cells.Add((x, 0f, z));
            return cells;
        }

        [Theory]
        [InlineData(0f, -0.5f)]   // in the doorway
        [InlineData(5f, -2.9f)]   // beside the lane but under 3 m inside
        [InlineData(0f, -6f)]     // inside the lane
        [InlineData(0.5f, -1.2f)] // on the bag
        public void RefusesDoorwayLaneAndBag(float x, float z)
            => Assert.False(CasinoRest.Qualifies((x, z), R, Door, Normal, Lane, Bag, null!));

        [Fact]
        public void AcceptsASideCellThreeMetresInside()
            => Assert.True(CasinoRest.Qualifies((6f, -4f), R, Door, Normal, Lane, Bag, null!));

        [Fact]
        public void EveryOrderedCellQualifiesAndASideCellComesFirst()
        {
            var order = CasinoRest.Order(Grid(), Door, Normal, Lane, Bag, R, null!, (0f, -0.5f));
            Assert.NotEmpty(order);
            Assert.All(order, c => Assert.True(CasinoRest.Qualifies((c.x, c.z), R, Door, Normal, Lane, Bag, null!)));
            Assert.True(CasinoRest.Lateral((order[0].x, order[0].z), Door, Normal) >= Lane + R);
            Assert.InRange(CasinoRest.InsideBy((order[0].x, order[0].z), Door, Normal), 3f, 8f);
        }

        [Fact]
        public void TwoSlimesGetTwoSpotsThatAreApart()
        {
            var first = CasinoRest.Order(Grid(), Door, Normal, Lane, Bag, R, null!, (0f, -0.5f))[0];
            var others = new List<(float x, float z, float r)> { (first.x, first.z, R) };
            var second = CasinoRest.Order(Grid(), Door, Normal, Lane, Bag, R, others, (0f, -0.5f))[0];
            float d = (float)System.Math.Sqrt((first.x - second.x) * (first.x - second.x) + (first.z - second.z) * (first.z - second.z));
            Assert.True(d >= R + R + LaunchSpots.ApartExtra);
        }

        [Fact]
        public void NoCellsGivesNoSpot()
            => Assert.Empty(CasinoRest.Order(new List<(float x, float y, float z)> { (0f, 0f, -0.5f) }, Door, Normal, Lane, Bag, R, null!, (0f, 0f)));

        [Fact]
        public void LineSaysHowFarInsideAndBesideTheLane()
        {
            var line = CasinoRest.Line((6f, -4f), Door, Normal, Lane);
            Assert.Contains("4.0 m inside", line);
            Assert.Contains("4.5 m beside the door lane", line);
        }
    }
}
