using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorSqueezeTests
    {
        private static readonly float[] Doors = { 1.5f, 2.0f, 2.5f };

        [Fact]
        public void TheSqueezedBodyFitsTheDoorAtEverySizeStage()
        {
            foreach (var scale in SizeStages.ParseScales(SizeStages.DefaultScales))
                foreach (var door in Doors)
                {
                    float body = scale * SizeStages.BabyWidth;
                    // A too-big stage is drawn at least 1.2 times the door width, as the game does it.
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
