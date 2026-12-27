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

        public static IEnumerable<object[]> Radii() => SizeStages.ParseScales(SizeStages.DefaultScales).Select(SlimeBody.Radius).Concat(new[] { 0.48f, 1.44f }).Distinct().Select(r => new object[] { r });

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
}
