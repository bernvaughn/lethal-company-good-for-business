using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoSpotTests
    {
        private static float D((float x, float z) a, (float x, float z) b)
            => (float)System.Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        private static readonly (float x, float z) Player = (0f, 0f);
        private static readonly (float x, float z, float r) Game = (0f, 3f, 0.5f);

        private static List<CasinoSpot.Cand> All(bool sight = true)
            => CasinoSpot.CandidatesAroundPlayer(Player).Select(c => new CasinoSpot.Cand(c.x, c.z, sight)).ToList();

        [Fact]
        public void PicksARingSpotBehindThePlayerOutsideTheCone()
        {
            var r = CasinoSpot.PickNearPlayer(Player, Game, All(), null!, 0.5f, 2.5f, new System.Random(1));
            Assert.True(r.Found);
            Assert.False(r.Fallback);
            Assert.True(r.Behind);
            Assert.InRange(D(r.Spot, Player), 2f, 3f);
            Assert.True(r.PlayerGap >= 1.5f);
            Assert.True(r.GameGap >= 0.5f);
            Assert.True(CasinoSpot.AngleAt(Player, (Game.x, Game.z), r.Spot) > 60f);
        }

        [Fact]
        public void ViewConeIsRefusedAndWideAngleKept()
        {
            Assert.True(CasinoSpot.InCone(Player, (0f, 3f), (1.5f, 2.6f))); // about 30 degrees
            Assert.False(CasinoSpot.InCone(Player, (0f, 3f), (-2.6f, -1.5f))); // about 120 degrees
            Assert.True(CasinoSpot.InCone(Player, (0f, 3f), (0f, 1.5f))); // between the player and the game
        }

        [Fact]
        public void NeverBetweenPlayerAndGame()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var r = CasinoSpot.PickNearPlayer(Player, Game, All(), null!, 0.5f, 2.5f, new System.Random(seed));
                Assert.False(CasinoSpot.InCone(Player, (Game.x, Game.z), r.Spot));
            }
        }

        [Fact]
        public void TightRoomFallsBackToASpotWithSight()
        {
            // Only points 4 m from the player: one with sight, one without.
            var cands = new List<CasinoSpot.Cand> { new(0f, -4f, false), new(-4f, 0f, true) };
            var r = CasinoSpot.PickNearPlayer(Player, Game, cands, null!, 0.5f, 2.5f, new System.Random(1));
            Assert.True(r.Found);
            Assert.True(r.Fallback);
            Assert.Equal(-4f, r.Spot.x);
            Assert.Equal(1, r.NoSight);
        }

        [Fact]
        public void FallbackWithoutSightFails()
        {
            var r = CasinoSpot.PickNearPlayer(Player, Game, new[] { new CasinoSpot.Cand(0f, -4f, false) }, null!, 0.5f, 2.5f, new System.Random(1));
            Assert.False(r.Found);
            Assert.Equal(1, r.NoSight);
            Assert.Contains("without sight", r.RefusalText());
        }

        [Fact]
        public void CountsRefusals()
        {
            var cands = new[]
            {
                new CasinoSpot.Cand(0.5f, 0f, true),   // near the player
                new CasinoSpot.Cand(1.5f, 2.6f, true), // in the cone
                new CasinoSpot.Cand(0f, 8f, true),     // too far
                new CasinoSpot.Cand(-9f, 0f, true),    // too far
            };
            var r = CasinoSpot.PickNearPlayer(Player, Game, cands, null!, 0.5f, 2.5f, new System.Random(1));
            Assert.False(r.Found);
            Assert.Equal(1, r.NearPlayer);
            Assert.True(r.InCone >= 1);
            Assert.True(r.TooFar >= 1);
        }

        [Fact]
        public void GameEdgeGapIsKept()
        {
            // Game right behind the player: a spot 0.6 m from its edge is refused.
            var game = (0f, -3f, 1f);
            var r = CasinoSpot.PickNearPlayer(Player, game, new[] { new CasinoSpot.Cand(1.5f, -3f, true) }, null!, 0.5f, 2.5f, new System.Random(1));
            Assert.Equal(1, r.NearGame);
        }

        [Fact]
        public void TwoSlimesSpreadAndBothObeyTheRules()
        {
            var others = new List<(float x, float z, float r)>();
            var spots = new List<(float x, float z)>();
            for (int i = 0; i < 2; i++)
            {
                var r = CasinoSpot.PickNearPlayer(Player, Game, All(), others, 0.5f, 2.5f, new System.Random(i));
                Assert.True(r.Found);
                Assert.True(r.PlayerGap >= 1.5f);
                Assert.False(CasinoSpot.InCone(Player, (Game.x, Game.z), r.Spot));
                spots.Add(r.Spot);
                others.Add((r.Spot.x, r.Spot.z, 0.5f));
            }
            Assert.True(D(spots[0], spots[1]) >= 1f + LaunchSpots.ApartExtra);
        }

        [Fact]
        public void BackOffWhenPlayerIsTooNearOrInTheCone()
        {
            Assert.True(CasinoSpot.NeedsBackOff((0f, -1.5f), 0.5f, Player, (0f, 3f))); // 1.0 m gap
            Assert.True(CasinoSpot.NeedsBackOff((0.5f, 3f), 0.5f, Player, (0f, 3f)));  // in the cone
            Assert.False(CasinoSpot.NeedsBackOff((0f, -2.5f), 0.5f, Player, (0f, 3f)));
            Assert.False(CasinoSpot.NeedsBackOff((0f, 20f), 0.5f, Player, (0f, 30f))); // in the cone, 20 m away
        }

        [Fact]
        public void RefusalExpires()
        {
            Assert.True(CasinoSpot.RefusalLive(10f, 0f));
            Assert.False(CasinoSpot.RefusalLive(31f, 0f));
            Assert.False(CasinoSpot.RefusalLive(5f, 3.5f));
        }

        [Fact]
        public void FacesTheGame()
        {
            Assert.Equal(90f, CasinoSpot.YawToward((0f, 0f), (5f, 0f)), 2);
            var r = CasinoSpot.PickNearPlayer(Player, Game, new[] { new CasinoSpot.Cand(0f, -2.5f, true) }, null!, 0.5f, 2.5f, new System.Random(1));
            Assert.Equal(0f, r.Yaw, 2);
        }

        [Fact]
        public void TouringPickStillWorksWithNoPlayer()
        {
            var cands = CasinoSpot.WatchRings((10f, 10f), 0.5f, 0.5f).Select(c => (c.x, c.z)).ToList();
            float lo = CasinoSpot.MinEdgeDistance(0.5f, 0.5f);
            Assert.True(CasinoSpot.Pick((10f, 10f), null, null, cands, null!, 0.5f, lo, lo + CasinoSpot.RingSpanMeters, new System.Random(3), out var spot, out _));
            Assert.InRange(D(spot, (10f, 10f)), lo - 0.001f, lo + CasinoSpot.RingSpanMeters + 0.001f);
        }

        [Theory]
        [InlineData(0.5f, 0.3f)]
        [InlineData(1f, 0.6f)]
        [InlineData(2f, 1f)]
        public void NoRingPointLiesInsideTheMinimum(float gameR, float myR)
        {
            float min = CasinoSpot.MinEdgeDistance(gameR, myR);
            var rings = CasinoSpot.WatchRings((3f, -4f), gameR, myR);
            Assert.Equal(CasinoSpot.RingCount * CasinoSpot.RingBearings, rings.Count);
            Assert.All(rings, c => Assert.True(D((c.x, c.z), (3f, -4f)) >= min - 1e-3f));
            Assert.All(rings, c => Assert.True(D((c.x, c.z), (3f, -4f)) - gameR - myR >= CasinoSpot.MinFromGameEdge));
            for (int r = 0; r < CasinoSpot.RingCount; r++) Assert.Equal(CasinoSpot.RingBearings, rings.Count(c => c.ring == r));
        }

        [Fact]
        public void RingTextSaysHowManyPerRing()
            => Assert.Contains("16 each", CasinoSpot.RingText(1f, 0.5f));

        [Fact]
        public void PickTakesTheNearestRingThatFits()
        {
            var cands = CasinoSpot.WatchRings((0f, 0f), 1f, 0.5f).Select(c => (c.x, c.z)).ToList();
            float lo = CasinoSpot.MinEdgeDistance(1f, 0.5f);
            // Block the nearest ring with another slime on every point: the second ring wins.
            var others = cands.Where(c => D(c, (0f, 0f)) < lo + 0.1f).Select(c => (c.x, c.z, 0.1f)).ToList();
            Assert.True(CasinoSpot.Pick((0f, 0f), null, null, cands, others, 0.1f, lo, lo + 3f, new System.Random(2), out var spot, out _));
            Assert.True(D(spot, (0f, 0f)) > lo + 0.5f);
        }

        [Fact]
        public void FallbackReturnsAFarCellWhenEveryRingIsBlocked()
        {
            // The owner's casino: 66 x 32 m at (-5, 14), 21 games. Cells every 0.75 m. Every cell within 8 m of a game is "blocked" by the runner,
            // so the fallback must still hand out a cell for each game, beyond the minimum distance.
            var cells = new List<(float x, float y, float z)>();
            for (float x = -38f; x <= 28f; x += 0.75f)
                for (float z = -2f; z <= 30f; z += 0.75f) cells.Add((x, -1.6f, z));
            var games = new[] { (-20.6f, 5.0f), (-23.6f, 5.0f), (5.0f, 6.4f), (27.0f, 7.7f), (27.3f, 12.3f), (24.2f, 18.6f) };
            foreach (var g in games)
            {
                var order = CasinoSpot.Fallback(cells, g, 1f, 0.5f, null!, 40);
                Assert.Equal(40, order.Count);
                float min = CasinoSpot.MinEdgeDistance(1f, 0.5f);
                Assert.All(order, c => Assert.True(D((c.x, c.z), g) >= min));
                for (int i = 1; i < order.Count; i++) Assert.True(D((order[i - 1].x, order[i - 1].z), g) <= D((order[i].x, order[i].z), g) + 1e-4f);
            }
        }

        [Fact]
        public void FallbackKeepsApartFromOtherSlimes()
        {
            var cells = new List<(float x, float y, float z)> { (3f, 0f, 0f), (6f, 0f, 0f) };
            var order = CasinoSpot.Fallback(cells, (0f, 0f), 0.5f, 0.5f, new List<(float x, float z, float r)> { (3f, 0f, 0.5f) }, 10);
            Assert.Single(order);
            Assert.Equal(6f, order[0].x);
        }

        [Fact]
        public void BlockerTextListsTheTopFiveByCount()
        {
            var r = new SpotRefusals();
            foreach (var n in new[] { "Table", "Table", "Table", "Wall", "Wall", "A", "B", "C", "D" }) r.Blocker(n);
            Assert.Equal("Table x3, Wall x2, A x1, B x1, C x1", r.BlockerText());
        }

        [Fact]
        public void RefusalCountsHaveText()
        {
            var r = new SpotRefusals { Cone = 3, NoFloor = 70, NoRoom = 1 };
            Assert.Equal("3 in the view cone, 70 no floor hit, 1 no room for the body", r.Text());
            Assert.Equal("none refused", new SpotRefusals().Text());
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class CasinoSpotBudgetCutTests
    {
        [Theory]
        [InlineData(0, true, true)]
        [InlineData(0, false, false)]
        [InlineData(3, true, false)]
        [InlineData(3, false, false)]
        public void A_cut_is_an_expired_turn_before_any_point(int pointsChecked, bool expired, bool cut)
            => Xunit.Assert.Equal(cut, GoodForBusiness.Logic.CasinoSpot.CutBeforeAnyPoint(pointsChecked, expired));
    }
}
