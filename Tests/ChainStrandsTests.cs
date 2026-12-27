using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ChainStrandsTests
    {
        private static readonly (float x, float z) Min = (-6f, -8f), Max = (6f, 8f), Door = (0f, 8f);
        private const float Bottom = -4f, Top = 4f, HingeY = Bottom - ShipChain.PivotGap;

        private static float[] Radii(int n) => Enumerable.Range(0, n).Select(i => i % 3 == 0 ? 1.4f : i % 3 == 1 ? 2.1f : 3.0f).ToArray();

        private static (float x, float y, float z)[] Poses(StrandSlot[] slots, float[] r, float fold, float t)
            => slots.Select((s, i) => ChainStrands.Pose(s.Side, s.Depth, r[i], fold, t, (2f, 1f), 4f, Min, Max, HingeY)).ToArray();

        // Distance from a point to the hull box (zero inside).
        private static float HullDistance((float x, float y, float z) p)
        {
            float dx = Math.Max(Math.Max(Min.x - p.x, 0f), p.x - Max.x);
            float dy = Math.Max(Math.Max(Bottom - p.y, 0f), p.y - Top);
            float dz = Math.Max(Math.Max(Min.z - p.z, 0f), p.z - Max.z);
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
            => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

        [Theory]
        [InlineData(1, 1)] [InlineData(4, 1)] [InlineData(5, 2)] [InlineData(8, 2)] [InlineData(11, 3)] [InlineData(13, 3)]
        public void StrandCountGrowsWithTheSlimes(int n, int k) => Assert.Equal(k, ChainStrands.StrandCount(n));

        [Theory]
        [InlineData(11)] [InlineData(13)]
        public void StrandsAvoidTheDoorSideAndShareTheSlimes(int n)
        {
            var layout = new ChainStrands.Layout(n, Min, Max, Door);
            var slots = layout.AddBatch(Radii(n), null);
            Assert.Equal(3, slots.Select(s => s.Side).Distinct().Count());
            Assert.DoesNotContain(slots, s => s.Side == 3); // +z is the door side
            var counts = slots.GroupBy(s => s.Side).Select(g => g.Count()).ToArray();
            Assert.True(counts.Max() - counts.Min() <= 2, string.Join(",", counts));
        }

        [Theory]
        [InlineData(11)] [InlineData(13)]
        public void EveryPlaceIsFreeFromTheStartAndFitsTheSpaceAroundTheShip(int n)
        {
            var r = Radii(n);
            var slots = new ChainStrands.Layout(n, Min, Max, Door).AddBatch(r, null);
            // A place does not depend on another one being filled: the depth of a place is fixed by the sizes alone.
            foreach (var s in slots) Assert.True(s.Depth > 0f);
            for (int i = 0; i < n; i++)
                Assert.True(ChainStrands.RowReach(slots[i].Depth, r[i]) <= ChainStrands.MaxRowReach, $"slime {i} row reach");
        }

        [Theory]
        [InlineData(11)] [InlineData(13)]
        public void NoPlaceTouchesTheHullOrAnotherSlimeAtAnyFold(int n)
        {
            var r = Radii(n);
            var slots = new ChainStrands.Layout(n, Min, Max, Door).AddBatch(r, null);
            foreach (float fold in new[] { 0f, 0.1f, 0.25f, 0.5f, 0.75f, 0.9f, 1f })
                for (float t = 0f; t < 60f; t += 1.7f)
                {
                    var p = Poses(slots, r, fold, t);
                    for (int i = 0; i < n; i++)
                    {
                        Assert.True(HullDistance(p[i]) >= r[i] * 0.98f, $"slime {i} in the hull at fold {fold}, t {t}: {HullDistance(p[i])} < {r[i]}");
                        for (int j = i + 1; j < n; j++)
                            Assert.True(Dist(p[i], p[j]) >= (r[i] + r[j]) * 0.98f, $"slimes {i},{j} overlap at fold {fold}, t {t}");
                    }
                }
        }

        [Fact]
        public void TheFoldMovesFromRowToHangingAndBack()
        {
            Assert.Equal(0f, ChainStrands.Fold(5f, 5f, 1f), 3);
            Assert.Equal(1f, ChainStrands.Fold(5f + ChainStrands.FoldSeconds, 5f, 1f), 3);
            Assert.Equal(1f, ChainStrands.Fold(5f, 5f, -1f), 3);
            Assert.Equal(0f, ChainStrands.Fold(5f + ChainStrands.FoldSeconds, 5f, -1f), 3);
            Assert.Equal(0f, ChainStrands.Fold(99f, 0f, 0f));
            // Hanging at fold 1 is the plain chain pose.
            var l = ShipChain.LinkPose(10f, 3f, (0f, 0f), 0f);
            var p = ChainStrands.Pose(2, 10f, 2f, 1f, 3f, (0f, 0f), 0f, Min, Max, HingeY);
            Assert.Equal(HingeY + l.y, p.y, 3);
        }

        [Fact]
        public void ARowLiesFlatBesideTheHull()
        {
            var p = ChainStrands.Pose(2, 8f, 2f, 0f, 0f, (0f, 0f), 0f, Min, Max, HingeY);
            Assert.True(p.z < Min.z - 7f);
            Assert.InRange(p.y, HingeY, HingeY + 2f + 0.01f);
        }

        [Fact]
        public void ALateSlimeFliesFasterAndTheTeleportIsTheLastResort()
        {
            var near = ChainStrands.JoinFlight(16f, 8f, 8f);
            Assert.True(near.Arrives);
            Assert.Equal(2f, near.Seconds, 2);
            var far = ChainStrands.JoinFlight(120f, 8f, 8f); // 15 m/s: faster than 8, within 24
            Assert.True(far.Arrives);
            Assert.True(far.Seconds <= 8.001f);
            Assert.True(120f / far.Seconds > 8f);
            Assert.False(ChainStrands.JoinFlight(250f, 8f, 8f).Arrives); // beyond 24 m/s x 8 s
            Assert.False(ChainStrands.JoinFlight(5f, 8f, 0f).Arrives);   // no time left
        }

        [Fact]
        public void TheWatchdogMovesAPointInsideTheHullBelowIt()
        {
            var inside = ChainStrands.SafeStart((1f, 0f, 1f), 2f, Min, Max, Bottom, Top);
            Assert.True(HullDistance(inside) >= 2f);
            var outside = (x: 20f, y: -2f, z: 0f);
            Assert.Equal(outside, ChainStrands.SafeStart(outside, 2f, Min, Max, Bottom, Top));
        }

        [Fact]
        public void StrandsSwingDownWhenHighAndUpWhenNearTheGround()
        {
            Assert.False(ChainStrands.ShouldSwingDown(20f, 25f, 3f, 1f));
            Assert.True(ChainStrands.ShouldSwingDown(40f, 25f, 3f, 1f));
            Assert.False(ChainStrands.ShouldSwingDown(-1f, 25f, 3f, 2f));
            Assert.True(ChainStrands.ShouldSwingDown(-1f, 25f, 3f, ChainStrands.FallbackSwingSeconds + 1f));
            Assert.False(ChainStrands.ShouldSwingUp(100f, 25f, 3f));
            Assert.True(ChainStrands.ShouldSwingUp(35f, 25f, 3f));
        }
    }
}
