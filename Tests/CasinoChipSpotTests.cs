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
                Assert.True(System.Math.Abs(c.Z) >= 1.5f + CasinoChipSpot.BagRadius - 1e-3f); // out of the door lane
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
                Assert.Equal("chips bag spot (inside): (-1.5, -1.6, 0.9), nearest slime 2.3 m, nearest item none",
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

        private static (float x, float z, float r) Bag((float x, float z) p) => (p.x, p.z, CasinoChipSpot.BagRadius);

        private static (float x, float z) Place(List<(float x, float z, float r)> taken)
        {
            Assert.True(CasinoChipSpot.Choose(Cands(), c => -1.6f, -1.6f, None, out var pick, out _, out _, null, taken));
            return (pick.X, pick.Z);
        }

        [Fact]
        public void AnExistingItemOnTheFirstSpotIsRefusedAndCounted()
        {
            var first = Cands()[0];
            var taken = new List<(float x, float z, float r)> { Bag((first.X, first.Z)) };
            Assert.True(CasinoChipSpot.Choose(Cands(), c => -1.6f, -1.6f, None, out var pick, out _, out var tally, null, taken));
            Assert.True(tally.Item >= 1);
            Assert.Contains("item", tally.ToString());
            Assert.True(CasinoChipSpot.ClearOfItems((pick.X, pick.Z), taken));
            Assert.False(pick.X == first.X && pick.Z == first.Z);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(5)]
        public void ManyGiantsLayBagsApartOnWalkableInsideGround(int giants)
        {
            var taken = new List<(float x, float z, float r)>();
            var picks = new List<(float x, float z)>();
            for (int i = 0; i < giants; i++)
            {
                var p = Place(taken);
                picks.Add(p);
                taken.Add(Bag(p));
                Assert.True(p.x < 0f);                       // inside, not on the step
                Assert.True(System.Math.Abs(p.z) >= 1.5f + CasinoChipSpot.BagRadius - 1e-3f); // out of the doorway
            }
            for (int i = 0; i < picks.Count; i++)
                for (int j = i + 1; j < picks.Count; j++)
                {
                    float dx = picks[i].x - picks[j].x, dz = picks[i].z - picks[j].z;
                    Assert.True(System.Math.Sqrt(dx * dx + dz * dz) >= CasinoChipSpot.Spacing - 1e-3f);
                }
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(5)]
        [InlineData(20)]
        public void TheFallbackKeepsBagsApartWithOrWithoutGround(int giants)
        {
            foreach (bool ground in new[] { true, false })
            {
                var taken = new List<(float x, float z, float r)>();
                var picks = new List<(float x, float z)>();
                for (int i = 0; i < giants; i++)
                {
                    var slots = CasinoChipSpot.FallbackSlots((-1f, 0f), Normal, taken.Count + 12);
                    int at = CasinoChipSpot.ChooseFallback(slots, s => ground ? -1.6f : (float?)null, -1.6f, taken, taken.Count, out _);
                    picks.Add(slots[at]);
                    taken.Add(Bag(slots[at]));
                }
                for (int i = 0; i < picks.Count; i++)
                    for (int j = i + 1; j < picks.Count; j++)
                    {
                        float dx = picks[i].x - picks[j].x, dz = picks[i].z - picks[j].z;
                        Assert.True(System.Math.Sqrt(dx * dx + dz * dz) >= CasinoChipSpot.Spacing - 1e-3f);
                    }
            }
        }
    }
}
