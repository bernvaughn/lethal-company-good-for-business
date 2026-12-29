using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShipChainTests
    {
        private static float[] Radii(int n) => Enumerable.Range(0, n).Select(i => i % 3 == 0 ? 1.4f : i % 3 == 1 ? 2.1f : 3.0f).ToArray();

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
            => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

        [Theory]
        [InlineData(1)] [InlineData(3)] [InlineData(8)]
        public void DepthsGrowInChainOrder(int n)
        {
            var s = ShipChain.Depths(Radii(n));
            Assert.Equal(n, s.Length);
            for (int k = 1; k < n; k++) Assert.True(s[k] > s[k - 1]);
        }

        [Theory]
        [InlineData(1)] [InlineData(3)] [InlineData(8)]
        public void LinksKeepApartAndStayUnderTheHull(int n)
        {
            var r = Radii(n);
            var s = ShipChain.Depths(r);
            foreach (var trail in new[] { (0f, 0f), (6f, 0f), (-8f, 5f), (0f, -20f) })
                for (float t = 0f; t < 60f; t += 0.37f)
                {
                    var pose = s.Select(d => ShipChain.LinkPose(d, t, trail, 7f)).ToArray();
                    for (int i = 0; i < n; i++)
                    {
                        Assert.True(-pose[i].y - r[i] >= 0f, $"link {i} above the hull bottom");
                        for (int j = i + 1; j < n; j++)
                            Assert.True(Dist(pose[i], pose[j]) >= r[i] + r[j] + ShipChain.Gap * 0.9f, $"links {i},{j} at t={t}");
                    }
                }
        }

        [Fact]
        public void TheChainTrailsAwayFromTheMotionAndIsCapped()
        {
            var still = ShipChain.LinkPose(10f, 0f, (0f, 0f), 0f);
            var moving = ShipChain.LinkPose(10f, 0f, (5f, 0f), 5f);
            Assert.True(moving.x < still.x); // the ship moves +x, the chain leans -x
            var l = ShipChain.Lean(3f, (500f, 500f), 100f);
            Assert.True(Math.Sqrt(l.x * l.x + l.z * l.z) <= ShipChain.MaxLean + 1e-4f);
        }

        [Fact]
        public void TheChainSwaysAndIsTheSameOnEveryScreen()
        {
            var a = ShipChain.LinkPose(8f, 1f, (0f, 0f), 0f);
            var b = ShipChain.LinkPose(8f, 4f, (0f, 0f), 0f);
            Assert.NotEqual(a.x, b.x);
            Assert.Equal(a, ShipChain.LinkPose(8f, 1f, (0f, 0f), 0f));
        }
    }
}
