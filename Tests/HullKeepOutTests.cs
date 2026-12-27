using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HullKeepOutTests
    {
        private static readonly (float x, float z) Min = (-10f, -10f), Max = (10f, 10f);

        private static bool AnySegmentThrough(List<(float x, float z)> path, float margin)
        {
            for (int i = 1; i < path.Count; i++)
                if (HullKeepOut.Crosses(path[i - 1], path[i], Min, Max, margin - 0.01f)) return true;
            return false;
        }

        [Fact] public void Inside_UsesGrownBox()
        {
            Assert.True(HullKeepOut.Inside((0f, 0f), Min, Max, 0f));
            Assert.False(HullKeepOut.Inside((11f, 0f), Min, Max, 0f));
            Assert.True(HullKeepOut.Inside((11f, 0f), Min, Max, 2f));
        }

        [Fact] public void PushOut_GoesToNearestEdge()
        {
            var p = HullKeepOut.PushOut((8f, 1f), Min, Max, 1f);
            Assert.Equal((11f, 1f), p);
            Assert.False(HullKeepOut.Inside(p, Min, Max, 0.99f));
            Assert.Equal((20f, 0f), HullKeepOut.PushOut((20f, 0f), Min, Max, 1f));
        }

        [Fact] public void Detour_SegmentThroughBox_GoesRound()
        {
            var path = HullKeepOut.Detour(new[] { (-20f, 0f), (20f, 0f) }, Min, Max, 1.5f);
            Assert.True(path.Count > 2);
            Assert.False(AnySegmentThrough(path, 1.5f));
            Assert.Equal((-20f, 0f), path[0]);
            Assert.Equal((20f, 0f), path[path.Count - 1]);
        }

        [Fact] public void Detour_DiagonalThroughBox_GoesRound()
        {
            var path = HullKeepOut.Detour(new[] { (-20f, -18f), (18f, 20f) }, Min, Max, 1.5f);
            Assert.False(AnySegmentThrough(path, 1.5f));
        }

        [Fact] public void Detour_ClearSegment_Unchanged()
        {
            var corners = new[] { (-20f, 15f), (20f, 15f) };
            Assert.Equal(corners, HullKeepOut.Detour(corners, Min, Max, 1.5f));
        }

        [Fact] public void Detour_LaneSegmentIsKept()
        {
            var corners = new[] { (-20f, 0f), (20f, 0f) };
            var path = HullKeepOut.Detour(corners, Min, Max, 1.5f, (a, b) => true);
            Assert.Equal(corners, path);
        }

        [Fact] public void ApproachPoint_IsAtStandOff()
        {
            foreach (var p in new[] { (30f, 2f), (-25f, -25f), (0f, 40f) })
            {
                var a = HullKeepOut.ApproachPoint(p, Min, Max, 18f);
                Assert.Equal(18f, ShipHull.Distance(a, Min, Max), 2);
            }
        }

        [Fact] public void ShouldFlyIn_AtTheEdge()
        {
            Assert.True(HullKeepOut.ShouldFlyIn(20f, 20f));
            Assert.False(HullKeepOut.ShouldFlyIn(20.1f, 20f));
        }

        [Fact] public void Filter_SpotsUnderTheHullAreDropped()
        {
            var under = new List<(float x, float z)> { (0f, 0f), (5f, -5f), (11f, 0f) };
            Assert.Empty(HullKeepOut.Filter(under, Min, Max, 1.5f));
            var mixed = new List<(float x, float z)> { (0f, 0f), (30f, 0f) };
            Assert.Equal(new[] { (30f, 0f) }, HullKeepOut.Filter(mixed, Min, Max, 1.5f));
        }
    }
}
