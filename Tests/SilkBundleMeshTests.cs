using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SilkBundleMeshTests
    {
        [Fact]
        public void SizesAgree()
        {
            var m = SilkBundleMesh.Spindle(0.3f, 0.07f, 0.6f, 14, 12);
            Assert.Equal(15 * 13, m.VertexCount);
            Assert.Equal(m.VertexCount * 3, m.Normals.Length);
            Assert.Equal(m.VertexCount * 2, m.Uvs.Length);
            Assert.Equal(14 * 12 * 6, m.Triangles.Length);
            Assert.All(m.Triangles, t => Assert.InRange(t, 0, m.VertexCount - 1));
        }

        [Fact]
        public void TipsCloseAndTheMiddleIsFull()
        {
            var m = SilkBundleMesh.Spindle(0.3f, 0.07f, 0.6f, 14, 12);
            float Radius(int row) => Enumerable.Range(0, 13).Max(j => { int v = row * 13 + j; return (float)System.Math.Sqrt(m.Positions[v * 3 + 1] * m.Positions[v * 3 + 1] + m.Positions[v * 3 + 2] * m.Positions[v * 3 + 2]); });
            Assert.True(Radius(0) < 1e-4f);
            Assert.True(Radius(14) < 1e-4f);
            Assert.InRange(Radius(7), 0.069f, 0.071f);
        }

        [Fact]
        public void LengthIsCentredOnTheOrigin()
        {
            var m = SilkBundleMesh.Spindle(0.3f, 0.07f);
            var xs = Enumerable.Range(0, m.VertexCount).Select(v => m.Positions[v * 3]).ToArray();
            Assert.Equal(-0.15f, xs.Min(), 3);
            Assert.Equal(0.15f, xs.Max(), 3);
        }

        [Fact]
        public void NormalsAreUnitLengthAndFinite()
        {
            var m = SilkBundleMesh.Spindle(0.3f, 0.07f);
            for (int v = 0; v < m.VertexCount; v++)
            {
                float x = m.Normals[v * 3], y = m.Normals[v * 3 + 1], z = m.Normals[v * 3 + 2];
                Assert.False(float.IsNaN(x + y + z));
                Assert.InRange(x * x + y * y + z * z, 0.98f, 1.02f);
            }
        }

        [Fact]
        public void BadArgumentsAreClamped()
        {
            var m = SilkBundleMesh.Spindle(0.3f, 0.07f, -1f, 0, 0);
            Assert.True(m.VertexCount > 0);
        }
    }
}
