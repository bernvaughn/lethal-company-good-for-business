using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LadderJumpTests
    {
        private static List<(float x, float y, float z)> Route(params (float, float, float)[] p) => p.ToList();

        [Fact]
        public void FlatRouteHasNoClimb() =>
            Assert.False(LadderJump.FindClimb(Route((0, 0, 0), (5, 0.2f, 0), (10, 0.3f, 0)), LadderJump.StepLimit, out _));

        [Fact]
        public void StairOfSmallStepsIsNoClimb() =>
            Assert.False(LadderJump.FindClimb(Route((0, 0, 0), (1, 0.4f, 0), (2, 0.8f, 0), (3, 1.2f, 0), (4, 1.6f, 0)), LadderJump.StepLimit, out _));

        [Fact]
        public void RiseBetweenCornersIsFound()
        {
            Assert.True(LadderJump.FindClimb(Route((0, 0, 0), (5, 0, 0), (5, 6, 1), (9, 6, 1)), LadderJump.StepLimit, out var c));
            Assert.Equal(5f, c.Foot.x);
            Assert.Equal(6f, c.Rise);
        }

        [Fact]
        public void LongGentleSlopeIsNoClimb()
        {
            // 8 m up over 60 m: a hill, not a ladder.
            Assert.False(LadderJump.FindClimb(Route((0, 0, 0), (60, 8, 0)), LadderJump.StepLimit, out _));
            Assert.False(LadderJump.FindClimb(Route((0, 0, 0), (10, 4, 0)), LadderJump.StepLimit, out _));
            Assert.False(LadderJump.IsSteep((0, 0, 0), (10, 4, 0), LadderJump.StepLimit));
        }

        [Fact]
        public void SteepLinkAndLedgeAreClimbs()
        {
            Assert.True(LadderJump.IsSteep((0, 0, 0), (2, 6, 0), LadderJump.StepLimit)); // ladder with a lean
            Assert.True(LadderJump.IsSteep((0, 0, 0), (0, -5, 0), LadderJump.StepLimit)); // sheer drop
            Assert.False(LadderJump.IsSteep((0, 0, 0), (0.5f, 1.2f, 0), LadderJump.StepLimit)); // small step
        }

        [Fact]
        public void DropIsFound()
        {
            Assert.True(LadderJump.FindClimb(Route((0, 8, 0), (3, 8, 0), (3, 1, 0)), LadderJump.StepLimit, out var c));
            Assert.Equal(-7f, c.Rise);
        }

        [Theory]
        [InlineData(11f, 0f, LadderRefusal.None)]
        [InlineData(13f, 0f, LadderRefusal.TooFar)]
        [InlineData(0f, 24f, LadderRefusal.None)]
        [InlineData(0f, 26f, LadderRefusal.TooHigh)]
        [InlineData(0f, -26f, LadderRefusal.TooHigh)]
        [InlineData(0f, -24f, LadderRefusal.None)]
        public void ReachAndRise(float dist, float rise, LadderRefusal want) =>
            Assert.Equal(want, LadderJump.CanStart((dist, 0, 0), (0, 0, 0), (0, rise, 0), 12f, 25f));

        private static ColliderFacts Big() => new ColliderFacts { LargestExtent = 40f };

        [Fact]
        public void TerrainAndBuildingsBlockTheArc() => Assert.True(LadderJump.ArcBlocks(Big(), 10f));

        [Fact]
        public void ThinThingsNeverBlockTheArc()
        {
            Assert.False(LadderJump.ArcBlocks(new ColliderFacts { LargestExtent = 12f }, 0.2f)); // ladder or long railing
            Assert.False(LadderJump.ArcBlocks(new ColliderFacts { LargestExtent = 2f }, 1f)); // prop
        }

        [Fact]
        public void ItemsCreaturesSlimesOwnAndShipNeverBlockTheArc()
        {
            foreach (var f in new[]
            {
                new ColliderFacts { LargestExtent = 40f, IsItem = true }, new ColliderFacts { LargestExtent = 40f, IsCreature = true },
                new ColliderFacts { LargestExtent = 40f, IsSlime = true }, new ColliderFacts { LargestExtent = 40f, IsOwn = true },
                new ColliderFacts { LargestExtent = 40f, IsShip = true }, new ColliderFacts { LargestExtent = 40f, IsTrigger = true },
            })
                Assert.False(LadderJump.ArcBlocks(f, 10f));
        }

        [Fact]
        public void LandingRingStartsAtTheEndAndStaysWithinThreeMeters()
        {
            var ring = LadderJump.LandingRing((10f, 5f, 20f), 3f);
            Assert.Equal((10f, 20f), ring[0]);
            Assert.True(ring.Count >= 9);
            Assert.All(ring, p => Assert.True(Math.Sqrt((p.x - 10f) * (p.x - 10f) + (p.z - 20f) * (p.z - 20f)) <= 3.001f));
        }

        [Fact]
        public void StallWatchIsDueAfterFiveRefusalsAtOneSpot()
        {
            var w = new StallWatch();
            for (int i = 0; i < 4; i++) w.Note(i % 2 == 0 ? HopRefusal.NoFloor : HopRefusal.FloorStep, (0, 0));
            Assert.False(w.Due);
            w.Note(HopRefusal.NoFloor, (0.5f, 0));
            Assert.True(w.Due);
        }

        [Fact]
        public void StallWatchResetsOnMoveOrOtherRefusal()
        {
            var w = new StallWatch();
            for (int i = 0; i < 4; i++) w.Note(HopRefusal.NoFloor, (0, 0));
            w.Note(HopRefusal.NoFloor, (2f, 0));
            Assert.False(w.Due);
            for (int i = 0; i < 4; i++) w.Note(HopRefusal.NoFloor, (2f, 0));
            w.Note(HopRefusal.OtherSlime, (2f, 0));
            w.Note(HopRefusal.NoFloor, (2f, 0));
            Assert.False(w.Due);
        }

        [Fact]
        public void ThirdFailureGivesUpAndANewClimbRestarts()
        {
            var t = new LadderTries();
            Assert.False(t.Fail((0, 5, 0)));
            Assert.False(t.Fail((0.5f, 5, 0)));
            Assert.True(t.Fail((0, 5, 0.5f)));
            t.Reset();
            Assert.False(t.Fail((0, 5, 0)));
            Assert.False(t.Fail((30, 5, 0)));
            Assert.False(t.Fail((30, 5, 0)));
        }

        [Fact]
        public void FallbackIsTheOtherEntranceOnceThenHome()
        {
            Assert.Equal(LadderFallback.OtherEntrance, LadderJump.FallbackChoice(true, false, false));
            Assert.Equal(LadderFallback.Home, LadderJump.FallbackChoice(true, true, false));
            Assert.Equal(LadderFallback.Home, LadderJump.FallbackChoice(false, false, true));
        }

        [Fact]
        public void LogLinesMatchTheSpec()
        {
            Assert.Equal("Slime ladder jump (Scout): from (1.0, 0.0, 2.0) to (1.0, 9.0, 4.0), rise 9.0 m, 2.2 m",
                LadderJump.JumpLine("Scout", "(1.0, 0.0, 2.0)", "(1.0, 9.0, 4.0)", 9f, 2.2f));
            Assert.Equal("Slime ladder jump refused (Scout): Arc, trying main entrance", LadderJump.RefusedLine("Scout", LadderRefusal.Arc, "main entrance"));
        }

        [Fact]
        public void ArcSamplesRiseAboveTheLine()
        {
            var s = LadderJump.ArcSamples((0, 0, 0), (10, 0, 0), 3f);
            Assert.NotEmpty(s);
            Assert.Contains(s, p => p.y > 1f);
        }
    
        [Fact]
        public void BlockedRefusalsAlsoCountToFive()
        {
            var w = new StallWatch();
            w.Note(HopRefusal.PathBlocked, (0, 0));
            w.Note(HopRefusal.BodyBlocked, (0, 0));
            w.Note(HopRefusal.PathBlocked, (0, 0));
            w.Note(HopRefusal.NoFloor, (0, 0));
            Assert.False(w.Due);
            w.Note(HopRefusal.PathBlocked, (0, 0));
            Assert.True(w.Due);
        }

        [Theory]
        [InlineData(HopRefusal.NoFloor)]
        [InlineData(HopRefusal.FloorStep)]
        [InlineData(HopRefusal.PathBlocked)]
        [InlineData(HopRefusal.BodyBlocked)]
        public void FiveOfACountedKindMakeTheStallDue(HopRefusal k)
        {
            var w = new StallWatch();
            for (int i = 0; i < 4; i++) w.Note(k, (0, 0));
            Assert.False(w.Due);
            w.Note(k, (0, 0));
            Assert.True(w.Due);
            Assert.Equal(k, w.LastKind);
        }

        [Theory]
        [InlineData(HopRefusal.OtherSlime)]
        [InlineData(HopRefusal.Player)]
        [InlineData(HopRefusal.NotCloser)]
        [InlineData(HopRefusal.OpeningBusy)]
        public void OtherRefusalsResetTheCount(HopRefusal k)
        {
            var w = new StallWatch();
            for (int i = 0; i < 4; i++) w.Note(HopRefusal.PathBlocked, (0, 0));
            w.Note(k, (0, 0));
            Assert.False(StallWatch.Counts(k));
            Assert.Equal(0, w.Count);
        }

        [Fact]
        public void ForcedTargetsAreFarthestFirstWithinReach()
        {
            var t = LadderJump.ForcedTargets((0, 0, 0), Route((0, 0, 0), (40, 0, 0)), 12f);
            Assert.True(t.Count > 2);
            Assert.True(t[0].x >= 11.9f);
            Assert.All(t, p => Assert.InRange(p.x, 1f, 12.01f));
            for (int i = 1; i < t.Count; i++) Assert.True(t[i].x <= t[i - 1].x);
        }

        [Fact]
        public void ArcPeaksRiseFromTheBasePeak()
        {
            var p = LadderJump.ArcPeaks(0, 0);
            Assert.Equal(FloorJump.Peak(0, 0), p[0]);
            Assert.Equal(5, p.Length);
            for (int i = 1; i < p.Length; i++) Assert.True(p[i] > p[i - 1]);
        }

        [Fact]
        public void FirstClearPeakGoesOverAWallNotThroughIt()
        {
            var a = (0f, 0f, 0f);
            var b = (10f, 0f, 0f);
            var peaks = LadderJump.ArcPeaks(0, 0);
            bool Wall(float h, (float x, float y, float z) p) => p.x > 4f && p.x < 6f && p.y < h;
            Assert.Equal(0, LadderJump.FirstClearPeak(a, b, peaks, p => false));
            int k = LadderJump.FirstClearPeak(a, b, peaks, p => Wall(3f, p));
            Assert.True(k > 0);
            Assert.Equal(-1, LadderJump.FirstClearPeak(a, b, peaks, p => Wall(20f, p)));
        }

        [Fact]
        public void StallLineFormat()
        {
            Assert.Equal("Slime stalled (Lantern): 5 x PathBlocked at (1.0, 2.0, 3.0), jumping",
                LadderJump.StallLine("Lantern", HopRefusal.PathBlocked, 5, "(1.0, 2.0, 3.0)", "jumping"));
        }

        [Fact]
        public void LandingLineCountsDoorsOnFootAndByFallbackApart()
        {
            var t = new JobTally();
            t.Start("Lantern");
            t.DoorReached(false);
            t.DoorReached(true);
            t.DoorReached(true);
            Assert.EndsWith("; doors reached: on foot 1, by fallback 2", t.Line());
            t.Reset();
            Assert.Equal("Jobs this landing: none; doors reached: on foot 0, by fallback 0", t.Line());
        }
    
        [Fact]
        public void ForcedTargetStaysWithinReachAlongTheRoute()
        {
            Assert.True(LadderJump.ForcedTarget((0, 0, 0), Route((0, 0, 0), (40, 0, 0)), 12f, out var t));
            Assert.InRange(t.x, 11.9f, 12.01f);
        }

        [Fact]
        public void ForcedTargetUsesACornerInsideReachAsIs()
        {
            Assert.True(LadderJump.ForcedTarget((0, 0, 0), Route((5, 0, 0)), 12f, out var t));
            Assert.Equal((5f, 0f, 0f), t);
        }

        [Fact]
        public void ForcedTargetTakesTheRouteEndWhenInsideReach()
        {
            Assert.True(LadderJump.ForcedTarget((0, 0, 0), Route((0, 0, 0), (4, 0, 0), (4, 0, 7)), 12f, out var t));
            Assert.Equal((4f, 0f, 7f), t);
        }

        [Fact]
        public void ForcedTargetFailsWhenNothingFits()
        {
            Assert.False(LadderJump.ForcedTarget((0, 0, 0), Route((0.4f, 0, 0)), 12f, out _));
            Assert.False(LadderJump.ForcedTarget((0, 0, 0), Route(), 12f, out _));
        }
    }
}
