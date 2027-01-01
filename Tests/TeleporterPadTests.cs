using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TeleporterPadTests
    {
        private static PadFacts Ok() => new PadFacts { Spawned = true, Alive = true, InFacility = true };

        [Fact] public void A_grown_slime_in_the_facility_may_go() => Assert.True(PadRules.CanGo(Ok(), out _));

        [Fact]
        public void Each_state_that_must_not_go_is_refused_with_a_reason()
        {
            void Refused(System.Action<PadFacts[]> set)
            {
                var f = new[] { Ok() };
                set(f);
                Assert.False(PadRules.CanGo(f[0], out var why));
                Assert.NotEqual("", why);
            }
            Refused(f => f[0].TooBig = true);
            Refused(f => f[0].Spawned = false);
            Refused(f => f[0].Alive = false);
            Refused(f => f[0].Captured = true);
            Refused(f => f[0].Held = true);
            Refused(f => f[0].InFacility = false);
            Refused(f => f[0].SeatedRider = true);
            Refused(f => f[0].Launching = true);
            Refused(f => f[0].Floating = true);
        }

        [Fact]
        public void A_too_big_slime_is_always_refused_and_a_stack_base_is_not()
        {
            var big = Ok();
            big.TooBig = true;
            Assert.False(PadRules.CanGo(big, out var why));
            Assert.Equal("too big", why);
            // A base with riders has no flag of its own: the riders hop off before the move.
            Assert.True(PadRules.CanGo(Ok(), out _));
        }

        [Fact]
        public void The_first_call_goes_even_when_the_trap_already_moved_the_slime_to_the_spot()
        {
            // The trap writes the position before our postfix runs: the slime already stands at the spot.
            var seen = new PadRepeat();
            Assert.False(seen.Seen(1f, 2f, 3f, 0f));
        }

        [Fact]
        public void The_second_call_with_the_same_spot_is_a_repeat_and_a_new_spot_or_a_late_call_goes()
        {
            var seen = new PadRepeat();
            Assert.False(seen.Seen(1f, 2f, 3f, 0f));
            Assert.True(seen.Seen(1f, 2f, 3f, 0.5f));
            Assert.True(seen.Seen(1.09f, 2f, 3f, 1f));
            Assert.False(seen.Seen(9f, 2f, 3f, 2f)); // a new spot
            Assert.False(seen.Seen(9f, 2f, 3f, 2f + PadRules.RepeatSeconds + 1f)); // after the expiry
        }

        [Fact]
        public void The_destination_pick_matches_the_trap()
        {
            Assert.Equal(10f, PadDestination.Radius);
            Assert.Equal(-1, PadDestination.NodeIndex(0, 0.5));
            Assert.Equal(0, PadDestination.NodeIndex(5, 0.0));
            Assert.Equal(4, PadDestination.NodeIndex(5, 0.999999));
            Assert.Equal(4, PadDestination.NodeIndex(5, 1.0));
            for (int n = 1; n < 40; n++)
                for (double r = 0; r < 1; r += 0.07)
                    Assert.InRange(PadDestination.NodeIndex(n, r), 0, n - 1);
        }

        [Fact]
        public void The_line_names_kind_from_and_to()
        {
            var text = PadLines.Teleported("Scout", "(1.0, 2.0, 3.0)", "(4.0, 5.0, 6.0)");
            Assert.Contains("Scout", text);
            Assert.Contains("(1.0, 2.0, 3.0)", text);
            Assert.Contains("(4.0, 5.0, 6.0)", text);
            Assert.Contains("baby", PadLines.Baby("a", "b"));
        }

        [Fact]
        public void After_the_pad_reset_the_stuck_watch_does_not_fire()
        {
            var watch = new StuckWatch();
            watch.NoteWant(0f);
            Assert.True(watch.RescueDue(StuckWatch.RescueSeconds));
            watch.Reset();
            Assert.False(watch.RescueDue(StuckWatch.RescueSeconds));
            Assert.False(watch.RescueDue(1000f));
            watch.NoteWant(500f); // the next want counts from the new place
            Assert.False(watch.RescueDue(500f + StuckWatch.RescueSeconds - 1f));
        }

        [Fact]
        public void A_scout_keeps_its_leg_and_walks_on_with_a_fresh_leg_clock()
        {
            var i = new ScoutInput
            {
                IsScout = true, Leg = ScoutLeg.ToMain, WaitSeconds = 30f, DistanceToGoal = 80f, SecondsInLeg = 0f,
                Trip = new LanternInput { GoesInside = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true, InFacility = true, NearestMonsterDistance = 100f, TurnBackDistance = 10f },
            };
            Assert.Equal(ScoutAction.GoToMain, ScoutRoute.Decide(i));
            // A leg clock that the move did not reset would read as stuck.
            i.SecondsInLeg = ScoutRoute.StuckSeconds;
            Assert.Equal(ScoutAction.TeleportToGoal, ScoutRoute.Decide(i));
        }

        [Fact]
        public void The_indoor_last_resort_is_not_due_after_the_reset()
        {
            Assert.True(IndoorLastResort.Due(IndoorLastResort.Attempts, 100f, 0f));
            // The pad reset sets failures to 0 and the last move to now.
            Assert.False(IndoorLastResort.Due(0, 100f, 100f));
            Assert.False(IndoorLastResort.Due(IndoorLastResort.Attempts, 100f, 100f));
        }
    }
}
