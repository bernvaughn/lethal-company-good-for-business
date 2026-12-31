using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoLevelTests
    {
        [Fact]
        public void LandPastTheEdgeInEitherDirection()
        {
            var a = (0f, 0f, 0f);
            var b = (1f, -1f, 0f);
            Assert.All(CasinoLevel.LandingCandidates(a, b, 1.1f), p => Assert.True(p.x > 2.1f));
            Assert.All(CasinoLevel.LandingCandidates(b, a, 1.1f), p => Assert.True(p.x < -1.1f));
            Assert.Contains(CasinoLevel.LandingCandidates(a, b, 1.1f), p => p.x > 4f);
        }

        [Theory]
        [InlineData(0.01f, -1.6f, -1.88f, true)]
        [InlineData(0.01f, 0.31f, 0f, false)]
        [InlineData(0.01f, -1f, 0f, false)]
        [InlineData(8.9f, 0.2f, 0f, false)]
        public void OnlyThinPiecesAtStepHeightClearTheSweep(float height, float top, float foot, bool clear)
            => Assert.Equal(clear, CasinoLevel.FlatFloorPiece(height, top, foot));

        private static List<(float x, float y, float z)> Floor(float x0, float x1, float y)
        {
            var l = new List<(float x, float y, float z)>();
            for (float x = x0; x <= x1; x += 0.75f) l.Add((x, y, 10f));
            return l;
        }

        [Theory]
        [InlineData(-2.5f, -1.6f, true)]
        [InlineData(-1.6f, -2.5f, true)]
        [InlineData(-1.6f, -1.8f, false)]
        [InlineData(-1.6f, -1.1f, false)]
        public void NeedsChange_OnlyAboveStepTolerance(float from, float goal, bool expected) =>
            Assert.Equal(expected, CasinoLevel.NeedsChange(from, goal));

        [Fact]
        public void Crossings_LedgeBetweenLevels()
        {
            var cells = Floor(-6f, -3f, -2.5f);
            cells.AddRange(Floor(-2.2f, 1f, -1.6f));
            var c = CasinoLevel.Crossings(cells);
            Assert.NotEmpty(c);
            foreach (var x in c) { Assert.InRange(x.Rise, 0.5f, 1.5f); Assert.True(x.Low.y < x.High.y); }
        }

        [Fact]
        public void Crossings_SameLevelOrSmallStepOrTallWall_None()
        {
            Assert.Empty(CasinoLevel.Crossings(Floor(0f, 5f, -1.6f)));
            var small = Floor(0f, 2f, -1.6f); small.AddRange(Floor(2.5f, 5f, -1.4f));
            Assert.Empty(CasinoLevel.Crossings(small));
            var tall = Floor(0f, 2f, 0f); tall.AddRange(Floor(2.5f, 5f, 2f));
            Assert.Empty(CasinoLevel.Crossings(tall));
        }

        [Fact]
        public void Crossings_TooFarApart_None()
        {
            var cells = Floor(0f, 1f, -2.5f); cells.AddRange(Floor(10f, 11f, -1.6f));
            Assert.Empty(CasinoLevel.Crossings(cells));
        }

        [Fact]
        public void Choose_LeastWalkAndSkipsRefused()
        {
            var a = new LevelCrossing((0f, -2.5f, 0f), (1f, -1.6f, 0f));
            var b = new LevelCrossing((10f, -2.5f, 0f), (11f, -1.6f, 0f));
            var list = new List<LevelCrossing> { a, b };
            Assert.Equal(0, CasinoLevel.Choose(list, (1f, -2.5f, 0f), (2f, -1.6f, 0f)));
            Assert.Equal(1, CasinoLevel.Choose(list, (1f, -2.5f, 0f), (2f, -1.6f, 0f), new HashSet<int> { 0 }));
            Assert.Equal(-1, CasinoLevel.Choose(list, (1f, -2.5f, 0f), (2f, -1.6f, 0f), new HashSet<int> { 0, 1 }));
        }

        [Fact]
        public void AvoidsTheBlockedApproachToACrossing()
        {
            var stalls = new CasinoStallMemory();
            stalls.Note((2f, 0f), (4f, 0f));
            var direct = new LevelCrossing((5f, -1f, 0f), (4f, 0f, 0f));
            var detour = new LevelCrossing((5f, -1f, 6f), (4f, 0f, 6f));
            var crossings = new[] { direct, detour };
            Assert.Equal(1, CasinoLevel.Choose(crossings, (0f, 0f, 0f), (8f, -1f, 0f), null, stalls, 1f));
        }

        [Fact]
        public void Choose_GoingDown_FootIsTheUpperCell()
        {
            var a = new LevelCrossing((0f, -2.5f, 0f), (1f, -1.6f, 0f));
            var b = new LevelCrossing((10f, -2.5f, 0f), (11f, -1.6f, 0f));
            Assert.Equal(1, CasinoLevel.Choose(new List<LevelCrossing> { a, b }, (11.5f, -1.6f, 0f), (10f, -2.5f, 0f)));
        }

        [Fact]
        public void HopPlace_CasinoInside_IsOwnPlace()
        {
            Assert.Equal(HopPlace.Casino, HopLocation.Of(false, false, true, true));
            Assert.Equal(HopPlace.Ground, HopLocation.Of(false, false, true, false));
            Assert.Equal(HopPlace.Facility, HopLocation.Of(true, false, true, true));
            Assert.Contains("place Casino", HopLocation.Line(HopPlace.Casino, ""));
            Assert.Equal(HopPlace.Casino, HopLocation.Of(inFacility: false, aboard: true, onGround: false, inCasino: true));
        }
    }

    public class CasinoSightTests
    {
        [Fact]
        public void Choose_NearestWithSight_InsideWatchFirst()
        {
            var c = new List<SightCand> { new SightCand(0, 0, 2f, false), new SightCand(0, 0, 6f, true), new SightCand(0, 0, 4f, true), new SightCand(0, 0, 20f, true) };
            Assert.Equal(2, CasinoSight.Choose(c, 8f));
        }

        [Fact]
        public void Choose_OutsideWatch_OnlyWhenNothingInside()
        {
            var c = new List<SightCand> { new SightCand(0, 0, 12f, true), new SightCand(0, 0, 9f, true) };
            Assert.Equal(1, CasinoSight.Choose(c, 8f));
        }

        [Fact]
        public void Choose_NoSight_None() =>
            Assert.Equal(-1, CasinoSight.Choose(new List<SightCand> { new SightCand(0, 0, 1f, false) }, 8f));
    }

    public class LadderJumpEscapeTests
    {
        [Theory]
        [InlineData(0f, 0f, false)]
        [InlineData(0.3f, 0f, false)]
        [InlineData(1f, 0f, true)]
        [InlineData(0.8f, 0.8f, true)]
        public void IsEscape_NeedsOneMetre(float dx, float dy, bool expected) =>
            Assert.Equal(expected, LadderJump.IsEscape((0f, 0f, 0f), (dx, dy, 0f)));

        [Fact]
        public void LowRailingDoesNotBlockAHop()
        {
            Assert.True(CasinoLevel.HopClearsRail("Railing_low (3)", 0.9f, 0f));
            Assert.False(CasinoLevel.HopClearsRail("Railing_low", 1.4f, 0f));
            Assert.False(CasinoLevel.HopClearsRail("Wall", 0.5f, 0f));
        }
    }
}
