using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorSqueezeTests
    {
        private static readonly float[] Doors = { 1.5f, 2.0f, 2.5f };

        [Theory]
        [InlineData(1.63f, 0.3f)]
        [InlineData(1.63f, 0.5f)]
        [InlineData(1.63f, 0.8f)]
        [InlineData(1.63f, 1.0f)]
        [InlineData(3.2f, 0.3f)]
        [InlineData(3.2f, 0.5f)]
        public void DrawnScaleKeepsToTheLimitsAndTheVolume(float body, float share)
        {
            var (l, h, d) = DoorSqueeze.DrawnScale(body, body * share, DoorSqueeze.Margin, 0.65f, 1.15f);
            Assert.True(l >= 0.65f - 1e-4f && l <= 1f);
            Assert.True(h <= 1.15f + 1e-4f && h >= 1f);
            Assert.InRange(l * h * d, 0.999f, 1.001f);
            Assert.True(d >= h - 1e-4f);
            Assert.True(l >= DoorSqueeze.Scale(body, body * share, DoorSqueeze.Margin).lateral - 1e-4f);
        }

        [Fact]
        public void DrawnScaleHonoursCustomLimitsAndClampsBadOnes()
        {
            var a = DoorSqueeze.DrawnScale(1.63f, 0.5f, DoorSqueeze.Margin, 0.3f, 2f);
            Assert.True(a.lateral < 0.5f && a.height > 1.15f);
            var b = DoorSqueeze.DrawnScale(1.63f, 0.5f, DoorSqueeze.Margin, 0f, 5f);
            Assert.True(b.lateral >= 0.3f - 1e-4f && b.height <= 2f + 1e-4f);
            var c = DoorSqueeze.DrawnScale(1.63f, 0.5f, DoorSqueeze.Margin, 5f, 0f);
            Assert.Equal(1f, c.lateral);
            Assert.Equal(1f, c.height);
        }

        [Fact]
        public void DrawnScaleWithUnknownOpeningIsValid()
        {
            var (l, h, d) = DoorSqueeze.DrawnScale(1.63f, 0f, DoorSqueeze.Margin, 0.65f, 1.15f);
            Assert.True(l >= 0.65f && h <= 1.15f && d > 0f);
        }

        [Fact]
        public void TheDeepCrouchIsInsideTheDrawnLimits()
        {
            var (xz, y) = SlimeSquash.Scale(SlimeSquash.Hop(HopPhase.Squeeze, 1f, 0f));
            Assert.True(xz >= 0.65f - 1e-4f || xz >= 1f);
            Assert.True(y <= 1.15f);
        }

        [Fact]
        public void TheSqueezedBodyFitsTheDoorAtEverySizeStage()
        {
            foreach (var scale in SizeStages.ParseScales(SizeStages.DefaultScales))
                foreach (var door in Doors)
                {
                    float body = SlimeBody.WorldRadius(scale, 1f) * 2f;
                    // The body width and two wider widths.
                    foreach (float width in new[] { body, door * 1.2f, door * 1.5f })
                    {
                        var (lateral, height, depth) = DoorSqueeze.Scale(width, door, DoorSqueeze.Margin);
                        Assert.True(width * lateral <= door - DoorSqueeze.Margin + 1e-3f, $"width {width} door {door}: squeezed width {width * lateral}");
                        Assert.True(lateral <= 1f && height >= 1f && depth > 0f);
                        Assert.InRange(lateral * height * depth, 0.999f, 1.001f);
                    }
                }
        }

        [Fact]
        public void AnUnknownDoorWidthStillSqueezesNarrower()
        {
            var (lateral, height, depth) = DoorSqueeze.Scale(2.5f, 0f, DoorSqueeze.Margin);
            Assert.Equal(DoorSqueeze.UnknownLateral, lateral, 3);
            Assert.InRange(lateral * height * depth, 0.999f, 1.001f);
        }

        [Fact]
        public void ASlimeThatFitsIsNotWidened()
        {
            var (lateral, _, _) = DoorSqueeze.Scale(0.5f, 2f, DoorSqueeze.Margin);
            Assert.Equal(1f, lateral, 3);
        }

        [Fact]
        public void TheHeightNeverPassesTheCap()
        {
            var (lateral, height, depth) = DoorSqueeze.Scale(10f, 1.5f, DoorSqueeze.Margin);
            Assert.True(height <= DoorSqueeze.MaxHeight + 1e-4f);
            Assert.InRange(lateral * height * depth, 0.999f, 1.001f);
        }

        [Fact]
        public void ThePoseStartsAtTheInsideAndEndsAtFullSizeOutside()
        {
            var start = DoorSqueeze.Pose(0f);
            Assert.Equal(0f, start.progress);
            Assert.Equal(0f, start.weight);
            var end = DoorSqueeze.Pose(DoorSqueeze.TotalSeconds);
            Assert.Equal(1f, end.progress);
            Assert.Equal(0f, end.weight);
            var full = DoorSqueeze.Scale(2.6f, 2f, DoorSqueeze.Margin);
            var (l, h, d) = DoorSqueeze.Blend(full, end.weight);
            Assert.Equal((1f, 1f, 1f), (l, h, d));
        }

        [Fact]
        public void TheSlimeIsFullySqueezedWhileItPassesThrough()
        {
            for (float t = DoorSqueeze.NarrowSeconds; t <= DoorSqueeze.NarrowSeconds + DoorSqueeze.SlideSeconds; t += 0.05f)
                Assert.Equal(1f, DoorSqueeze.Pose(t).weight, 3);
            float last = 0f;
            for (float t = 0f; t <= DoorSqueeze.TotalSeconds; t += 0.02f)
            {
                var p = DoorSqueeze.Pose(t).progress;
                Assert.True(p >= last - 1e-5f);
                last = p;
            }
        }

        [Fact]
        public void TheFadeShrinksMovesAndGrowsBack()
        {
            Assert.Equal((1f, false), DoorSqueeze.Fade(0f));
            var mid = DoorSqueeze.Fade(DoorSqueeze.FadeOutSeconds);
            Assert.True(mid.factor < 0.05f && mid.factor > 0f);
            Assert.True(mid.atDoor);
            Assert.False(DoorSqueeze.Fade(DoorSqueeze.FadeOutSeconds * 0.5f).atDoor);
            Assert.Equal((1f, true), DoorSqueeze.Fade(DoorSqueeze.FadeTotalSeconds));
        }

        [Fact]
        public void TheReachTimeoutIsTenSeconds() => Assert.Equal(10f, DoorSqueeze.ReachTimeoutSeconds);
    }
}
