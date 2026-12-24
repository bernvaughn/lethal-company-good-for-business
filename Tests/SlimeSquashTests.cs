using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeSquashTests
    {
        [Fact]
        public void ScaleKeepsVolume()
        {
            for (float s = 0.7f; s <= 1.3f; s += 0.05f)
            {
                var (xz, y) = SlimeSquash.Scale(s);
                Assert.Equal(1f, xz * xz * y, 4);
            }
        }

        [Fact]
        public void BottomStaysOnFloor()
        {
            const float floorY = -0.35f, d = 1f;
            foreach (var s in new[] { 0.75f, 0.9f, 1f, 1.1f, 1.25f })
                Assert.Equal(0f, SlimeSquash.BodyLift(floorY * -d, s) - 0.35f * s, 4);
        }

        [Fact]
        public void BobStaysInRangeAndReachesBothEnds()
        {
            float lo = 9f, hi = 0f;
            for (float t = 0; t < 1.5f; t += 0.001f)
            {
                float s = SlimeSquash.Bob(t, 0.3f);
                lo = Math.Min(lo, s);
                hi = Math.Max(hi, s);
            }
            Assert.InRange(lo, 1f - SlimeSquash.BobAmount - 1e-3f, 1f - SlimeSquash.BobAmount + 0.01f);
            Assert.InRange(hi, 1f + SlimeSquash.BobAmount - 0.01f, 1f + SlimeSquash.BobAmount + 1e-3f);
        }

        [Fact]
        public void HopSquashesStretchesAndSettles()
        {
            Assert.True(SlimeSquash.Hop(HopPhase.TakeOff, 1f, 0f) <= 0.8f + 1e-4f);
            float max = 0f;
            for (float t = 0; t <= 1f; t += 0.01f) max = Math.Max(max, SlimeSquash.Hop(HopPhase.Air, t, 0f));
            Assert.InRange(max, 1.01f, 1f + SlimeSquash.HopAmount + 1e-4f);
            float min = 9f, over = 0f;
            for (float t = 0; t < SlimeSquash.SettleSeconds; t += 0.001f)
            {
                float s = SlimeSquash.Hop(HopPhase.None, 0f, t);
                min = Math.Min(min, s);
                over = Math.Max(over, s);
            }
            Assert.InRange(min, 1f - SlimeSquash.HopAmount - 1e-3f, 0.8f);
            Assert.True(over > 1.03f);
            Assert.Equal(1f, SlimeSquash.Hop(HopPhase.None, 0f, SlimeSquash.SettleSeconds));
            Assert.Equal(1f, SlimeSquash.Hop(HopPhase.None, 0f, 5f));
        }

        [Fact]
        public void CurveIsContinuousAtBoundaries()
        {
            Assert.True(Math.Abs(SlimeSquash.Hop(HopPhase.TakeOff, 1f, 0f) - SlimeSquash.Hop(HopPhase.Air, 0f, 0f)) < 0.02f);
            Assert.True(Math.Abs(SlimeSquash.Hop(HopPhase.Air, 1f, 0f) - SlimeSquash.Hop(HopPhase.None, 0f, 0f)) < 0.02f);
            Assert.True(Math.Abs(SlimeSquash.Hop(HopPhase.TakeOff, 0f, 0f) - 1f) < 0.02f);
        }
    
        [Fact]
        public void SqueezeIsDeeperThanTakeOff()
        {
            Assert.Equal(1f, SlimeSquash.Hop(HopPhase.Squeeze, 0f, 0f), 3);
            Assert.True(SlimeSquash.Hop(HopPhase.Squeeze, 1f, 0f) < SlimeSquash.Hop(HopPhase.TakeOff, 1f, 0f));
            Assert.True(SlimeSquash.Hop(HopPhase.Squeeze, 1f, 0f) >= 0.5f);
        }
}
}
