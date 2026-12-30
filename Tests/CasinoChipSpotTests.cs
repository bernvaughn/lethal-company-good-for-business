using System.Collections.Generic;
using System.Globalization;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoChipSpotTests
    {
        // Door at the origin facing +x. The casino is at x < 0; the steps and the lower ground at x > 0.
        private static readonly (float x, float z) Center = (0f, 0f);
        private static readonly (float x, float z) Normal = (1f, 0f);
        private static readonly List<(float x, float z, float r)> None = new();

        private static List<ChipCandidate> Cands((float x, float z)? slime = null) =>
            CasinoChipSpot.Candidates(Center, Normal, 3f, slime ?? (5f, 0.5f));

        [Fact]
        public void InsideComesBeforeTopStepAndNearerBeforeFurther()
        {
            var c = Cands();
            int firstStep = c.FindIndex(x => x.Rule == ChipSpotRule.TopStep);
            Assert.True(firstStep > 0);
            for (int i = 0; i < firstStep; i++) Assert.Equal(ChipSpotRule.Inside, c[i].Rule);
            for (int i = firstStep; i < c.Count; i++) Assert.Equal(ChipSpotRule.TopStep, c[i].Rule);
            Assert.Equal(-1.0f, c[0].X, 3);
            Assert.True(c[0].X > c[firstStep - 1].X); // 1 m in before 2 m in
            Assert.True(c[firstStep].X < c[c.Count - 1].X); // 0.4 m out before 0.8 m out
        }

        [Fact]
        public void TheSlimesSideComesFirst()
        {
            var left = Cands((5f, 2f));   // lateral axis is (0,1): +z
            var right = Cands((5f, -2f));
            Assert.True(left[0].Z > 0f);
            Assert.True(right[0].Z < 0f);
            Assert.True(left[1].Z < 0f);
        }

        [Fact]
        public void InsidePointsStayOneToTwoMetersPastTheDoorAndOffTheLine()
        {
            foreach (var c in Cands())
            {
                if (c.Rule != ChipSpotRule.Inside) continue;
                Assert.InRange(-c.X, 1f - 1e-3f, 2f + 1e-3f);
                Assert.True(System.Math.Abs(c.Z) >= 0.9f - 1e-3f);
            }
        }

        [Fact]
        public void AnInsideRefusalFallsBackToTheTopStep()
        {
            var c = Cands();
            // Inside has no ground (x < 0); the step top at x >= 0 is at the door floor.
            bool ok = CasinoChipSpot.Choose(c, p => p.X < 0f ? (float?)null : -1.6f, -1.6f, None, out var pick, out float y, out var tally);
            Assert.True(ok);
            Assert.Equal(ChipSpotRule.TopStep, pick.Rule);
            Assert.Equal(-1.6f, y);
            Assert.True(tally.NoGround > 0);
        }

        [Fact]
        public void InsideWinsWhenItPasses()
        {
            Assert.True(CasinoChipSpot.Choose(Cands(), p => -1.6f, -1.6f, None, out var pick, out _, out _));
            Assert.Equal(ChipSpotRule.Inside, pick.Rule);
        }

        [Fact]
        public void LowerGroundIsNeverPicked()
        {
            bool ok = CasinoChipSpot.Choose(Cands(), p => -2.7f, -1.6f, None, out var pick, out _, out var tally);
            Assert.False(ok);
            Assert.Equal(ChipSpotRule.None, pick.Rule);
            Assert.Equal(Cands().Count, tally.LowGround);
        }

        [Fact]
        public void NoCandidateGivesNone()
        {
            Assert.False(CasinoChipSpot.Choose(new List<ChipCandidate>(), p => -1.6f, -1.6f, None, out var pick, out _, out _));
            Assert.Equal(ChipSpotRule.None, pick.Rule);
        }

        [Fact]
        public void SlimeClearanceIsRadiusPlusHalfAMeter()
        {
            var s = new List<(float x, float z, float r)> { (3f, 0f, 1.5f) };
            Assert.True(CasinoChipSpot.ClearOfSlimes((5f, 0f), s));    // exactly r + 0.5 away
            Assert.False(CasinoChipSpot.ClearOfSlimes((4.9f, 0f), s)); // just inside it
            Assert.Equal(0.5f, CasinoChipSpot.NearestSlime((5f, 0f), s), 3);
        }

        [Fact]
        public void EverySlimeCountsAndTheSpitterToo()
        {
            // A giant sits right on the first candidate; a second slime blocks the next. The pick clears both.
            var c = Cands();
            var s = new List<(float x, float z, float r)> { (c[0].X, c[0].Z, 1f), (c[1].X, c[1].Z, 1f) };
            Assert.True(CasinoChipSpot.Choose(c, p => -1.6f, -1.6f, s, out var pick, out _, out var tally));
            Assert.True(tally.Slime >= 2);
            Assert.True(CasinoChipSpot.ClearOfSlimes((pick.X, pick.Z), s));
        }

        [Fact]
        public void AllBlockedByASlimeGivesNone()
        {
            var s = new List<(float x, float z, float r)> { (0f, 0f, 6f) };
            Assert.False(CasinoChipSpot.Choose(Cands(), p => -1.6f, -1.6f, s, out _, out _, out var tally));
            Assert.Equal(Cands().Count, tally.Slime);
        }

        [Fact]
        public void TipTextNamesThePlace()
        {
            Assert.Equal("Your Casino Slime left a bag of chips inside the casino entrance.", CasinoChipSpot.TipText(ChipSpotRule.Inside));
            Assert.Contains("top step", CasinoChipSpot.TipText(ChipSpotRule.TopStep));
        }

        [Fact]
        public void LogLineIgnoresTheCulture()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                c.NumberFormat.NumberDecimalSeparator = ",";
                CultureInfo.CurrentCulture = c;
                Assert.Equal("chips bag spot (inside): (-1.5, -1.6, 0.9), nearest slime 2.3 m",
                    CasinoChipSpot.LogLine(ChipSpotRule.Inside, (-1.5f, -1.6f, 0.9f), 2.3f));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [Fact]
        public void SettledWrongWhenUnderTheSurfaceOrStillFalling()
        {
            Assert.True(CasinoChipSpot.SettledWrong(-2.68f, -1.6f, false));
            Assert.True(CasinoChipSpot.SettledWrong(-1.6f, -1.6f, true));
            Assert.False(CasinoChipSpot.SettledWrong(-1.55f, -1.6f, false));
            Assert.False(CasinoChipSpot.SettledWrong(-1.65f, -1.6f, false));
        }

        // ---- the height ----

        [Fact]
        public void TheHighestWalkableSurfaceWins()
        {
            // Step top at -1.6 over the moon ground at -2.7 under the step mesh: the step top is the visible one.
            var hits = new List<(float y, float normalY)> { (-1.6f, 1f), (-2.7f, 1f) };
            Assert.True(CasinoChipSpot.PickSurface(hits, 0.9f, out float y));
            Assert.Equal(-1.6f, y);
        }

        [Fact]
        public void ASurfaceWithAFloorUnderTwoMetersAboveItIsRefused()
        {
            // Ground at -2.7 with the step top 1.1 m above it: the ground is under the step. Only the step is a surface.
            var hits = new List<(float y, float normalY)> { (-2.7f, 1f), (-1.6f, 1f) };
            Assert.True(CasinoChipSpot.PickSurface(hits, 0.9f, out float y));
            Assert.Equal(-1.6f, y);
            // A floor above with its underside seen by the ray up: the ground below it is refused.
            var under = new List<(float y, float normalY)> { (-2.7f, 1f), (-1.0f, -1f) };
            Assert.False(CasinoChipSpot.PickSurface(under, 0.9f, out _));
        }

        [Fact]
        public void AFloorTwoMetersOrMoreAboveDoesNotRefuse()
        {
            var hits = new List<(float y, float normalY)> { (-2.7f, 1f), (-0.5f, -1f) };
            Assert.True(CasinoChipSpot.PickSurface(hits, 0.9f, out float y));
            Assert.Equal(-2.7f, y);
        }

        [Fact]
        public void ASteepHitIsNotWalkableAndNoHitsGivesFalse()
        {
            Assert.False(CasinoChipSpot.PickSurface(new List<(float y, float normalY)> { (-1.6f, 0.3f) }, 0.9f, out _));
            Assert.False(CasinoChipSpot.PickSurface(new List<(float y, float normalY)>(), 0.9f, out _));
        }

        [Fact]
        public void AHitAboveTheStartIsNotASurface()
        {
            Assert.False(CasinoChipSpot.PickSurface(new List<(float y, float normalY)> { (3f, 1f) }, 0.9f, out _));
        }
    }
}
