using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractRouteTests
    {
        private static readonly ISet<string> Ignored = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnored);
        private static readonly ISet<string> NoNever = SlimeCombat.ParseNames("");
        private static DistractMonster M(string name, float x, float z, bool alive = true, bool outside = true)
            => new DistractMonster { Name = name, Alive = alive, Outside = outside, Pos = (x, z), Speed = 10f }; // fast: the start rule reaches as far as the notice range
        // Old tests measured to the crew; the slime sits at the first player (or the ship) so the range is the same.
        private static int PT(IReadOnlyList<DistractMonster> ms, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, float notice, ISet<string> ig, ISet<string> nv)
            => DistractRoute.PickTarget(ms, players, ship, players.Count > 0 ? players[0] : ship ?? (0f, 0f), 0f, true, notice, ig, nv);
        private static readonly (float x, float z)[] NoPlayers = new (float, float)[0];

        [Fact]
        public void TargetIsListedAliveOutdoorAndInRange()
        {
            var ms = new[] { M("Hoarding bug", 5, 0), M("MouthDog", 10, 0, alive: false), M("ForestGiant", 10, 0, outside: false), M("MouthDog", 60, 0), M("ForestGiant", 30, 0) };
            Assert.Equal(4, PT(ms, new[] { (0f, 0f) }, null, 40f, Ignored, NoNever));
            Assert.Equal(-1, PT(ms, new[] { (0f, 0f) }, null, 20f, Ignored, NoNever));
        }

        [Fact]
        public void NearestToTheCrewWinsAndTheShipCounts()
        {
            var ms = new[] { M("MouthDog", 30, 0), M("ForestGiant", 0, 20) };
            Assert.Equal(1, PT(ms, new[] { (0f, 0f) }, null, 40f, Ignored, NoNever));
            ms[0].Chasing = ms[1].Chasing = true; // with no player there is no start distance: only a chase draws
            Assert.Equal(0, PT(ms, NoPlayers, (30f, 5f), 40f, Ignored, NoNever));
        }

        [Fact]
        public void DrawsEveryMonsterThatAttacksSlimes()
        {
            Assert.True(DistractRoute.Draws("SomeModdedThing", Ignored, NoNever));
            Assert.True(DistractRoute.Draws("Raptor", Ignored, NoNever)); // on the too-big list, still drawn
            Assert.False(DistractRoute.Draws("Hoarding bug", Ignored, NoNever));
            Assert.False(DistractRoute.Draws("Puffer", Ignored, NoNever));
            Assert.False(DistractRoute.Draws("", Ignored, NoNever));
            Assert.False(DistractRoute.Draws(null, Ignored, NoNever));
        }

        [Fact]
        public void NeverDistractsOptsOutByName()
        {
            var never = SlimeCombat.ParseNames(" mouthdog , Raptor");
            Assert.False(DistractRoute.Draws("MouthDog", Ignored, never));
            Assert.False(DistractRoute.Draws("Raptor", Ignored, never));
            Assert.True(DistractRoute.Draws("ForestGiant", Ignored, never));
            var ms = new[] { M("MouthDog", 10, 0), M("ForestGiant", 12, 0) };
            Assert.Equal(1, PT(ms, new[] { (0f, 0f) }, null, 40f, Ignored, never));
        }

        [Fact]
        public void ChasingMonsterWinsOverNearerCalmOne()
        {
            var calm = M("MouthDog", 10, 0);
            var far = M("Raptor", 30, 0);
            far.Chasing = true;
            var near = M("T-rex", 20, 0);
            near.Chasing = true;
            var at = new[] { (0f, 0f) };
            Assert.Equal(1, PT(new[] { calm, far }, at, null, 40f, Ignored, NoNever));
            Assert.Equal(0, PT(new[] { far, calm }, at, null, 40f, Ignored, NoNever));
            Assert.Equal(1, PT(new[] { far, near }, at, null, 40f, Ignored, NoNever));
        }

        [Fact]
        public void SwitchesOnlyFromCalmToChasing()
        {
            Assert.True(DistractRoute.ShouldSwitch(false, true));
            Assert.False(DistractRoute.ShouldSwitch(true, true));
            Assert.False(DistractRoute.ShouldSwitch(false, false));
            Assert.False(DistractRoute.ShouldSwitch(true, false));
        }

        [Fact]
        public void CanRedirectRules()
        {
            var players = new[] { (0f, 0f) };
            Assert.True(DistractRoute.CanRedirect((30, 0), (5, 0), players, null, 40f, 12f)); // player behind the monster
            Assert.False(DistractRoute.CanRedirect((30, 0), (-5, 0), players, null, 40f, 12f)); // player between monster and slime
            Assert.False(DistractRoute.CanRedirect((5, 0), (20, 0), players, null, 40f, 12f)); // slime near the crew
            Assert.False(DistractRoute.CanRedirect((20, 0), (5, 0), NoPlayers, (15, 0), 40f, 12f)); // slime near the ship
            Assert.False(DistractRoute.CanRedirect((60, 0), (5, 0), players, null, 40f, 12f)); // slime beyond NoticeMeters
            Assert.True(DistractRoute.CanRedirect((30, 0), (50, 0), players, null, 40f, 12f)); // path passes no player
        }

        [Fact]
        public void RedirectWatchReportsOnceWhenTheAiKeepsReplacing()
        {
            var w = new RedirectWatch();
            bool reported = false;
            int count = 0;
            for (float t = 0f; t < 6f; t += 0.1f)
                if (w.Frame(t, true)) { reported = true; count++; }
            Assert.True(reported);
            Assert.Equal(1, count);
            var ok = new RedirectWatch();
            for (float t = 0f; t < 6f; t += 0.1f) Assert.False(ok.Frame(t, false));
        }

        [Fact]
        public void RedirectWatchResetJudgesANewMonsterAlone()
        {
            var w = new RedirectWatch();
            for (float t = 0f; t < 4f; t += 0.1f) w.Frame(t, true);
            w.ResetAll();
            bool again = false;
            for (float t = 10f; t < 14f; t += 0.1f) again |= w.Frame(t, true);
            Assert.True(again);
            w.ResetAll();
            for (float t = 20f; t < 24f; t += 0.1f) Assert.False(w.Frame(t, false));
        }

        [Fact]
        public void DistractsKeyIsRetired()
        {
            Assert.Contains("Distracts", ConfigRules.RetiredDistractionKeys);
        }

        [Fact]
        public void HopAwayIsNeverCloserToAPlayerOrTheShip()
        {
            var players = new[] { (0f, 0f) };
            var ship = ((float, float)?)(2f, 0f);
            var cands = new List<(float x, float z)> { (14, 0), (16, 3), (20, 0), (13, 6) };
            Assert.True(DistractRoute.PickAwayHop((15, 0), (30, 0), players, ship, cands, 12f, out var spot));
            Assert.Equal((20f, 0f), spot);
            foreach (var c in new[] { (14f, 0f), (13f, 6f) })
                Assert.False(DistractRoute.IsSafeHop((15, 0), (30, 0), players, ship, c, 12f));
        }

        [Fact]
        public void SpotNearAPlayerIsDroppedEvenWhenFartherThanNow()
        {
            var players = new[] { (0f, 0f), (30f, 0f) };
            Assert.False(DistractRoute.IsSafeHop((10, 0), null, players, null, (25, 0), 12f));
        }

        [Fact]
        public void MonsterPathPastAPlayerIsDropped()
        {
            var players = new[] { (20f, 5f) };
            // the spot is far from the player, but the monster's line to it passes 5 m from the player
            Assert.False(DistractRoute.IsSafeHop((40, 40), (0, 0), players, null, (40, 0), 12f));
            Assert.True(DistractRoute.IsSafeHop((40, 40), (0, 40), players, null, (40, 40), 12f));
        }

        [Fact]
        public void HoldsWhenBoxedIn()
        {
            var players = new[] { (0f, 0f) };
            var cands = new List<(float x, float z)> { (13, 0), (10, 5), (0, 12) };
            Assert.False(DistractRoute.PickAwayHop((15, 0), null, players, null, cands, 12f, out _));
            Assert.False(DistractRoute.PickAwayHop((15, 0), null, players, null, new List<(float x, float z)>(), 12f, out _));
        }

        [Fact]
        public void ShipRuleAloneDropsAShipwardSpot()
        {
            Assert.False(DistractRoute.IsSafeHop((20, 0), null, NoPlayers, (0, 0), (17, 0), 12f));
            Assert.True(DistractRoute.IsSafeHop((20, 0), null, NoPlayers, (0, 0), (24, 0), 12f));
        }

        [Fact]
        public void HoldSecondsAndSegment()
        {
            Assert.Equal(2.5f, DistractRoute.HoldSeconds("MouthDog"));
            Assert.Equal(3f, DistractRoute.HoldSeconds("forestgiant"));
            Assert.Equal(1f, DistractRoute.SegmentDistance((1, 1), (0, 0), (2, 0)), 3);
            Assert.Equal(2f, DistractRoute.SegmentDistance((4, 0), (0, 0), (2, 0)), 3);
        }

        [Fact]
        public void NoLureNearTheShipOrAPlayer()
        {
            var players = new[] { (0f, 0f) };
            Assert.False(DistractRoute.CanLure((0, 0), (50, 0), players, (0, 0), 12f)); // on the ship
            Assert.False(DistractRoute.CanLure((5, 0), (50, 0), players, null, 12f)); // a player 5 m away
            Assert.False(DistractRoute.CanLure((30, 0), (50, 0), NoPlayers, (25, 0), 12f)); // near the ship
        }

        [Fact]
        public void LureWhenFarAndTheMonsterDoesNotPassAPlayer()
        {
            var players = new[] { (0f, 0f) };
            Assert.True(DistractRoute.CanLure((30, 0), (60, 0), players, (0, 0), 12f));
            Assert.True(DistractRoute.CanLure((30, 0), null, players, (0, 0), 12f));
            // the monster is on the far side of the crew: its line to the slime passes the player
            Assert.False(DistractRoute.CanLure((30, 0), (-30, 0), players, (0, 0), 12f));
        }

        [Fact]
        public void BoxedInSlimeStaysQuiet()
        {
            var players = new[] { (0f, 0f), (4f, 4f) };
            var cands = new List<(float x, float z)> { (3, 0), (0, 6), (-5, 5) };
            Assert.False(DistractRoute.PickAwayHop((2, 2), null, players, (0, 0), cands, 12f, out _));
            Assert.False(DistractRoute.CanLure((2, 2), (40, 0), players, (0, 0), 12f));
        }
    
        private static (float x, float z)[] Ring((float x, float z) c, float r, int n)
        {
            var l = new (float x, float z)[n];
            for (int k = 0; k < n; k++) { double a = k * System.Math.PI * 2 / n; l[k] = (c.x + r * (float)System.Math.Cos(a), c.z + r * (float)System.Math.Sin(a)); }
            return l;
        }

        [Fact]
        public void PlayerAtShipSlimeOnRestRingGetsAHop()
        {
            var players = new[] { (3f, 0f) };
            var slime = (20f, 0f);
            var monster = (-5f, 0f);
            var cands = Ring(slime, 8f, 12);
            Assert.False(DistractRoute.PickAwayHop(slime, monster, players, (0f, 0f), cands, 12f, out _));
            var move = DistractRoute.ChooseMove(slime, monster, players, (0f, 0f), cands, 12f, false, out var spot);
            Assert.Equal(DistractMove.LeastBad, move);
            Assert.True(System.Math.Abs(spot.x - 28f) < 0.01f && System.Math.Abs(spot.z) < 0.01f);
        }

        [Fact]
        public void TooBigHoldsAndCallsWhenMonsterIsNearerToIt()
        {
            var players = new[] { (3f, 0f) };
            var slime = (20f, 0f);
            var monster = (20f, 25f);
            var cands = new[] { (3f, 0f), (4f, 1f) }; // none safe
            Assert.Equal(DistractMove.HoldAndCall, DistractRoute.ChooseMove(slime, monster, players, (0f, 0f), cands, 12f, true, out _));
            Assert.NotEqual(DistractMove.HoldAndCall, DistractRoute.ChooseMove(slime, monster, players, (0f, 0f), cands, 12f, false, out _));
        }

        [Fact]
        public void HoldsWhenMonsterIsClearOfEveryPlayer()
        {
            var players = new[] { (0f, 0f) };
            var move = DistractRoute.ChooseMove((5f, 0f), (50f, 50f), players, (0f, 0f), new[] { (1f, 0f) }, 12f, false, out _);
            Assert.Equal(DistractMove.HoldClear, move);
        }

        [Fact]
        public void LeastBadNeverGoesTowardTheMonsterLine()
        {
            var players = new[] { (0f, 0f) };
            var slime = (0f, 10f);
            var monster = (40f, 0f);
            // (5,0) is on the monster line (closer to it than the slime is); (0,18) is away.
            Assert.True(DistractRoute.PickLeastBad(slime, monster, players, null, new[] { (5f, 0f), (0f, 18f) }, out var spot));
            Assert.Equal((0f, 18f), spot);
            Assert.False(DistractRoute.PickLeastBad(slime, monster, players, null, new[] { (5f, 0f) }, out _));
        }

        [Fact]
        public void ChasingMonster111MetresAwayIsNotDrawn()
        {
            var c = M("Centipede", 110, 0);
            c.Chasing = true;
            var ms = new[] { c };
            Assert.Equal(-1, DistractRoute.PickTarget(ms, new[] { (111f, 0f) }, null, (0f, 0f), 0f, true, 40f, Ignored, NoNever));
            Assert.Equal(DistractSkip.TooFar, DistractRoute.Skip(c, (0f, 0f), 0f, true, 40f, Ignored, NoNever));
        }

        [Fact]
        public void InsideMonsterIsNotDrawnFromOutsideAndBack()
        {
            var inside = M("MouthDog", 5, 0, outside: false);
            var outside = M("MouthDog", 5, 0);
            Assert.Equal(-1, DistractRoute.PickTarget(new[] { inside }, NoPlayers, null, (0f, 0f), 0f, true, 40f, Ignored, NoNever));
            Assert.Equal(DistractSkip.OtherSide, DistractRoute.Skip(inside, (0f, 0f), 0f, true, 40f, Ignored, NoNever));
            Assert.Equal(DistractSkip.OtherSide, DistractRoute.Skip(outside, (0f, 0f), 0f, false, 40f, Ignored, NoNever));
            var deep = M("MouthDog", 0, 0);
            deep.Y = -200f;
            Assert.Equal(DistractSkip.TooFar, DistractRoute.Skip(deep, (0f, 0f), 0f, true, 40f, Ignored, NoNever));
        }

        [Fact]
        public void ReleaseOnlyBeyondOneAndAHalfNotice()
        {
            Assert.False(DistractRoute.ShouldRelease((0f, 0f), 0f, true, M("MouthDog", 59, 0), 40f));
            Assert.True(DistractRoute.ShouldRelease((0f, 0f), 0f, true, M("MouthDog", 61, 0), 40f));
            Assert.True(DistractRoute.ShouldRelease((0f, 0f), 0f, true, M("MouthDog", 5, 0, outside: false), 40f));
        }

        [Fact]
        public void TallyCountsAndResets()
        {
            var t = new DistractTally();
            t.Add(DistractMove.Safe);
            t.Add(DistractMove.LeastBad);
            t.Add(DistractMove.LeastBad);
            Assert.Equal(3, t.Total);
            Assert.Contains("least bad 2", t.Summary());
            t.Reset();
            Assert.Equal(0, t.Total);
        }

        [Fact]
        public void HarmlessCreaturesAreNeverDrawnOrPicked()
        {
            var none = new HashSet<string>();
            var never = SlimeCombat.Merge(none, SlimeCombat.ParseNames(SlimeCombat.DefaultHarmless));
            // Even with an empty ignore list, a harmless creature is not drawn.
            Assert.False(DistractRoute.Draws("Manticoil", none, never));
            Assert.False(DistractRoute.Draws("Docile Locust Bees", none, never));
            Assert.True(DistractRoute.Draws("Red Locust Bees", none, never));
            var big = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnoredTooBig);
            // A too-big slime draws the monsters on the too-big ignore list too, but they never hold it.
            Assert.True(DistractRoute.Draws("Red Locust Bees", none, never));
            Assert.True(DistractRoute.Draws("Raptor", none, never));
            Assert.False(DistractRoute.HoldsTooBig("Raptor", big));
            Assert.False(DistractRoute.HoldsTooBig("Red Locust Bees", big));
            Assert.True(DistractRoute.HoldsTooBig("MouthDog", big));
            // NeverDistracts and MonstersThatIgnoreSlimes still win.
            Assert.False(DistractRoute.Draws("Raptor", none, SlimeCombat.Merge(never, new HashSet<string> { "Raptor" })));
            Assert.False(DistractRoute.Draws("Raptor", new HashSet<string> { "Raptor" }, never));
            var rap = new[] { M("Raptor", 20, 0) };
            Assert.Equal(0, DistractRoute.PickTarget(rap, new[] { (0f, 0f) }, null, (0f, 0f), 0f, true, 40f, none, never));
            Assert.False(DistractRoute.Draws("Tulip Snake", SlimeCombat.ParseNames(SlimeCombat.DefaultIgnored), never));
            var ms = new[] { M("Manticoil", 5, 0), M("MouthDog", 30, 0) };
            Assert.Equal(1, DistractRoute.PickTarget(ms, new[] { (0f, 0f) }, null, (0f, 0f), 0f, true, 40f, none, never));
        }
    }
}
