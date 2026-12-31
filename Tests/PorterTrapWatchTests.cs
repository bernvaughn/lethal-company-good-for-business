using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterTrapWatchTests
    {
        private static TrapSighting S(int id = 1, float y = 0f, bool grounded = true, bool listed = true, bool spawned = true, float pile = 3f, float slime = 6f) =>
            new TrapSighting { Id = id, IsTurret = true, Listed = listed, Spawned = spawned, Grounded = grounded, X = 5f, Y = y, Z = 5f, PileMeters = pile, SlimeMeters = slime };

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void DeliveredTurretApproachStartsOnTheFirstClearSettledTick(bool alreadyOutside)
        {
            var watch = new TrapWatch();
            if (!alreadyOutside) watch.Update(0f, new[] { S(y: 4f, grounded: false) });
            watch.Update(1f, new[] { S() });
            Assert.False(PorterTurretWait.CanApproach(watch.Settled(1, 1.9f), false, true));
            Assert.True(PorterTurretWait.CanApproach(watch.Settled(1, 2f), false, true));
        }

        [Fact]
        public void SpentMineHasAReason()
        {
            var w = new TrapWatch();
            var s = S(); s.IsTurret = false; s.Spent = true;
            w.Update(0f, new[] { s });
            Assert.Equal("already went off", w.WhyNot(s, true, false, 5f, 10f));
        }

        [Fact]
        public void SeenOnce()
        {
            var w = new TrapWatch();
            Assert.Single(w.Update(0f, new[] { S() }));
            Assert.Empty(w.Update(1f, new[] { S() }));
            w.Reset();
            Assert.Single(w.Update(2f, new[] { S() }));
        }

        [Fact]
        public void SettledNeedsOneSecondStillAndGround()
        {
            var w = new TrapWatch();
            w.Update(0f, new[] { S() });
            Assert.False(w.Settled(1, 0.9f));
            Assert.True(w.Settled(1, 1f));
            w.Update(1f, new[] { S(y: -0.5f) });
            Assert.False(w.Settled(1, 1.5f));
            Assert.True(w.Settled(1, 2f));
        }

        [Fact]
        public void NotGroundedSettlesOnlyAfterLongStill()
        {
            var w = new TrapWatch();
            w.Update(0f, new[] { S(grounded: false) });
            Assert.False(w.Settled(1, 3.9f));
            Assert.True(w.Settled(1, 4f));
        }

        [Fact]
        public void WhyNotReasons()
        {
            var w = new TrapWatch();
            w.Update(0f, new[] { S(), S(2, listed: false), S(3, spawned: false), S(4, pile: 12f) });
            Assert.Equal("not too big", w.WhyNot(S(), false, false, 5f, 10f));
            Assert.Equal("not listed yet", w.WhyNot(S(2, listed: false), true, false, 5f, 10f));
            Assert.Equal("not spawned", w.WhyNot(S(3, spawned: false), true, false, 5f, 10f));
            Assert.Equal("given up", w.WhyNot(S(), true, true, 5f, 10f));
            Assert.Equal("too far from the pile (12.0 m)", w.WhyNot(S(4, pile: 12f), true, false, 5f, 10f));
            Assert.Equal("still coming out of the dropship", w.WhyNot(S(), true, false, 0.5f, 10f));
            Assert.Null(w.WhyNot(S(), true, false, 5f, 10f));
            var noPile = S(5); noPile.PileMeters = null;
            w.Update(0f, new[] { noPile });
            Assert.Null(w.WhyNot(noPile, true, false, 5f, 10f));
        }

        [Fact]
        public void WhyLoggedOncePerReason()
        {
            var w = new TrapWatch();
            Assert.True(w.ShouldLogWhy(1, "given up"));
            Assert.False(w.ShouldLogWhy(1, "given up"));
            Assert.True(w.ShouldLogWhy(1, "not spawned"));
            Assert.True(w.ShouldLogWhy(2, "given up"));
        }

        [Fact]
        public void Lines()
        {
            Assert.Equal("sees a delivered turret: no pile, 6.5 m from the slime.", TrapWatch.SeenLine("turret", null, 6.5f));
            Assert.Equal("sees a delivered turret: 3.0 m from the pile, 6.5 m from the slime.", TrapWatch.SeenLine("turret", 3f, 6.5f));
            Assert.Equal("does not go for the turret (6.0 m away): given up.", TrapWatch.WhyNotLine("turret", "given up", 6f));
        }

        [Fact]
        public void PickSkipsSettling()
        {
            var t = new TrapFacts { IsTurret = true, PileMeters = 2f, SlimeMeters = 3f, Settling = true };
            Assert.Equal(-1, PorterTrapHunt.Pick(new List<TrapFacts> { t }, PorterTrapHunt.ReachMeters));
        }

        /// <summary>The dropship opens at t = 0 and the Porter is already walking to the pile. A turret shows up late, falls for 0.5 s, then stands.</summary>
        [Theory]
        [InlineData(1f)]
        [InlineData(2f)]
        [InlineData(3f)]
        public void LateTrapIsHuntedAndEaten(float appears)
        {
            var w = new TrapWatch();
            const float dt = 0.2f, speed = 2f;
            float slimeX = 0f, pileX = 8f, trapX = 6f;
            float? huntStart = null, eatenAt = null;
            bool hunting = false;
            for (float t = 0f; t < 40f; t += dt)
            {
                if (t >= appears)
                {
                    float y = t < appears + 0.5f ? 2f - (t - appears) * 4f : 0f;
                    var s = new TrapSighting { Id = 7, IsTurret = true, Listed = true, Spawned = true, Grounded = y <= 0.01f, X = trapX, Y = y, Z = 0f, PileMeters = pileX - trapX, SlimeMeters = trapX - slimeX };
                    // The run scans once a second.
                    if ((int)(t / dt + 0.5f) % 5 == 0)
                    {
                        w.Update(t, new[] { s });
                        if (!hunting && w.WhyNot(s, true, false, t, PorterTrapHunt.ReachMeters) == null) { hunting = true; huntStart = t; }
                    }
                }
                float goal = hunting ? trapX : pileX;
                slimeX += System.Math.Sign(goal - slimeX) * System.Math.Min(speed * dt, System.Math.Abs(goal - slimeX));
                if (hunting && System.Math.Abs(slimeX - trapX) < 1f) { eatenAt = t; break; }
            }
            Assert.NotNull(huntStart);
            Assert.True(huntStart >= appears + 0.5f);
            Assert.NotNull(eatenAt);
            Assert.True(eatenAt - huntStart <= PorterTrapHunt.GiveUpSeconds);
        }
    
        [Fact]
        public void LinesNameTheSizeAndTheGrownDecision()
        {
            Assert.Equal("sees a delivered turret (too-big Porter): no pile, 7.2 m from the slime.", TrapWatch.SeenLine("turret", null, 7.2f, "too-big Porter"));
            Assert.Equal("keeps out of its range (31.0 m): live, not held.", TrapWatch.GrownDecisionLine(false, true, 31f));
            Assert.Equal("may fetch under the hold of a Distraction Slime.", TrapWatch.GrownDecisionLine(true, false, 31f));
        }
    }
}
