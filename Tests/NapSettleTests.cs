using System;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    public class NapSettleTests
    {
        private readonly ITestOutputHelper _out;
        public NapSettleTests(ITestOutputHelper output) { _out = output; }

        private static NapInput Quiet() => new NapInput { GrownOrTooBig = true, Alive = true, PlanResting = false };

        [Fact]
        public void ADueIdleSlimeOnTheWaySettles()
        {
            Assert.True(NapRules.Settles(Quiet(), true));
            Assert.False(NapRules.Settles(Quiet(), false));
        }

        [Fact]
        public void AJobAHopOrARestingPlanDoesNotSettle()
        {
            var i = Quiet(); i.HasJobOrTrip = true;
            Assert.False(NapRules.Settles(i, true));
            i = Quiet(); i.HopInFlight = true;
            Assert.False(NapRules.Settles(i, true));
            i = Quiet(); i.PlanResting = true;
            Assert.False(NapRules.Settles(i, true));
        }

        [Fact]
        public void AnyOtherRefusalKeepsTheSlimeMoving()
        {
            var i = Quiet(); i.PlayerInside = true;
            Assert.False(NapRules.Settles(i, true));
            i = Quiet(); i.BadPlace = true;
            Assert.False(NapRules.Settles(i, true));
            Assert.True(NapRules.PlaceRefusal(NapRefusal.BadPlace));
            Assert.False(NapRules.PlaceRefusal(NapRefusal.Player));
        }

        [Fact]
        public void JobTermNamesTheFirstTermAndNoneWhenThereIsNone()
        {
            Assert.Equal("none", NapRules.JobTerm(false, false, false, false, false, false, false, false, false));
            Assert.Equal("on trip", NapRules.JobTerm(true, true, false, false, false, false, false, false, false));
            Assert.Equal("mode not idle", NapRules.JobTerm(false, false, false, false, false, false, false, false, true));
        }

        /// <summary>
        /// Counted model of 40 idle slimes. Each slime walks idle trips of several hops with refused hops between. At every AI interval
        /// (0.5 s) past its nap clock a slime naps only when its plan is at rest. With settle on, a due slime rests in place at once.
        /// </summary>
        private double SteadyShare(bool settle)
        {
            var rng = new Random(21);
            int n = 40, asleep = 0;
            for (int s = 0; s < n; s++)
            {
                var clock = new NapClock((ulong)(s + 1));
                float t = 0f, phaseEnd = (float)rng.NextDouble() * 4f;
                bool moving = false, napped = false, settled = false;
                while (t < 60f && !napped)
                {
                    t += 0.5f;
                    clock.NoteIdle(0f);
                    if (t >= phaseEnd)
                    {
                        // A trip of 6 to 20 s (several hops and refused hops), then a rest of 2 to 6 s.
                        moving = !moving && !settled;
                        phaseEnd = t + (moving ? 10f + (float)rng.NextDouble() * 15f : 1f + (float)rng.NextDouble() * 2f);
                    }
                    if (!clock.Due(t)) continue;
                    if (moving && settle) { settled = true; moving = false; }
                    if (!moving) napped = true;
                }
                if (napped) asleep++;
            }
            return asleep / (double)n;
        }

        [Fact]
        public void SettlingPutsMostIdleSlimesToSleepInTheSteadyState()
        {
            double on = SteadyShare(true), off = SteadyShare(false);
            _out.WriteLine($"Idle slimes asleep within 60 s: settle on {on:P0}, settle off {off:P0}.");
            Assert.True(on >= 0.7, "share with settle on: " + on);
            Assert.True(on >= off);
        }
    }
}
