using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class StackRulesTests
    {
        private static StackFacts Idle(ulong id = 1, float size = 1f, bool giant = false) => new StackFacts
        {
            Grown = true, TooBig = giant, ShipLanded = true, Resting = true, Size = size, Id = id,
        };

        private static StackCandidate Cand(StackFacts f, int riders = 0, float d = 2f) => new StackCandidate(f, riders, d);

        [Fact] public void Idle_grown_may_ride() => Assert.True(StackRules.MayRide(Idle()));
        [Fact] public void Giant_never_rides() => Assert.False(StackRules.MayRide(Idle(giant: true)));

        [Fact] public void Baby_never_rides() { var f = Idle(); f.Grown = false; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Job_refuses() { var f = Idle(); f.HasJob = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Monster_refuses() { var f = Idle(); f.MonsterNear = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Facility_refuses() { var f = Idle(); f.InFacility = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Aboard_refuses() { var f = Idle(); f.Aboard = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Hull_refuses() { var f = Idle(); f.InHull = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Ship_not_landed_refuses() { var f = Idle(); f.ShipLanded = false; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Recall_refuses() { var f = Idle(); f.Recall = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Walking_refuses() { var f = Idle(); f.Resting = false; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Hopping_refuses() { var f = Idle(); f.Hopping = true; Assert.False(StackRules.MayRide(f)); }
        [Fact] public void Floating_chain_launch_held_refuse()
        {
            var a = Idle(); a.Floating = true; Assert.False(StackRules.MayRide(a));
            var b = Idle(); b.InChain = true; Assert.False(StackRules.MayRide(b));
            var c = Idle(); c.Launching = true; Assert.False(StackRules.MayRide(c));
            var d = Idle(); d.Held = true; Assert.False(StackRules.MayRide(d));
        }
        [Fact] public void Scared_hurt_fed_refuse()
        {
            var a = Idle(); a.Scared = true; Assert.False(StackRules.MayRide(a));
            var b = Idle(); b.HurtRecent = true; Assert.False(StackRules.MayRide(b));
            var c = Idle(); c.Fed = true; Assert.False(StackRules.MayRide(c));
        }

        [Fact] public void Grown_base_takes_up_to_its_cap() { Assert.True(StackRules.MayBeBase(Idle(), 4)); Assert.False(StackRules.MayBeBase(Idle(), StackRules.MaxGrownRiders)); Assert.Equal(5, StackRules.MaxGrownRiders); }
        [Fact] public void Giant_base_takes_up_to_its_cap() { Assert.True(StackRules.MayBeBase(Idle(giant: true), 7)); Assert.False(StackRules.MayBeBase(Idle(giant: true), StackRules.MaxGiantRiders)); Assert.Equal(8, StackRules.MaxGiantRiders); Assert.Equal(9, StackRules.MaxStack); }
        [Fact] public void Giant_at_the_deck_or_in_the_hull_is_no_base()
        {
            var a = Idle(giant: true); a.Aboard = true; Assert.False(StackRules.MayBeBase(a, 0));
            var b = Idle(giant: true); b.InHull = true; Assert.False(StackRules.MayBeBase(b, 0));
        }
        [Fact] public void Busy_giant_is_no_base() { var g = Idle(giant: true); g.Hopping = true; Assert.False(StackRules.MayBeBase(g, 0)); }

        [Fact]
        public void Picks_a_larger_base_in_reach()
        {
            var self = Idle(1, 1f);
            var list = new List<StackCandidate> { Cand(Idle(2, 0.5f)), Cand(Idle(3, 2f)) };
            Assert.Equal(1, StackRules.PickBase(self, list));
        }

        [Fact] public void No_base_when_all_smaller() => Assert.Equal(-1, StackRules.PickBase(Idle(1, 2f), new List<StackCandidate> { Cand(Idle(2, 1f)) }));
        [Fact] public void No_base_out_of_reach() => Assert.Equal(-1, StackRules.PickBase(Idle(1, 1f), new List<StackCandidate> { Cand(Idle(2, 2f), 0, 9f) }));
        [Fact] public void No_base_when_full() => Assert.Equal(-1, StackRules.PickBase(Idle(1, 1f), new List<StackCandidate> { Cand(Idle(2, 2f), StackRules.MaxGrownRiders) }));
        [Fact] public void Equal_size_lower_id_is_base()
        {
            Assert.Equal(0, StackRules.PickBase(Idle(5, 1f), new List<StackCandidate> { Cand(Idle(2, 1f)) }));
            Assert.Equal(-1, StackRules.PickBase(Idle(2, 1f), new List<StackCandidate> { Cand(Idle(5, 1f)) }));
        }
        [Fact] public void Giant_wins_over_a_larger_grown_base()
        {
            var list = new List<StackCandidate> { Cand(Idle(2, 3f)), Cand(Idle(3, 8f, true)) };
            Assert.Equal(1, StackRules.PickBase(Idle(1, 1f), list));
        }
        [Fact] public void Giant_smaller_than_nothing_is_still_a_base() =>
            Assert.Equal(0, StackRules.PickBase(Idle(1, 3f), new List<StackCandidate> { Cand(Idle(2, 2f, true)) }));
        [Fact] public void Refused_slime_finds_no_base()
        {
            var self = Idle(1, 1f); self.HasJob = true;
            Assert.Equal(-1, StackRules.PickBase(self, new List<StackCandidate> { Cand(Idle(2, 2f)) }));
        }
        [Fact] public void Prefers_the_stack_with_riders()
        {
            var list = new List<StackCandidate> { Cand(Idle(2, 2f), 0, 1f), Cand(Idle(3, 2f), 1, 4f) };
            Assert.Equal(1, StackRules.PickBase(Idle(1, 1f), list));
        }

        [Theory]
        [InlineData(3f, 0)] [InlineData(2f, 1)] [InlineData(1.5f, 2)] [InlineData(1f, 3)] [InlineData(0.5f, 3)] [InlineData(0.1f, 3)]
        public void Newcomer_goes_in_by_size(float size, int expected)
        {
            var riders = new List<StackSlot> { new StackSlot(2.5f, 1), new StackSlot(1.8f, 2), new StackSlot(1.2f, 3) };
            int at = StackRules.SeatFor(size, 9, riders);
            Assert.True(at >= 0 && at <= 3);
            if (size == 3f) Assert.Equal(0, at);
            if (size == 2f) Assert.Equal(1, at);
            if (size == 1.5f) Assert.Equal(2, at);
            if (size == 1f || size == 0.5f || size == 0.1f) Assert.Equal(3, at);
            Assert.Equal(expected, at == 3 ? 3 : at);
        }

        [Fact]
        public void Insert_keeps_largest_first()
        {
            var riders = new List<StackSlot> { new StackSlot(2f, 1), new StackSlot(1f, 2) };
            var r = StackRules.Insert(riders, new StackSlot(1.5f, 3));
            Assert.Equal(new[] { 1UL, 3UL, 2UL }, new[] { r[0].Id, r[1].Id, r[2].Id });
        }

        private static StackLeave Break(StackFacts rider, StackFacts? b = null, bool gone = false, bool moved = false)
            => StackRules.BreakReason(rider, b ?? Idle(9, 3f), gone, moved);

        [Fact] public void Stable_stack_holds() => Assert.Equal(StackLeave.None, Break(Idle()));
        [Fact] public void Held_breaks() { var f = Idle(); f.Held = true; Assert.Equal(StackLeave.Held, Break(f)); }
        [Fact] public void Recall_breaks() { var f = Idle(); f.Recall = true; Assert.Equal(StackLeave.Recall, Break(f)); }
        [Fact] public void Takeoff_breaks() { var f = Idle(); f.ShipLanded = false; Assert.Equal(StackLeave.ShipTakeoff, Break(f)); }
        [Fact] public void Scared_breaks() { var f = Idle(); f.Scared = true; Assert.Equal(StackLeave.Scared, Break(f)); }
        [Fact] public void Hurt_breaks() { var f = Idle(); f.HurtRecent = true; Assert.Equal(StackLeave.Hurt, Break(f)); }
        [Fact] public void Fed_breaks() { var f = Idle(); f.Fed = true; Assert.Equal(StackLeave.Fed, Break(f)); }
        [Fact] public void Monster_breaks() { var f = Idle(); f.MonsterNear = true; Assert.Equal(StackLeave.Monster, Break(f)); }
        [Fact] public void Job_breaks() { var f = Idle(); f.HasJob = true; Assert.Equal(StackLeave.Job, Break(f)); }
        [Fact] public void Bad_place_breaks()
        {
            var a = Idle(); a.Aboard = true; Assert.Equal(StackLeave.BadPlace, Break(a));
            var b = Idle(); b.InHull = true; Assert.Equal(StackLeave.BadPlace, Break(b));
            var c = Idle(); c.InFacility = true; Assert.Equal(StackLeave.BadPlace, Break(c));
        }
        [Fact] public void Base_gone_breaks() => Assert.Equal(StackLeave.BaseLeft, Break(Idle(), gone: true));
        [Fact] public void Base_dead_breaks() { var b = Idle(9, 3f); b.Dead = true; Assert.Equal(StackLeave.BaseDied, Break(Idle(), b)); }
        [Fact] public void Base_job_breaks() { var b = Idle(9, 3f); b.HasJob = true; Assert.Equal(StackLeave.BaseJob, Break(Idle(), b)); }
        [Fact] public void Base_moved_breaks() => Assert.Equal(StackLeave.BaseMoved, Break(Idle(), moved: true));
        [Fact] public void Base_hopping_breaks() { var b = Idle(9, 3f); b.Hopping = true; Assert.Equal(StackLeave.BaseMoved, Break(Idle(), b)); }
        [Fact] public void Base_launch_chain_float_break()
        {
            var a = Idle(9, 3f); a.Launching = true; Assert.Equal(StackLeave.BaseMoved, Break(Idle(), a));
            var b = Idle(9, 3f); b.InChain = true; Assert.Equal(StackLeave.BaseMoved, Break(Idle(), b));
            var c = Idle(9, 3f); c.Floating = true; Assert.Equal(StackLeave.BaseMoved, Break(Idle(), c));
        }
        [Fact]
        public void Busy_giant_says_giant_busy()
        {
            var a = Idle(9, 8f, true); a.Hopping = true; Assert.Equal(StackLeave.GiantBusy, Break(Idle(), a));
            var b = Idle(9, 8f, true); b.Launching = true; Assert.Equal(StackLeave.GiantBusy, Break(Idle(), b));
            var c = Idle(9, 8f, true); c.Scared = true; Assert.Equal(StackLeave.GiantBusy, Break(Idle(), c));
            var d = Idle(9, 8f, true); d.Floating = true; Assert.Equal(StackLeave.GiantBusy, Break(Idle(), d));
            var e = Idle(9, 8f, true); e.InChain = true; Assert.Equal(StackLeave.GiantBusy, Break(Idle(), e));
        }
        [Fact] public void Base_recall_breaks() { var b = Idle(9, 3f); b.Recall = true; Assert.Equal(StackLeave.BaseMoved, Break(Idle(), b)); }

        [Fact]
        public void Rebase_when_a_larger_lone_slime_is_near()
        {
            var b = Idle(2, 1f);
            Assert.True(StackRules.Rebase(b, 1, new List<StackCandidate> { Cand(Idle(3, 2f)) }));
            Assert.False(StackRules.Rebase(b, 0, new List<StackCandidate> { Cand(Idle(3, 2f)) }));
            Assert.False(StackRules.Rebase(b, 1, new List<StackCandidate> { Cand(Idle(3, 0.5f)) }));
            Assert.False(StackRules.Rebase(b, 1, new List<StackCandidate> { Cand(Idle(3, 2f), 1) }));
            Assert.False(StackRules.Rebase(b, StackRules.MaxGrownRiders, new List<StackCandidate> { Cand(Idle(3, 2f)) }));
            Assert.False(StackRules.Rebase(Idle(2, 8f, true), 1, new List<StackCandidate> { Cand(Idle(3, 9f)) }));
        }

        [Fact]
        public void Hop_interval_stays_in_six_to_fifteen()
        {
            Assert.Equal(6f, StackRules.NextHop(0f));
            Assert.Equal(15f, StackRules.NextHop(1f));
            Assert.Equal(6f, StackRules.NextHop(-3f));
            Assert.Equal(15f, StackRules.NextHop(7f));
        }

        [Fact]
        public void Arcs_are_zero_outside_and_rise_inside()
        {
            Assert.Equal(0f, StackRules.HopOffset(0f));
            Assert.Equal(0f, StackRules.HopOffset(StackRules.HopSeconds));
            Assert.True(StackRules.HopOffset(StackRules.HopSeconds / 2f) > 0.3f);
            Assert.Equal(0f, StackRules.JoinArc(StackRules.JoinSeconds + 1f));
            Assert.True(StackRules.JoinArc(StackRules.JoinSeconds / 2f) > 0.5f);
        }

        [Fact]
        public void Sway_is_small_and_the_bottom_does_not_sway()
        {
            Assert.Equal(0f, StackRules.Sway(0, 3f, 4));
            for (float t = 0; t < 20f; t += 0.3f) Assert.True(System.Math.Abs(StackRules.Sway(3, t, 7)) <= StackRules.SwayMeters + 1e-5f);
        }

        [Fact] public void Retry_and_lease_bounds() { Assert.Equal(4f, StackRules.NextTry(0f)); Assert.Equal(8f, StackRules.NextTry(1f)); Assert.Equal(45f, StackRules.Lease(0f)); Assert.Equal(90f, StackRules.Lease(1f)); }

        [Fact]
        public void LeaseLeaveNeedsATakenJob()
        {
            Assert.False(StackRules.LeaseLeave(false, true));
            Assert.False(StackRules.LeaseLeave(true, false));
            Assert.True(StackRules.LeaseLeave(true, true));
        }

        [Fact]
        public void ProbeRunsOnAChangeAtMostOncePerProbeSecondsAndAtTheCeiling()
        {
            Assert.False(StackRules.ProbeDue(false, true, 500f));
            Assert.False(StackRules.ProbeDue(true, false, 100f));
            Assert.False(StackRules.ProbeDue(true, true, NapRules.ProbeSeconds - 0.1f));
            Assert.True(StackRules.ProbeDue(true, true, NapRules.ProbeSeconds));
            Assert.True(StackRules.ProbeDue(true, false, StackRules.LeaseCeiling));
        }
    
        // ---- Ship stacks ----

        private static StackFacts Room(ulong id = 1, float size = 1f)
        {
            var f = Idle(id, size); f.ShipLanded = false; f.InRoom = true; f.InHull = true; f.Aboard = true; return f; // the facts the host gives inside the ship
        }

        [Fact] public void Ship_grown_rides_in_orbit() => Assert.True(StackRules.MayRide(Room(), StackPlace.Ship));
        [Fact] public void Ship_rider_needs_the_room() { var f = Room(); f.InRoom = false; Assert.False(StackRules.MayRide(f, StackPlace.Ship)); }
        [Fact] public void Ship_too_big_never_rides_or_carries()
        {
            var f = Room(); f.TooBig = true;
            Assert.False(StackRules.MayRide(f, StackPlace.Ship));
            Assert.False(StackRules.MayBeBase(f, 0, StackPlace.Ship));
        }
        [Fact] public void Ship_ignores_landing_and_recall_for_idle() { var f = Room(); f.Recall = true; f.ShipLanded = true; Assert.True(StackRules.MayRide(f, StackPlace.Ship)); }
        [Fact] public void Surface_rules_unchanged_by_place() => Assert.False(StackRules.MayRide(Room(), StackPlace.Surface));

        [Fact]
        public void Ship_join_reach_is_shorter()
        {
            var list = new List<StackCandidate> { Cand(Room(2, 2f), 0, 5f) };
            Assert.Equal(-1, StackRules.PickBase(Room(1, 1f), list, StackPlace.Ship));
            list[0] = Cand(Room(2, 2f), 0, 3.9f);
            Assert.Equal(0, StackRules.PickBase(Room(1, 1f), list, StackPlace.Ship));
        }

        [Fact]
        public void Ship_stack_survives_takeoff_recall_and_orbit()
        {
            var r = Room(1, 1f); r.Recall = true; r.Aboard = true;
            var b = Room(2, 2f); b.Aboard = true;
            Assert.Equal(StackLeave.None, StackRules.BreakReason(r, b, false, false, StackPlace.Ship));
            Assert.Equal(StackLeave.Recall, StackRules.BreakReason(r, b, false, false, StackPlace.Surface));
        }

        [Fact]
        public void Ship_rider_leaves_for_job_monster_or_the_room()
        {
            var b = Room(2, 2f);
            var a = Room(); a.HasJob = true; Assert.Equal(StackLeave.Job, StackRules.BreakReason(a, b, false, false, StackPlace.Ship));
            var m = Room(); m.MonsterNear = true; Assert.Equal(StackLeave.Monster, StackRules.BreakReason(m, b, false, false, StackPlace.Ship));
            var o = Room(); o.InRoom = false; Assert.Equal(StackLeave.BadPlace, StackRules.BreakReason(o, b, false, false, StackPlace.Ship));
            var g = Room(); g.TooBig = true; Assert.Equal(StackLeave.Grew, StackRules.BreakReason(g, b, false, false, StackPlace.Ship));
            Assert.Equal(StackLeave.BaseMoved, StackRules.BreakReason(Room(), b, false, true, StackPlace.Ship));
        }

        [Theory]
        [InlineData(1.9f, 0)]
        [InlineData(6f, 5)]
        [InlineData(4.3f, 4)]
        [InlineData(2.1f, 1)]
        [InlineData(2.8f, 2)]
        [InlineData(3.5f, 3)]
        public void Count_follows_the_height_not_a_constant(float headroom, int expected)
        {
            // Bodies 0.8 m high: each rider adds about 0.7 m. The count is what fits, at most MaxGrownRiders.
            var slots = new List<StackSlot>();
            int fit = 0;
            for (int n = 1; n <= StackRules.MaxGrownRiders; n++)
            {
                slots.Add(new StackSlot(0.8f, (ulong)n));
                var seats = StackRules.SeatHeights(0.8f, slots);
                float top = StackRules.StackTop(0.8f, seats, 0.8f);
                if (StackRules.FitsUnder(headroom, top)) fit = n;
            }
            Assert.Equal(expected, fit);
        }

        [Theory]
        [InlineData(true, 8)]
        [InlineData(false, 5)]
        public void Open_sky_grows_to_exactly_the_safety_cap(bool giant, int cap)
        {
            var slots = new List<StackSlot>();
            int fit = 0;
            for (int n = 1; n <= 20; n++)
            {
                if (!StackRules.MayBeBase(Idle(1, 2f, giant), n - 1)) break;
                slots.Add(new StackSlot(0.8f, (ulong)n));
                var seats = StackRules.SeatHeights(2f, slots);
                if (StackRules.FitsUnder(StackRules.SurfaceHeadroom(false, 0f, 0f), StackRules.StackTop(2f, seats, 0.8f))) fit = n;
            }
            Assert.Equal(cap, fit);
            Assert.Equal(cap, StackRules.RiderCap(giant));
        }

        [Fact]
        public void A_low_surface_roof_stops_a_stack_like_a_ship_ceiling()
        {
            float head = StackRules.SurfaceHeadroom(true, 2.5f, 0f);
            Assert.Equal(2.5f, head, 3);
            var slots = new List<StackSlot> { new StackSlot(0.8f, 1), new StackSlot(0.8f, 2), new StackSlot(0.8f, 3) };
            var seats = StackRules.SeatHeights(0.8f, slots);
            Assert.False(StackRules.FitsUnder(head, StackRules.StackTop(0.8f, seats, 0.8f)));
            Assert.Equal(StackRules.OpenRoom, StackRules.SurfaceHeadroom(false, 0f, 0f));
            Assert.Equal(0f, StackRules.SurfaceHeadroom(true, -1f, 0f));
        }

        [Fact]
        public void Leave_order_is_top_first_and_landing_keeps_clear_of_players()
        {
            Assert.Equal(new[] { 4, 3, 2, 1, 0 }, StackRules.LeaveOrder(5));
            Assert.Empty(StackRules.LeaveOrder(0));
            Assert.False(StackRules.LandingClearOfPlayers(0.4f));
            Assert.True(StackRules.LandingClearOfPlayers(float.PositiveInfinity));
        }

        [Fact]
        public void Every_leave_reason_applies_to_a_capped_stack_rider()
        {
            // The reason is per rider, so it does not depend on the height of the stack.
            var rider = new StackFacts { Grown = true, ShipLanded = true, Resting = true, Size = 1f };
            var b = rider; b.TooBig = true; b.Id = 9;
            var job = rider; job.HasJob = true;
            var mon = rider; mon.MonsterNear = true;
            var rec = rider; rec.Recall = true;
            Assert.Equal(StackLeave.Job, StackRules.BreakReason(job, b, false, false));
            Assert.Equal(StackLeave.Monster, StackRules.BreakReason(mon, b, false, false));
            Assert.Equal(StackLeave.Recall, StackRules.BreakReason(rec, b, false, false));
            Assert.Equal(StackLeave.BaseMoved, StackRules.BreakReason(rider, b, false, true));
            var launch = b; launch.Launching = true;
            Assert.Equal(StackLeave.GiantBusy, StackRules.BreakReason(rider, launch, false, false));
        }

        [Fact]
        public void Hop_room_is_zero_with_no_headroom()
        {
            Assert.Equal(0f, StackRules.HopRoom(2.0f, 2.0f, 0.6f));
            Assert.Equal(0f, StackRules.HopRoom(1.5f, 2.0f, 0.6f));
            Assert.Equal(0.6f, StackRules.HopRoom(9f, 2.0f, 0.6f));
            Assert.Equal(0f, StackRules.LimitedHop(0.04f, StackRules.HopHeight));
            Assert.Equal(0.1f, StackRules.LimitedHop(0.1f, StackRules.HopHeight), 3);
        }

        [Fact]
        public void Arcs_are_limited_by_room_and_open_by_default()
        {
            float mid = StackRules.JoinSeconds / 2f;
            Assert.Equal(StackRules.JoinHeight, StackRules.JoinArc(mid), 3);
            Assert.Equal(0.2f, StackRules.JoinArc(mid, 0.2f), 3);
            Assert.Equal(0f, StackRules.HopOffset(StackRules.HopSeconds / 2f, 0.01f));
            Assert.Equal(StackRules.HopHeight, StackRules.HopOffset(StackRules.HopSeconds / 2f), 3);
        }

        [Fact]
        public void No_job_check_lease_in_orbit()
        {
            Assert.False(StackRules.ProbeDue(true, true, 999f, true));
            Assert.True(StackRules.ProbeDue(true, true, 999f, false));
        }

        [Fact] public void Stay_aboard_kinds_keep_the_ship_stack_at_landing() { Assert.False(StackRules.LeavesAtLanding(true)); Assert.True(StackRules.LeavesAtLanding(false)); }

        [Fact]
        public void Form_line_names_place_top_and_headroom()
        {
            Assert.Equal("Slime stack formed (ship): Lantern slime on a Medic slime (2 up), ship-local (1.5, 0.0, -2.0), top 2.41 m under 3.10 m.",
                StackRules.FormLine("formed", "Lantern", "Medic", 2, 1.5f, 0f, -2f, 2.41f, 3.1f));
        }

        // ---- Why no ship stack formed: the host gives InHull and Aboard true for every slime inside the ship ----

        [Fact]
        public void Host_facts_inside_the_ship_may_ride_and_carry_in_orbit()
        {
            var f = Room();
            Assert.True(f.InHull && f.Aboard && !f.ShipLanded);
            Assert.True(StackRules.MayRide(f, StackPlace.Ship));
            Assert.True(StackRules.MayBeBase(f, 0, StackPlace.Ship));
            Assert.Equal(StackLeave.None, StackRules.BreakReason(Room(2), Room(1), false, false, StackPlace.Ship));
        }

        [Fact]
        public void Host_facts_pick_a_base_on_the_ship()
        {
            var list = new List<StackCandidate> { Cand(Room(2, 1.2f), 0, 2f) };
            Assert.Equal(0, StackRules.PickBase(Room(1, 1f), list, StackPlace.Ship));
        }

        [Theory]
        [InlineData(true, true, true, false, true)]    // orbit before the first landing, between moons, landed: map ready, on a ship node
        [InlineData(false, false, false, true, true)]  // take-off or descent: no map, room bounds
        [InlineData(false, false, false, false, false)]
        [InlineData(true, true, false, false, false)]  // outer deck: on the map, not in the ship
        [InlineData(true, false, true, false, false)]  // ground node
        [InlineData(true, false, false, true, false)]  // map ready: the bounds are not read
        public void InShipRoom_uses_the_map_when_ready_else_the_bounds(bool ready, bool onNode, bool inShip, bool bounds, bool expected) =>
            Assert.Equal(expected, StackRules.InShipRoom(false, false, ready, onNode, inShip, bounds));

        [Fact]
        public void InShipRoom_refuses_giants_and_facility()
        {
            Assert.False(StackRules.InShipRoom(true, false, true, true, true, true));
            Assert.False(StackRules.InShipRoom(false, true, false, false, false, true));
        }

        [Fact]
        public void Ship_stack_does_not_break_while_the_map_is_off_but_a_join_waits()
        {
            var r = Room(2); var b = Room(1); // InRoom from the bounds
            Assert.Equal(StackLeave.None, StackRules.BreakReason(r, b, false, false, StackPlace.Ship));
            Assert.Equal(StackRules.ShipJoinRefusal.MapNotReady, StackRules.ShipRefusal(r, false));
            Assert.Equal(StackRules.ShipJoinRefusal.None, StackRules.ShipRefusal(r, true));
        }

        [Fact]
        public void Ship_refusal_names_the_first_failing_fact()
        {
            var f = Room(); f.InRoom = false; Assert.Equal(StackRules.ShipJoinRefusal.NotInRoom, StackRules.ShipRefusal(f, true));
            f = Room(); f.HasJob = true; Assert.Equal(StackRules.ShipJoinRefusal.NotIdle, StackRules.ShipRefusal(f, true));
            Assert.Equal("Job", StackRules.NotIdleTerm(f));
            f = Room(); f.Resting = false; Assert.Equal("Moving", StackRules.NotIdleTerm(f));
            Assert.Null(StackRules.NotIdleTerm(Room()));
        }

        [Fact]
        public void Refusal_line_is_exact()
        {
            Assert.Equal("Ship stack refused (TooLow: headroom 3.20 m, cast): 12 so far, TooLow 12, Blocked 7.",
                StackRules.RefusalLine(StackRules.ShipJoinRefusal.TooLow, 12, "TooLow 12, Blocked 7", "headroom 3.20 m, cast"));
            Assert.Equal("Ship stack refused (NoBase): 3 so far, NoBase 3.", StackRules.RefusalLine(StackRules.ShipJoinRefusal.NoBase, 3, "NoBase 3", ""));
        }

        [Fact]
        public void Join_before_nap_needs_room_no_riders_and_no_cooldown()
        {
            Assert.True(StackRules.JoinBeforeNap(true, false, false, true));
            Assert.False(StackRules.JoinBeforeNap(false, false, false, true));
            Assert.False(StackRules.JoinBeforeNap(true, true, false, true));
            Assert.False(StackRules.JoinBeforeNap(true, false, true, true));
            Assert.False(StackRules.JoinBeforeNap(true, false, false, false));
        }

        [Fact]
        public void A_napping_base_still_carries_on_the_ship()
        {
            var b = Room(1, 1.2f); b.Resting = true; // a napper counts as resting
            Assert.True(StackRules.MayBeBase(b, 1, StackPlace.Ship));
        }
}
}

namespace GoodForBusiness.Tests
{
    public class StackProbeJobTests
    {
        [Fact]
        public void AnOwnStackHoldIsNoReasonToRefuseAJob()
        {
            Assert.False(StackRules.JobHeld(true, true));
            Assert.True(StackRules.JobHeld(true, false));
            Assert.False(StackRules.JobHeld(false, false));
        }

        [Fact]
        public void ARiderWithAScavengerJobAvailableGetsAStartAndLeaves()
        {
            var i = new ScavengerInput { Phase = ScavPhase.Idle, ShipLanded = true, HasCandidate = true, RouteOk = true, Fleeing = StackRules.JobHeld(true, true) };
            var action = ScavengerTrip.Decide(i);
            Assert.Equal(ScavAction.GoToTarget, action);
            Assert.True(StackRules.LeaseLeave(true, action != ScavAction.Stay));
            i.Fleeing = StackRules.JobHeld(true, false);
            Assert.Equal(ScavAction.Stay, ScavengerTrip.Decide(i));
        }
    }
}
