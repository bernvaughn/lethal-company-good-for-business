using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PropFitTests
    {
        private static (float[] Size, float[] Center) Local(float[] world, float[] c, float[] root)
        {
            PropFit.LocalBox(world[0], world[1], world[2], c[0], c[1], c[2], root[0], root[1], root[2],
                out var a, out var b, out var d, out var e, out var f, out var g);
            return (new[] { a, b, d }, new[] { e, f, g });
        }

        [Theory]
        [InlineData(0.05f, 0.05f, 0.05f)]
        [InlineData(1f, 1f, 1f)]
        [InlineData(0.05f, 0.5f, 1f)]
        public void WorldBoxCoversTheBody(float rx, float ry, float rz)
        {
            var w = DeadSlimeBox.Width;
            var h = DeadSlimeBox.Height;
            var (size, center) = Local(new[] { w, h, w }, new[] { 0f, h * 0.5f, 0f }, new[] { rx, ry, rz });
            var root = new[] { rx, ry, rz };
            // World size is local size times root scale. It must cover the body width and height.
            Assert.True(size[0] * root[0] >= w - 1e-4f);
            Assert.True(size[2] * root[2] >= w - 1e-4f);
            Assert.True(size[1] * root[1] >= h - 1e-4f);
            // The box bottom stays on the floor of the body.
            Assert.True(center[1] * root[1] - size[1] * root[1] * 0.5f <= 1e-4f);
        }

        [Fact]
        public void ThinPuddleIsClampedToTheMinimum()
        {
            var (size, _) = Local(new[] { 0.3f, 0.02f, 0.3f }, new[] { 0f, 0.01f, 0f }, new[] { 1f, 1f, 1f });
            Assert.Equal(PropFit.MinAxis, size[1], 4);
        }

        [Fact]
        public void BrokenScaleDoesNotDivideByZero()
        {
            var (size, _) = Local(new[] { 0.3f, 0.3f, 0.3f }, new[] { 0f, 0f, 0f }, new[] { 0f, 0f, 0f });
            Assert.Equal(0.3f, size[0], 4);
        }

        [Fact]
        public void BodySizesMatchTheSlimeBall()
        {
            Assert.Equal(0.286f, DeadSlimeBox.Width, 3);
            Assert.True(DeadSlimeBox.Height > 0.1f && DeadSlimeBox.Height < 0.13f);
        }
    }
}
