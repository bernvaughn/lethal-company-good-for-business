using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoAudienceTests
    {
        private static readonly HashSet<(ulong, string)> NoRefusals = new HashSet<(ulong, string)>();
        private static readonly Dictionary<ulong, string> NoneYet = new Dictionary<ulong, string>();

        private static AudienceGame G(string k, float x) => new AudienceGame(k, x, 0f);
        private static AudienceSlime S(ulong id, float x) => new AudienceSlime(id, x, 0f);

        [Fact]
        public void The_nearest_slimes_go_first_up_to_the_cap()
        {
            var games = new[] { G("A", 0) };
            var slimes = new[] { S(1, 30), S(2, 5), S(3, 10), S(4, 7), S(5, 50) };
            var r = CasinoAudience.Assign(games, slimes, NoneYet, NoRefusals);
            Assert.Equal(CasinoAudience.MaxPerGame, r.Count);
            Assert.True(r.ContainsKey(2) && r.ContainsKey(4) && r.ContainsKey(3));
        }

        [Fact]
        public void A_slime_within_four_metres_watches_at_once()
        {
            Assert.True(CasinoAudience.WatchesAtOnce(3.9f));
            Assert.True(CasinoAudience.WatchesAtOnce(4f));
            Assert.False(CasinoAudience.WatchesAtOnce(4.1f));
        }

        [Fact]
        public void Two_games_share_the_slimes()
        {
            var games = new[] { G("A", 0), G("B", 100) };
            var slimes = new[] { S(1, 1), S(2, 2) };
            var r = CasinoAudience.Assign(games, slimes, NoneYet, NoRefusals);
            Assert.NotEqual(r[1], r[2]);
        }

        [Fact]
        public void A_second_game_takes_a_slime_from_a_crowded_first_game()
        {
            var slimes = new[] { S(1, 1), S(2, 2), S(3, 3) };
            var first = CasinoAudience.Assign(new[] { G("A", 0) }, slimes, NoneYet, NoRefusals);
            var both = CasinoAudience.Assign(new[] { G("A", 0), G("B", 100) }, slimes, first, NoRefusals);
            Assert.Contains("B", both.Values);
            Assert.Contains("A", both.Values);
        }

        [Fact]
        public void An_assignment_is_sticky_across_rounds()
        {
            var games = new[] { G("A", 0), G("B", 1) };
            var cur = new Dictionary<ulong, string> { { 1, "A" } };
            var slimes = new[] { S(1, 0.9f) };
            Assert.Equal("A", CasinoAudience.Assign(games, slimes, cur, NoRefusals)[1]);
        }

        [Fact]
        public void A_slime_with_no_game_left_is_dropped()
        {
            var cur = new Dictionary<ulong, string> { { 1, "A" } };
            var r = CasinoAudience.Assign(new AudienceGame[0], new[] { S(1, 0) }, cur, NoRefusals);
            Assert.Empty(r);
        }

        [Fact]
        public void A_refused_slot_goes_to_the_next_nearest()
        {
            var games = new[] { G("A", 0) };
            var slimes = new[] { S(1, 1), S(2, 2), S(3, 3), S(4, 4) };
            var refused = new HashSet<(ulong, string)> { (1, "A") };
            var r = CasinoAudience.Assign(games, slimes, NoneYet, refused);
            Assert.False(r.ContainsKey(1));
            Assert.True(r.ContainsKey(4));
        }

        [Fact]
        public void A_session_ends_twenty_seconds_after_the_last_round_event()
        {
            Assert.False(CasinoAudience.Expired(119.9f, 100f));
            Assert.True(CasinoAudience.Expired(120f, 100f));
        }

        [Theory]
        [InlineData(true, 40f, false, true)]   // sent there, far: yes
        [InlineData(false, 5f, true, true)]    // near with a clear line: yes
        [InlineData(false, 5f, false, false)]  // near without sight: no
        [InlineData(false, 40f, true, false)]  // far with sight: no
        public void Watcher_truth_table(bool assigned, float meters, bool clear, bool expected)
            => Assert.Equal(expected, CasinoAudience.IsWatcher(assigned, meters, 12f, clear));
    }
}
