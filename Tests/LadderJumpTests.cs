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
            Assert.Equal(6f, c.Top.y - c.Foot.y);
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
            Assert.Equal(-7f, c.Top.y - c.Foot.y);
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
            Assert.Equal(LadderFallback.OtherEntrance, LadderJump.FallbackChoice(true, false));
            Assert.Equal(LadderFallback.Home, LadderJump.FallbackChoice(true, true));
            Assert.Equal(LadderFallback.Home, LadderJump.FallbackChoice(false, false));
        }

        private static readonly (float x, float y, float z) Top = (-2.2f, -211.1f, 67.3f);

        [Fact]
        public void RepeatBlocksTheFourthJump()
        {
            var r = new LadderRepeat();
            for (int i = 0; i < 3; i++)
            {
                Assert.False(r.Blocked(Top, i * 25f, 1));
                r.Note(Top, i * 25f, 1);
            }
            Assert.True(r.Blocked(Top, 75f, 1));
        }

        [Fact]
        public void RepeatTwoJumpsAreFine_FarTargetsAndSlowJumpsAreNot_Counted()
        {
            var r = new LadderRepeat();
            r.Note(Top, 0f, 1);
            r.Note(Top, 10f, 1);
            Assert.False(r.Blocked(Top, 20f, 1));
            var r2 = new LadderRepeat();
            for (int i = 0; i < 3; i++) r2.Note((Top.x + 1.5f, Top.y, Top.z), i, 1);
            Assert.False(r2.Blocked(Top, 5f, 1));
            var r3 = new LadderRepeat();
            for (int i = 0; i < 3; i++) r3.Note(Top, i * 70f, 1);
            Assert.False(r3.Blocked(Top, 3 * 70f, 1));
        }

        [Fact]
        public void RepeatStaysCappedUntilANewLanding()
        {
            var r = new LadderRepeat();
            for (int i = 0; i < 3; i++) r.Note(Top, i, 1);
            Assert.True(r.Blocked(Top, 10f, 1));
            Assert.True(r.Blocked(Top, 1000f, 1));
            Assert.False(r.Blocked(Top, 1001f, 2));
        }

        [Fact]
        public void LogLinesMatchTheSpec()
        {
            Assert.Equal("Slime ladder jump (Scout): from (1.0, 0.0, 2.0) to (1.0, 9.0, 4.0), rise 9.0 m, 2.2 m, for wander node",
                LadderJump.JumpLine("Scout", "(1.0, 0.0, 2.0)", "(1.0, 9.0, 4.0)", 9f, 2.2f, "wander node"));
            Assert.Equal("Slime ladder jump repeat (Lantern): to (1.0, 2.0, 3.0), 3 jumps in 120 s, for wander node; the target is unreachable this landing",
                LadderJump.RepeatLine("Lantern", "(1.0, 2.0, 3.0)", "wander node"));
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

        // The logged Experimentation wall: start near (-75, -2, -18), door at (-113.2, 2.8, -17.7).
        private static readonly (float x, float y, float z) Start = (-75f, -2f, -18f);

        private static (float x, float y, float z)? TopOnly((float x, float y, float z) c) =>
            c.x < -78f && c.x > -114f ? (c.x, 2.8f, c.z) : ((float, float, float)?)null;

        [Fact]
        public void WallLandsOnTopNotAtTheFoot()
        {
            var end = (-76f, -1.9f, -18f); // the climb end lies in the wall face
            var cands = LadderJump.LandingCandidates(Start, end, Route((-76f, -1.9f, -18f), (-90f, 2.8f, -18f), (-113.2f, 2.8f, -17.7f)));
            var pick = LadderJump.PickLanding(Start, end, cands, true, TopOnly, l => 1f);
            Assert.True(pick.Found);
            Assert.True(pick.Point.y - Start.y >= 1f);
        }

        [Fact]
        public void LowGroundIsNeverPickedAtAClimb()
        {
            var end = (-76f, -1.9f, -18f);
            var cands = LadderJump.LandingCandidates(Start, end, Route((-76f, -1.9f, -18f), (-90f, 2.8f, -18f)));
            var pick = LadderJump.PickLanding(Start, end, cands, true, c => (c.x, -2f, c.z), l => 1f);
            Assert.False(pick.Found);
            Assert.Equal(cands.Count, pick.Tried);
        }

        [Fact]
        public void FiveMeterRingIsInTheCandidates()
        {
            var cands = LadderJump.LandingCandidates(Start, (0, 0, 0), Route());
            Assert.Contains(cands, c => Math.Abs(c.x - 5f) < 0.01f && Math.Abs(c.z) < 0.01f);
            Assert.True(cands.Count <= LadderJump.MaxCandidates);
        }

        [Fact]
        public void SidewaysJumpAtAClimbIsRejected()
        {
            Assert.False(LadderJump.GainsClimb(-0.4f, true));
            Assert.True(LadderJump.GainsClimb(-0.4f, false));
            Assert.True(LadderJump.GainsClimb(1.2f, true));
        }

        [Fact]
        public void RefusalLineCarriesTheNumbers()
        {
            Assert.Equal("Slime ladder jump refused (Scout): NoLanding, start (-75.0, -2.0, -18.0), climb end (-76.0, -1.9, -18.0), rise 0.1 m, 49 points tried, nearest floor n/a, trying home",
                LadderJump.RefusedLine("Scout", LadderRefusal.NoLanding, Start, (-76f, -1.9f, -18f), 49, float.MaxValue, "home"));
        }

        [Fact]
        public void RefusedLineListsThePointsTried()
        {
            var pts = new System.Collections.Generic.List<(float x, float y, float z)> { (-1f, 0f, 2f), (-3.5f, 1.1f, 2f) };
            Assert.Equal("Slime ladder jump refused (Casino): NoLanding, start (-75.0, -2.0, -18.0), climb end (-76.0, -0.9, -18.0), rise 1.1 m, 2 points tried ((-1.0, 0.0, 2.0), (-3.5, 1.1, 2.0)), nearest floor n/a, trying home",
                LadderJump.RefusedLine("Casino", LadderRefusal.NoLanding, Start, (-76f, -0.9f, -18f), 2, float.MaxValue, "home", pts));
        }

        [Fact]
        public void PickLandingCarriesThePeakFromOneSearch()
        {
            int calls = 0;
            var pick = LadderJump.PickLanding((0f, 0f, 0f), (5f, 3f, 0f), new[] { (5f, 3f, 0f) }, false, c => c, l => { calls++; return 4.5f; });
            Assert.True(pick.Found);
            Assert.Equal(4.5f, pick.Peak);
            Assert.Equal(1, calls);
        }

        [Fact]
        public void DeadlineExpiringInsideTheArcSearchPicksNothingAndDoesNotThrow()
        {
            var saved = DriveDeadline.Current;
            try
            {
                DriveDeadline.Current = new DriveDeadline(System.Diagnostics.Stopwatch.GetTimestamp(), System.Diagnostics.Stopwatch.Frequency * 60);
                var from = (0f, 0f, 0f); var to = (5f, 3f, 0f);
                var pick = LadderJump.PickLanding(from, to, new[] { to }, false, c => c,
                    l => LadderJump.ClearPeak(from, l, LadderJump.ArcPeaks(0f, l.y), p =>
                    {
                        DriveDeadline.Current = new DriveDeadline(1, System.Diagnostics.Stopwatch.Frequency);
                        return false;
                    }));
                Assert.False(pick.Found);
            }
            finally { DriveDeadline.Current = saved; }
        }

        [Fact]
        public void DeadlineExpiringAfterASuccessfulSearchKeepsAValidPeak()
        {
            var saved = DriveDeadline.Current;
            try
            {
                var from = (0f, 0f, 0f); var to = (5f, 3f, 0f);
                var pick = LadderJump.PickLanding(from, to, new[] { to }, false, c => c, l =>
                {
                    var r = LadderJump.ClearPeak(from, l, LadderJump.ArcPeaks(0f, l.y), p => false);
                    DriveDeadline.Current = new DriveDeadline(1, System.Diagnostics.Stopwatch.Frequency);
                    return r;
                });
                Assert.True(pick.Found);
                Assert.Equal(LadderJump.ArcPeaks(0f, 3f)[0], pick.Peak);
            }
            finally { DriveDeadline.Current = saved; }
        }

        [Fact]
        public void PickLandingRecordsTheFirstPointsTried()
        {
            var cands = new System.Collections.Generic.List<(float x, float y, float z)>();
            for (int k = 0; k < 10; k++) cands.Add((k, 0f, 0f));
            var pick = LadderJump.PickLanding((0f, 0f, 0f), (5f, 1.1f, 0f), cands, false, c => null, c => 1f);
            Assert.False(pick.Found);
            Assert.Equal(10, pick.Tried);
            Assert.Equal(LadderJump.MaxLoggedPoints, pick.TriedPoints.Count);
        }
    }
}
