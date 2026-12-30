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
            var cands = CasinoSpot.Candidates((10f, 10f));
            Assert.True(CasinoSpot.Pick((10f, 10f), null, null, cands, null!, 0.5f, new System.Random(3), out var spot, out _));
            Assert.InRange(D(spot, (10f, 10f)), 1.49f, 3.01f);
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
