using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BananaMeshTests
    {
        [Fact]
        public void CountsMatch()
        {
            var m = BananaMesh.Tube(0.2f, 0.03f, 0.01f, 70f, 10, 6);
            Assert.Equal(11 * 7, m.VertexCount);
            Assert.Equal(10 * 6 * 6, m.Triangles.Length);
            Assert.All(m.Triangles, t => Assert.InRange(t, 0, m.VertexCount - 1));
        }

        [Fact]
        public void TipsAreThinnerThanTheMiddle()
        {
            var m = BananaMesh.Tube(0.2f, 0.03f, 0.005f, 0f, 10, 8);
            float Spread(int row) => Enumerable.Range(0, 9).Max(j => System.Math.Abs(m.Positions[(row * 9 + j) * 3 + 2]));
            Assert.True(Spread(0) < 0.01f);
            Assert.True(Spread(5) > 0.029f);
        }

        [Fact]
        public void BentTubeRisesAtTheEnds()
        {
            var m = BananaMesh.Tube(0.2f, 0.03f, 0.005f, 80f, 10, 8);
            float Mid(int row) => Enumerable.Range(0, 8).Average(j => m.Positions[(row * 9 + j) * 3 + 1]);
            Assert.True(Mid(0) > Mid(5));
            Assert.True(Mid(10) > Mid(5));
        }

        [Fact]
        public void StraightTubeIsFlat()
        {
            var m = BananaMesh.Tube(0.1f, 0.02f, 0.02f, 0f, 4, 6);
            Assert.Equal(-0.05f, m.Positions[0], 3);
        }
    }
}
