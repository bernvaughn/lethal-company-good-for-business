using System;
using System.Linq;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FloorJumpTests
    {
        private const float Upper = 4.96f, Lower = 0f;
        private static readonly (float x, float y, float z) StairTop = (-3.98f, 5.24f, -19.75f);
        private static readonly IReadOnlyList<(float x, float z, float r)> None = new List<(float, float, float)>();

        public static IEnumerable<object[]> Radii() => SizeStages.ParseScales(SizeStages.DefaultScales).Take(SizeStages.DefaultDoorLimit).Select(e => SlimeBody.WorldRadius(e, 1f)).Concat(new[] { 0.48f, 1.44f }).Distinct().Select(r => new object[] { r });

        private static List<LandingSpot> Deck(float y, float width = 4f, bool roof = false, bool inShip = true)
        {
            var list = new List<LandingSpot>();
            for (float x = -8f; x <= 0f; x += 0.5f)
                for (float z = -24f; z <= -16f; z += 0.5f)
                    list.Add(new LandingSpot { X = x, Y = y, Z = z, Width = width, Roof = roof, InShip = inShip });
            return list;
        }

        private static int Pick(List<LandingSpot> spots, (float x, float y, float z) from, (float x, float z) target, float r,
            JumpTally tally, IReadOnlyList<(float x, float z, float r)>? players = null, IReadOnlyList<(float x, float z, float r)>? slimes = null,
            Func<LandingSpot, bool>? body = null, Func<LandingSpot, bool>? arc = null, float? reach = null, bool stuck = false) =>
            FloorJump.Pick(spots, from, target, r, reach ?? FloorJump.Reach(r), players ?? None, slimes ?? None, body ?? (_ => true), arc ?? (_ => true), tally, stuck);

        [Fact]
        public void NarrowSpot_PassesWithSqueezeFactor_NotWithStrict()
        {
            float r = 0.5f;
            var spots = Deck(Lower, width: 0.5f);
            var strict = new JumpTally();
            Assert.Equal(-1, FloorJump.Pick(spots, StairTop, (-4f, -19f), r, FloorJump.Reach(r), None, None, _ => true, _ => true, strict, false, 1f));
            Assert.Equal(JumpRefusal.Narrow, strict.Top);
            Assert.True(FloorJump.Pick(spots, StairTop, (-4f, -19f), r, FloorJump.Reach(r), None, None, _ => true, _ => true, new JumpTally(), false, 0.33f) >= 0);
        }

        [Fact]
        public void TooNarrowSpot_StillRefusedWithSqueezeFactor()
        {
            var spots = Deck(Lower, width: 0.2f);
            var t = new JumpTally();
            Assert.Equal(-1, FloorJump.Pick(spots, StairTop, (-4f, -19f), 0.5f, FloorJump.Reach(0.5f), None, None, _ => true, _ => true, t, false, 0.33f));
            Assert.Equal(JumpRefusal.Narrow, t.Top);
        }

        [Theory, MemberData(nameof(Radii))]
        public void Down_FindsTheSpotNearestTheTarget(float r)
        {
            var spots = Deck(Lower);
            int i = Pick(spots, StairTop, (-4f, -19f), r, new JumpTally());
            Assert.True(i >= 0);
            Assert.Equal(-4f, spots[i].X);
            Assert.Equal(-19f, spots[i].Z);
        }

        [Theory, MemberData(nameof(Radii))]
        public void Up_FindsTheSpotNearestTheTarget(float r)
        {
            var spots = Deck(Upper);
            int i = Pick(spots, (-3f, Lower, -19f), (-4f, -20f), r, new JumpTally());
            Assert.True(i >= 0);
            Assert.Equal(Upper, spots[i].Y);
        }

        [Fact] public void SameFloorAndTooFar_AreRefused()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Upper), StairTop, (-4f, -19f), 0.48f, t));
            Assert.Equal(JumpRefusal.SameFloor, t.Top);
            t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower), (30f, Upper, 30f), (-4f, -19f), 0.48f, t));
            Assert.Equal(JumpRefusal.TooFar, t.Top);
        }

        [Fact] public void StuckJump_HasNoReachLimit()
        {
            Assert.True(Pick(Deck(Lower), (30f, Upper, 30f), (-4f, -19f), 0.48f, new JumpTally(), reach: float.MaxValue) >= 0);
        }

        [Theory, MemberData(nameof(Radii))]
        public void Player_IsNeverUnderTheLanding(float r)
        {
            var spots = Deck(Lower);
            var players = new List<(float, float, float)> { (-4f, -19f, 0.4f) };
            int i = Pick(spots, StairTop, (-4f, -19f), r, new JumpTally(), players);
            Assert.True(i >= 0);
            float dx = spots[i].X + 4f, dz = spots[i].Z + 19f;
            Assert.True(Math.Sqrt(dx * dx + dz * dz) >= r);
        }

        [Fact] public void EverySpotUnderAPlayer_ReportsPlayer()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, t, new List<(float, float, float)> { (-4f, -20f, 40f) }));
            Assert.Equal(JumpRefusal.Player, t.Top);
        }

        [Fact] public void Slime_AddsAMarginAndRefuses()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, t, null, new List<(float, float, float)> { (-4f, -20f, 40f) }));
            Assert.Equal(JumpRefusal.Slime, t.Top);
        }

        [Fact] public void Furniture_Refused()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, t, body: _ => false, reach: float.MaxValue));
            Assert.Equal(JumpRefusal.Furniture, t.Top);
        }

        [Fact] public void Furniture_OnlyChecksMaxChecksSpots()
        {
            int calls = 0;
            Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, new JumpTally(), body: _ => { calls++; return false; });
            Assert.Equal(FloorJump.MaxChecks, calls);
        }

        [Fact]
        public void CrowdedRetryLimitsBodyChecks()
        {
            int calls = 0;
            int pick = FloorJump.Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, FloorJump.Reach(0.48f),
                None, None, _ => { calls++; return false; }, _ => true, new JumpTally(), maxChecks: 8);
            Assert.Equal(-1, pick);
            Assert.Equal(8, calls);
        }

        [Fact] public void Rail_NarrowNodeRefused()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower, width: 0.5f), StairTop, (-4f, -19f), 0.48f, t));
            Assert.Equal(JumpRefusal.Narrow, t.Top);
        }

        [Fact] public void Roof_Refused()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Upper, roof: true), (-3f, Lower, -19f), (-4f, -19f), 0.48f, t));
            Assert.Equal(JumpRefusal.Roof, t.Top);
        }

        [Fact] public void OutsideShip_Refused()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower, inShip: false), StairTop, (-4f, -19f), 0.48f, t));
            Assert.Equal(JumpRefusal.OutsideShip, t.Top);
        }

        [Fact] public void Arc_RefusedForARouteJump_ButStuckJumpTakesTheNearestClearSpot()
        {
            var t = new JumpTally();
            Assert.Equal(-1, Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, t, arc: _ => false, reach: float.MaxValue));
            Assert.Equal(JumpRefusal.Arc, t.Top);
            var spots = Deck(Lower);
            int i = Pick(spots, StairTop, (-4f, -19f), 0.48f, new JumpTally(), arc: _ => false, stuck: true);
            Assert.True(i >= 0);
            Assert.Equal(-4f, spots[i].X);
        }

        [Fact] public void Stuck_NeverRelaxesTheLandingChecks()
        {
            Assert.Equal(-1, Pick(Deck(Lower), StairTop, (-4f, -19f), 0.48f, new JumpTally(), body: _ => false, arc: _ => false, stuck: true));
        }

        [Theory]
        [InlineData(4.96f)]
        [InlineData(5.24f)]
        public void Peak_ClearsTheHigherFloorByAtLeast1_3m(float rise)
        {
            float peak = FloorJump.Peak(rise, 0f); // down: high end is the start
            float line = rise * (1f - 0.2f);
            Assert.True(FloorJump.ArcHeight(0.2f, peak) + line - rise >= 1.3f - 1e-3f);
            float peakUp = FloorJump.Peak(0f, rise); // up: high end is the landing
            float lineUp = rise * 0.8f;
            Assert.True(FloorJump.ArcHeight(0.8f, peakUp) + lineUp - rise >= 1.3f - 1e-3f);
        }

        [Fact] public void FirstOtherFloorCorner_OnARouteFromTheStairTop()
        {
            var route = new List<(float x, float y, float z)> { (-3.98f, 5.24f, -19.75f), (-3.9f, 2.5f, -19f), (-3.8f, 0.4f, -18f), (-3f, 0f, -17f) };
            Assert.Equal(1, FloorJump.FirstOtherFloorCorner(Upper, route));
            Assert.Equal(-1, FloorJump.FirstOtherFloorCorner(Upper, new List<(float, float, float)> { (0f, 5f, 0f) }));
        }

        [Fact] public void FloorStall_DueAfterTenSecondsWithNoProgress()
        {
            var s = new FloorStall();
            Assert.False(s.Due(100f, 10f));
            s.Note(8f, 0f);
            s.Note(7.9f, 5f);
            Assert.False(s.Due(9f, 10f));
            Assert.True(s.Due(10f, 10f));
        }

        [Fact] public void FloorStall_ProgressRestartsTheTimer_AndResetClears()
        {
            var s = new FloorStall();
            s.Note(8f, 0f);
            s.Note(5f, 9f);
            Assert.False(s.Due(15f, 10f));
            s.Reset();
            Assert.False(s.Due(100f, 10f));
        }

        [Fact] public void Duration_StaysInLaunchRange()
        {
            float d = FloorJump.Duration(3f, 5f);
            Assert.InRange(d, LaunchPath.MinSeconds, LaunchPath.MaxSeconds);
        }
    
    }

    public class TwoStoryShipJumpTests
    {
        private const float Upper = 4.96f;
        private static readonly IReadOnlyList<(float x, float z, float r)> None = new List<(float, float, float)>();

        private sealed class Layout
        {
            public readonly List<LandingSpot> Spots = new List<LandingSpot>();
            public readonly List<bool> Stair = new List<bool>();
        }

        private static bool InBox(float x, float z, float x0, float x1, float z0, float z1) => x >= x0 && x <= x1 && z >= z0 && z <= z1;
        private static bool Furniture(float x, float z) => InBox(x, z, -7f, -4f, -9f, -6f);
        private static bool OnDeck(float x, float z) => InBox(x, z, -8f, 0f, -20f, -10f);
        private static bool OnStair(float x, float z) => InBox(x, z, -4.5f, -3.5f, -26f, -21f);

        // Lower floor y 0, x -10..4, z -26..-4. Upper deck y 4.96 over x -8..0, z -20..-10. Stairs rise from z -26 to -21.
        private static Layout Build()
        {
            var cells = new List<(int ix, int iz, float y, bool stair)>();
            for (float x = -10f; x <= 4f; x += 0.5f)
                for (float z = -26f; z <= -4f; z += 0.5f)
                {
                    if (OnStair(x, z)) cells.Add(((int)(x * 2), (int)(z * 2), 4.96f * (z + 26f) / 5f, true));
                    else cells.Add(((int)(x * 2), (int)(z * 2), 0f, false));
                    if (OnDeck(x, z)) cells.Add(((int)(x * 2), (int)(z * 2), Upper, false));
                }
            var under = FloorJump.UnderDeckFlags(cells.Select(c => (c.ix, c.iz, c.y)).ToList());
            var l = new Layout();
            for (int i = 0; i < cells.Count; i++)
                l.Spots.Add(new LandingSpot { X = cells[i].ix / 2f, Y = cells[i].y, Z = cells[i].iz / 2f, Width = cells[i].stair ? 1f : 4f, InShip = true, UnderDeck = under[i] });
            foreach (var c in cells) l.Stair.Add(c.stair);
            return l;
        }

        public static IEnumerable<object[]> Radii() =>
            SizeStages.ParseScales(SizeStages.DefaultScales).Take(SizeStages.DefaultDoorLimit).Select(e => SlimeBody.WorldRadius(e, 1f)).Concat(new[] { 1.44f }).Distinct().Select(r => new object[] { r });

        private static int Pick(Layout l, List<LandingSpot> spots, (float x, float y, float z) from, (float x, float z) target, float r, float? reach = null) =>
            FloorJump.Pick(spots, from, target, r, reach ?? FloorJump.Reach(r), None, None,
                s => !Furniture(s.X, s.Z), _ => true, new JumpTally());

        private static List<LandingSpot> OnLevel(Layout l, float level) =>
            l.Spots.Where(s => Math.Abs(s.Y - level) <= FloorJump.LevelBin && !OnStairSpot(s)).ToList();

        private static bool OnStairSpot(LandingSpot s) => OnStair(s.X, s.Z);

        [Theory, MemberData(nameof(Radii))]
        public void Down_FromEveryUpperEdgeNode_FindsAnOpenLowerSpot(float r)
        {
            var l = Build();
            var lower = OnLevel(l, 0f);
            var edge = l.Spots.Where(s => s.Y > 4f && (s.X == -8f || s.X == 0f || s.Z == -20f || s.Z == -10f)).ToList();
            Assert.NotEmpty(edge);
            foreach (var e in edge)
            {
                int i = Pick(l, lower, (e.X, e.Y, e.Z), (-4f, -24f), r);
                Assert.True(i >= 0, $"no landing from {e.X},{e.Z} at radius {r}");
                var s = lower[i];
                Assert.Equal(0f, s.Y);
                Assert.False(s.UnderDeck);
                Assert.False(Furniture(s.X, s.Z));
                Assert.False(OnStair(s.X, s.Z));
            }
        }

        [Theory, MemberData(nameof(Radii))]
        public void Up_FromTheStairFoot_FindsAnUpperSpot(float r)
        {
            var l = Build();
            var upper = OnLevel(l, Upper);
            foreach (var (x, z) in new[] { (-4f, -25f), (-2f, -24f), (-6f, -23f), (0f, -22f) })
            {
                int i = Pick(l, upper, (x, 0f, z), (-4f, -19.75f), r);
                Assert.True(i >= 0, $"no landing from {x},{z} at radius {r}");
                Assert.Equal(Upper, upper[i].Y);
            }
        }

        [Fact] public void MinReach_IsFixedAndCoversTheLayout()
        {
            foreach (float r in new[] { 0f, 0.24f, 1.44f, 5f }) Assert.True(FloorJump.Reach(r) >= FloorJump.MinReach);
            Assert.Equal(FloorJump.MinReach, FloorJump.Reach(0f));
            var l = Build();
            var lower = OnLevel(l, 0f).Where(s => !s.UnderDeck && !Furniture(s.X, s.Z)).ToList();
            var edge = l.Spots.Where(s => s.Y > 4f && (s.X == -8f || s.X == 0f || s.Z == -20f || s.Z == -10f)).ToList();
            foreach (var e in edge)
            {
                float nearest = lower.Min(s => (float)Math.Sqrt((s.X - e.X) * (s.X - e.X) + (s.Z - e.Z) * (s.Z - e.Z)));
                Assert.True(nearest <= FloorJump.MinReach);
            }
        }

        [Fact] public void FloorLevel_IgnoresStairsAndFindsTheLowerFloorForAMidStairTarget()
        {
            var l = Build();
            var ys = l.Spots.Select(s => s.Y).ToList();
            Assert.True(FloorJump.FloorLevel(ys, Upper, 2.5f, out float level));
            Assert.InRange(level, -0.01f, 0.01f);
            Assert.True(FloorJump.FloorLevel(ys, 0f, 2.5f, out level));
            Assert.InRange(level, Upper - 0.01f, Upper + 0.01f);
        }

        [Fact] public void MoreThanFiveSpotsAreCandidates_AndChecksStayBounded()
        {
            var l = Build();
            var lower = OnLevel(l, 0f);
            int checks = 0;
            FloorJump.Pick(lower, (-4f, Upper, -19f), (-4f, -24f), 0.24f, FloorJump.Reach(0.24f), None, None,
                s => { checks++; return false; }, _ => true, new JumpTally());
            Assert.Equal(FloorJump.MaxChecks, checks);
            Assert.True(lower.Count(s => !s.UnderDeck) > 5);
        }

        [Fact] public void UnderDeckSpots_AreRefusedWithoutPhysics()
        {
            var l = Build();
            var under = l.Spots.Where(s => s.Y == 0f && s.UnderDeck && OnDeck(s.X, s.Z)).ToList();
            Assert.NotEmpty(under);
            var t = new JumpTally();
            int checks = 0;
            Assert.Equal(-1, FloorJump.Pick(under, (-4f, Upper, -19f), (-4f, -15f), 0.24f, 20f, None, None, s => { checks++; return true; }, _ => true, t));
            Assert.Equal(0, checks);
            Assert.Equal(JumpRefusal.UnderDeck, t.Top);
        }

        private static List<LandingSpot> Open(List<LandingSpot> spots) =>
            spots.Select(s => { s.Open = true; return s; }).ToList();

        [Fact] public void LastResort_SkipsClosedNarrowAndOccupiedSpots_AndNeverUsesABlockedOne()
        {
            var l = Build();
            var lower = Open(OnLevel(l, 0f));
            var r = new Random(1);
            int i = FloorJump.LastResort(lower, (-4f, Upper, -19f), (-4f, -24f), 0.5f, None, None, s => !Furniture(s.X, s.Z), r);
            Assert.True(i >= 0);
            Assert.False(lower[i].UnderDeck);
            Assert.False(Furniture(lower[i].X, lower[i].Z));
            Assert.Equal(-1, FloorJump.LastResort(lower, (-4f, Upper, -19f), (-4f, -24f), 0.5f, None, None, _ => false, r));
            var closed = OnLevel(l, 0f);
            Assert.Equal(-1, FloorJump.LastResort(closed, (-4f, Upper, -19f), (-4f, -24f), 0.5f, None, None, _ => true, r));
            var narrow = lower.Select(s => { s.Width = 0.8f; return s; }).ToList();
            Assert.Equal(-1, FloorJump.LastResort(narrow, (-4f, Upper, -19f), (-4f, -24f), 0.5f, None, None, _ => true, r));
            Assert.Equal(-1, FloorJump.LastResort(new List<LandingSpot>(), (0f, Upper, 0f), (0f, 0f), 0.5f, None, None, _ => true, r));
            var all = lower.Select(s => (s.X, s.Z, 0.5f)).ToList();
            Assert.Equal(-1, FloorJump.LastResort(lower, (-4f, Upper, -19f), (-4f, -24f), 0.5f, all, None, _ => true, r));
            Assert.Equal(-1, FloorJump.LastResort(lower, (-4f, Upper, -19f), (-4f, -24f), 0.5f, None, all, _ => true, r));
        }

        [Fact] public void LastResort_VariesItsLanding()
        {
            var lower = Open(OnLevel(Build(), 0f));
            var seen = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
                seen.Add(FloorJump.LastResort(lower, (-4f, Upper, -19f), (-4f, -24f), 0.5f, None, None, s => !Furniture(s.X, s.Z), new Random(seed)));
            Assert.True(seen.Count > 1);
        }

        [Fact] public void Gate_NeverForWanderOrHeadingOutAtTheDoor()
        {
            var g = new LastResortGate();
            for (int k = 0; k < 5; k++) g.Fail((1f, 1f), k * 10f, JumpRefusal.Furniture);
            Assert.False(g.Due(100f, FloorChangeReason.Wander, false, 30f));
            Assert.False(g.Due(100f, FloorChangeReason.Leaving, true, 30f));
            Assert.True(g.Due(100f, FloorChangeReason.Leaving, false, 30f));
        }

        [Fact] public void Gate_NeedsThreeCountedRefusalsAndTheSeconds()
        {
            var g = new LastResortGate();
            g.Fail((1f, 1f), 0f, JumpRefusal.Furniture);
            g.Fail((1f, 1f), 1f, JumpRefusal.Furniture);
            Assert.False(g.Due(40f, FloorChangeReason.Job, false, 30f));
            g.Fail((1f, 1f), 2f, JumpRefusal.Arc);
            Assert.False(g.Due(20f, FloorChangeReason.Job, false, 30f));
            Assert.True(g.Due(32f, FloorChangeReason.Job, false, 30f));
            g.Fail((9f, 9f), 33f, JumpRefusal.Furniture);
            Assert.Equal(1, g.Count);
            Assert.False(g.Due(100f, FloorChangeReason.Job, false, 30f));
        }

        [Fact] public void Gate_SlimeAndPlayerRefusalsDoNotCount()
        {
            var g = new LastResortGate();
            for (int k = 0; k < 20; k++) g.Fail((1f, 1f), k, k % 2 == 0 ? JumpRefusal.Slime : JumpRefusal.Player);
            Assert.Equal(0, g.Count);
            Assert.False(g.Due(100f, FloorChangeReason.Home, false, 30f));
        }

        [Fact] public void Gate_HasACooldownAfterAFloorChange()
        {
            var g = new LastResortGate();
            g.NoteFloorChange(100f);
            for (int k = 0; k < 4; k++) g.Fail((1f, 1f), 100f + k, JumpRefusal.Furniture);
            Assert.False(g.Due(150f, FloorChangeReason.Job, false, 30f));
            Assert.True(g.Due(161f, FloorChangeReason.Job, false, 30f));
        }

        [Fact] public void WantsOtherFloor_IsAboutOneInSix()
        {
            var rng = new Random(7);
            int n = 0;
            for (int k = 0; k < 6000; k++) if (FloorJump.WantsOtherFloor(rng.NextDouble())) n++;
            Assert.InRange(n, 850, 1150);
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class WrongFloorTests
    {
        private const float Upper = 4.96f, Lower = 0f;
        private static readonly IReadOnlyList<(float x, float z, float r)> None = new List<(float, float, float)>();

        private static List<LandingSpot> Deck(float y)
        {
            var list = new List<LandingSpot>();
            for (float x = -8f; x <= 0f; x += 0.5f)
                for (float z = -24f; z <= -16f; z += 0.5f)
                    list.Add(new LandingSpot { X = x, Y = y, Z = z, Width = 4f, InShip = true });
            return list;
        }

        // ---- Wrong floor ----

        [Fact]
        public void Pick_FindsTheNearEdgeWhenFarSpotsAreBlocked()
        {
            // 40 spots across the ship fail the arc check. The one beside the slime is clear.
            var spots = Deck(Lower);
            var from = (-0.5f, Upper, -16.5f);
            var near = spots.First(s => s.X == -0.5f && s.Z == -17f);
            int i = FloorJump.Pick(spots, from, (-8f, -24f), 0.48f, float.MaxValue, None, None, _ => true,
                s => s.X == near.X && s.Z == near.Z, new JumpTally());
            Assert.True(i >= 0);
            Assert.Equal(near.X, spots[i].X);
            Assert.Equal(near.Z, spots[i].Z);
        }

        [Fact]
        public void WrongFloorClock_DueAtTenSeconds_NotAtNine()
        {
            var c = new WrongFloorClock();
            c.Note(100f, Upper, Lower);
            Assert.False(c.Due(109f));
            Assert.True(c.Due(110f));
            Assert.Equal(10f, FloorJump.WrongFloorFallbackSeconds);
        }

        [Fact]
        public void WrongFloorClock_ResetsOnAFloorChange()
        {
            var c = new WrongFloorClock();
            c.Note(100f, Upper, Lower);
            c.Note(105f, Lower, Lower); // it reached its floor
            c.Note(106f, Upper, Lower); // and left it again: a new clock
            Assert.False(c.Due(112f));
            Assert.True(c.Due(116f));
        }

        [Fact]
        public void WrongFloorClock_NeedsNoLandedState()
        {
            // Pure time and height: the same in orbit and landed.
            var c = new WrongFloorClock();
            c.Note(0f, Upper, Lower);
            Assert.True(c.Due(10f));
            c.Reset();
            Assert.False(c.Due(50f));
        }

        [Fact]
        public void FallbackSpot_AcceptsUnderDeck_RefusesRoofNarrowAndOccupied()
        {
            float r = 0.48f;
            var from = (0f, Upper, 0f);
            LandingSpot Spot(float x, bool under = false, bool roof = false, float w = 4f, bool open = true) =>
                new LandingSpot { X = x, Y = Lower, Z = 0f, Width = w, InShip = true, UnderDeck = under, Roof = roof, Open = open };
            var spots = new List<LandingSpot> { Spot(1f, roof: true), Spot(2f, w: 0.5f), Spot(3f, open: false), Spot(4f), Spot(7f, under: true) };
            var slimes = new List<(float x, float z, float r)> { (4f, 0f, 0.5f) };
            int i = FloorJump.FallbackSpot(spots, from, r, slimes, None, _ => true);
            Assert.Equal(4, i); // the under-deck spot is fine
            Assert.Equal(-1, FloorJump.FallbackSpot(spots.Take(4).ToList(), from, r, slimes, None, _ => true));
            Assert.Equal(-1, FloorJump.FallbackSpot(spots, from, r, slimes, None, _ => false));
            Assert.Equal(-1, FloorJump.FallbackSpot(new List<LandingSpot> { Spot(1f) }, (0f, Lower, 0f), r, None, None, _ => true)); // same floor
        }
    }
}
