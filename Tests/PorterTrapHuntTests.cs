using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterTrapHuntTests
    {
        private static TrapFacts T(bool turret, float pile = 2f, float slime = 5f, bool given = false, bool gone = false) =>
            new TrapFacts { IsTurret = turret, PileMeters = pile, SlimeMeters = slime, GivenUp = given, Gone = gone };

        private static int Pick(params TrapFacts[] t) => PorterTrapHunt.Pick(new List<TrapFacts>(t), PorterTrapHunt.ReachMeters);

        [Fact]
        public void WaitingTrapsCountOnlyWhenAsked()
        {
            var turret = T(true);
            turret.Settling = true;
            var mine = T(false);
            mine.Settling = true;
            Assert.Equal(-1, PorterTrapHunt.Pick(new[] { mine }, 10f));
            Assert.Equal(1, PorterTrapHunt.Pick(new[] { mine, turret }, 10f, includeWaiting: true));
            turret.Settling = false;
            Assert.Equal(0, Pick(turret));
        }

        [Fact]
        public void SettlingLandmineIsPickedToEatFirst()
        {
            var mine = T(false);
            mine.Settling = true;
            Assert.Equal(0, PorterTrapHunt.Pick(new[] { mine }, 10f, includeWaiting: true));
        }

        [Fact]
        public void SpentMineIsNeverPicked()
        {
            var spent = T(false);
            spent.Spent = true;
            Assert.Equal(-1, PorterTrapHunt.Pick(new[] { spent }, 10f, includeWaiting: true));
            Assert.Equal(1, PorterTrapHunt.Pick(new[] { spent, T(false, slime: 9f) }, 10f));
        }

        [Fact]
        public void TurretStillBeatsSettlingMine()
        {
            var mine = T(false, slime: 1f); mine.Settling = true;
            var turret = T(true, slime: 9f); turret.Settling = true;
            Assert.Equal(1, PorterTrapHunt.Pick(new[] { mine, turret }, 10f, includeWaiting: true));
        }

        [Fact] public void Empty_None() => Assert.Equal(-1, Pick());
        [Fact] public void TurretBeforeNearerMine() => Assert.Equal(1, Pick(T(false, slime: 1f), T(true, slime: 9f)));
        [Fact] public void NearestOfTwoTurrets() => Assert.Equal(1, Pick(T(true, slime: 8f), T(true, slime: 3f)));
        [Fact] public void NearestOfTwoMines() => Assert.Equal(0, Pick(T(false, slime: 2f), T(false, slime: 3f)));
        [Fact] public void ReachLimit()
        {
            Assert.Equal(-1, Pick(T(true, pile: 10.1f)));
            Assert.Equal(0, Pick(T(true, pile: 10f)));
        }
        [Fact] public void GivenUpAndGoneSkipped() => Assert.Equal(2, Pick(T(true, given: true), T(true, gone: true), T(false)));

        [Fact]
        public void NoGiveUpWhileProgressing()
        {
            var a = new TrapApproach();
            a.Start(0f, 60f);
            for (int t = 10; t <= 60; t += 10) { a.Tick(t, 60f - t / 10f * 1.2f, false); Assert.False(a.Stalled(t)); }
        }

        [Fact]
        public void GiveUpFifteenSecondsAfterLastGain()
        {
            var a = new TrapApproach();
            a.Start(0f, 20f);
            a.Tick(5f, 18f, false);
            a.Tick(14.9f, 18f, false);
            Assert.False(a.Stalled(19.9f));
            Assert.True(a.Stalled(20f));
        }

        [Fact]
        public void PausedTimeDoesNotCount()
        {
            var a = new TrapApproach();
            a.Start(0f, 20f);
            a.Tick(5f, 20f, true);
            a.Tick(30f, 20f, true);
            Assert.False(a.Stalled(30f));
            a.Tick(30f, 20f, false);
            Assert.False(a.Stalled(39.9f)); // 5 s before the pause, 10 s after
            Assert.True(a.Stalled(40f));
        }

        [Fact]
        public void GiveUpRetriesAfterTwentyFiveSeconds()
        {
            var g = new TrapGiveUps();
            g.Note(7, 10f, false);
            Assert.True(g.Blocks(7, 34.9f, false));
            Assert.False(g.Blocks(7, 35f, false));
            Assert.False(g.Blocks(7, 36f, false)); // expired for good
            Assert.False(g.Blocks(8, 11f, false));
        }

        [Fact]
        public void GiveUpEndsWhenTurretBecomesHeld()
        {
            var g = new TrapGiveUps();
            g.Note(7, 10f, false);
            Assert.True(g.Blocks(7, 12f, false));
            Assert.False(g.Blocks(7, 13f, true));
            g.Note(7, 20f, true);
            Assert.True(g.Blocks(7, 21f, true)); // it was held already: wait the full time
            g.Reset();
            Assert.False(g.Blocks(7, 21f, true));
        }

        [Fact]
        public void Lines()
        {
            Assert.Equal("goes to eat a trap (Turret), 4.5 m away.", PorterTrapHunt.GoLine("Turret", 4.5f));
            Assert.Equal("gave up on a trap (Landmine): no progress for 15 s, 12.0 m away; carries on with the items, tries again in 25 s or when it is held.", PorterTrapHunt.GiveUpLine("Landmine", 12f));
            Assert.Equal("turret fire cleared for 2 deferred item(s).", PorterTrapHunt.FreedLine(2));
        }
    
        [Fact]
        public void TwoTurrets_HeldFirst_ThenClearApproach_ThenNearest()
        {
            var near = T(true, slime: 3f); near.ApproachClear = true;
            var heldFar = T(true, slime: 9f); heldFar.Held = true; heldFar.ApproachClear = true;
            Assert.Equal(1, Pick(near, heldFar));
            var crossed = T(true, slime: 2f); crossed.ApproachClear = false;
            var clearFar = T(true, slime: 8f); clearFar.ApproachClear = true;
            Assert.Equal(1, Pick(crossed, clearFar));
            var a = T(true, slime: 6f); a.ApproachClear = true;
            var b = T(true, slime: 4f); b.ApproachClear = true;
            Assert.Equal(1, Pick(a, b));
        }
    }
}
