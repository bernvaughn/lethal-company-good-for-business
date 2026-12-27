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

        private static float[] Stage2(int n) => Enumerable.Range(0, n).Select(i => 1.43f + (2.12f - 1.43f) * (i % 7) / 6f).ToArray();

        private static (ChainStrands.Layout layout, StrandSlot[] slots) Build(float[] r, int maxPer = 4, float maxDepth = 18f)
        {
            var layout = new ChainStrands.Layout(r, 0f, maxPer, maxDepth, Min, Max, Door);
            return (layout, layout.AddBatch(r, null));
        }

        private static (float x, float y, float z)[] Poses(StrandSlot[] slots, float[] r, float fold, float t)
            => slots.Select((s, i) => ChainStrands.Pose(s.HingeX, s.HingeZ, s.Side, s.Depth, r[i], fold, t, (2f, 1f), 4f, HingeY)).ToArray();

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
        [InlineData(1, 1)] [InlineData(4, 1)] [InlineData(5, 2)] [InlineData(13, 4)] [InlineData(34, 9)]
        public void StrandsAreSlimesOverMaxPerStrandRoundedUp(int n, int k)
        {
            var (layout, slots) = Build(Stage2(n));
            Assert.Equal(k, layout.Strands);
            var counts = slots.GroupBy(s => s.Strand).Select(g => g.Count()).ToArray();
            Assert.True(counts.Max() <= 4, string.Join(",", counts));
            Assert.True(counts.Max() - counts.Min() <= 1, string.Join(",", counts));
        }

        [Theory]
        [InlineData(2)] [InlineData(3)] [InlineData(6)]
        public void ChainMaxPerStrandIsRead(int maxPer)
        {
            var r = Stage2(13);
            var (layout, slots) = Build(r, maxPer, 60f);
            Assert.Equal((13 + maxPer - 1) / maxPer, layout.Strands);
            Assert.True(slots.GroupBy(s => s.Strand).All(g => g.Count() <= maxPer));
        }

        [Theory]
        [InlineData(4)] [InlineData(5)] [InlineData(13)] [InlineData(34)]
        public void BiggestHangNearestTheHullAndNoCentreIsTooDeep(int n)
        {
            var r = Stage2(n);
            var (_, slots) = Build(r);
            Assert.True(slots.Max(s => s.Depth) <= 18f, "depth cap");
            foreach (var g in slots.Select((s, i) => (s, r: r[i])).GroupBy(x => x.s.Strand))
            {
                var ordered = g.OrderBy(x => x.s.Depth).Select(x => x.r).ToArray();
                for (int i = 1; i < ordered.Length; i++) Assert.True(ordered[i] <= ordered[i - 1] + 1e-4f);
            }
        }

        [Fact]
        public void BigSlimesForceMoreStrandsUnderTheDepthCap()
        {
            var r = Enumerable.Repeat(3f, 13).ToArray(); // 3.0 m: four would hang to 23 m
            var (layout, slots) = Build(r);
            Assert.True(layout.Strands > 4);
            Assert.True(slots.Max(s => s.Depth) <= 18f);
            Assert.True(slots.GroupBy(s => s.Strand).All(g => g.Count() <= 4));
            // A smaller cap gives shorter strands, not deeper ones.
            var (l2, s2) = Build(Stage2(13), 4, 10f);
            Assert.True(l2.Strands > 4);
            Assert.True(s2.Max(s => s.Depth) <= 10f);
        }

        [Theory]
        [InlineData(1)] [InlineData(2)] [InlineData(4)]
        public void UpToFourSlimesHangOnOneStrandAtTheMiddleOfTheSideFarthestFromTheDoor(int n)
        {
            var (layout, slots) = Build(Stage2(n));
            Assert.Equal(1, layout.Strands);
            Assert.All(slots, s => { Assert.Equal(2, s.Side); Assert.Equal(0f, s.HingeX, 3); Assert.Equal(Min.z, s.HingeZ, 3); });
        }

        [Fact]
        public void The34SlimesNeedASecondRingAndNoHingeIsInTheDoorLane()
        {
            var (layout, slots) = Build(Stage2(34));
            Assert.Equal(2, layout.Rings);
            for (int i = 0; i < layout.Strands; i++)
            {
                var h = layout.Hinge(i);
                if (h.Side == 3) Assert.True(Math.Abs(h.X - Door.x) >= ChainStrands.DoorHalfLane);
            }
            Assert.All(slots, s => Assert.True(ChainStrands.RowReach(s.Depth, 2.12f) <= ChainStrands.MaxRowReach));
        }

        [Theory]
        [InlineData(4)] [InlineData(5)] [InlineData(13)] [InlineData(34)]
        public void NoPlaceTouchesTheHullOrAnotherSlimeAtAnyFold(int n)
        {
            var r = Stage2(n);
            var (_, slots) = Build(r);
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
        public void NoPlaceTouchesTheDoorLaneAtAnyFold()
        {
            var r = Stage2(34);
            var (_, slots) = Build(r);
            foreach (float fold in new[] { 0f, 0.5f, 1f })
                for (float t = 0f; t < 60f; t += 3.1f)
                {
                    var p = Poses(slots, r, fold, t);
                    for (int i = 0; i < p.Length; i++)
                        Assert.False(Math.Abs(p[i].x - Door.x) < ChainStrands.DoorHalfLane + r[i] && p[i].z > Max.z - 0.5f && p[i].y < HingeY + 4f && fold < 0.01f, $"slime {i} in the door lane");
                }
        }

        [Fact]
        public void AdoptedSlimesJoinTheShortestStrandAndNeverBreakTheLimits()
        {
            var r = Stage2(8);
            var layout = new ChainStrands.Layout(r, 0f, 4, 18f, Min, Max, Door);
            layout.AddBatch(r, null);
            for (int i = 0; i < 5; i++) layout.Add(2f, null);
            Assert.All(layout.Counts(), c => Assert.True(c <= 4));
            Assert.Equal(13, layout.Counts().Sum());
            Assert.True(layout.DeepestCentre() <= 18f);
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
            var p = ChainStrands.Pose(0f, -8f, 2, 10f, 2f, 1f, 3f, (0f, 0f), 0f, HingeY);
            Assert.Equal(HingeY + l.y, p.y, 3);
        }

        [Fact]
        public void ARowLiesFlatBesideTheHull()
        {
            var p = ChainStrands.Pose(0f, -8f, 2, 8f, 2f, 0f, 0f, (0f, 0f), 0f, HingeY);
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
