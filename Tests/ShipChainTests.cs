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

        [Fact]
        public void JoinDurationsKeepTheOrderOfArrival()
        {
            // Three slimes start together. The nearest is first, so each later one arrives later even if it is closer to the anchor.
            float[] dist = { 30f, 5f, 4f };
            float prev = 0f, last = -1f;
            foreach (var d in dist)
            {
                float dur = ShipChain.JoinDuration(d, OrbitFloat.FlySpeed, prev);
                Assert.InRange(dur, 2f, 8f);
                Assert.True(dur > last || dur == 8f);
                last = dur; prev = dur;
            }
        }

        [Fact]
        public void TheLowestLinkDropsFirstWhenTheGroundNears()
        {
            var r = new[] { 2f, 2f, 2f };
            var s = ShipChain.Depths(r);
            float reachBottom = ShipChain.Reach(s[2], r[2]);
            Assert.False(ShipChain.ShouldDrop(reachBottom, 60f, ShipChain.DropClearance));
            Assert.True(ShipChain.ShouldDrop(reachBottom, reachBottom + 2f, ShipChain.DropClearance));
            // With the bottom link gone, the next one needs the ground closer.
            float reachNext = ShipChain.Reach(s[1], r[1]);
            Assert.False(ShipChain.ShouldDrop(reachNext, reachBottom + 2f, ShipChain.DropClearance));
            Assert.False(ShipChain.ShouldDrop(reachBottom, -1f, ShipChain.DropClearance)); // no ground below: no drop
        }

        [Fact]
        public void AChainThatWouldReachTheGroundDropsTheLowestLinksEarly()
        {
            var r = Radii(8);
            var s = ShipChain.Depths(r);
            int n = r.Length;
            float ground = 14f; // the hull is 14 m up: the whole chain is longer than that
            var dropped = new List<int>();
            while (n > 0 && ShipChain.ShouldDrop(ShipChain.Reach(s[n - 1], r[n - 1]), ground, ShipChain.DropClearance))
            {
                dropped.Add(n - 1);
                n--;
            }
            Assert.NotEmpty(dropped);
            Assert.Equal(r.Length - 1, dropped[0]);
            Assert.True(n > 0, "the top links stay");
            Assert.True(ShipChain.Reach(s[n - 1], r[n - 1]) + ShipChain.DropClearance < ground);
        }

        [Fact]
        public void StragglersAreAppendedWithoutMovingTheLinks()
        {
            var first = new[] { 1.4f, 2.1f };
            var before = ShipChain.Depths(first);
            var all = ShipChain.AppendStragglers(first, new[] { 3f, 2f });
            Assert.Equal(4, all.Length);
            Assert.Equal(before[0], all[0]);
            Assert.Equal(before[1], all[1]);
            Assert.True(all[2] > all[1] && all[3] > all[2]);
            Assert.Equal(all, ShipChain.AppendStragglers(first, new[] { 3f, 2f }));
        }

        [Fact]
        public void ReleaseGoesFromTheBottomOneByOne()
        {
            Assert.Equal(10f, ShipChain.ReleaseTime(0, 10f));
            Assert.Equal(10f + 2f * ShipChain.ReleaseIntervalSeconds, ShipChain.ReleaseTime(2, 10f), 3);
        }
    }
}
