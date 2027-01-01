using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The invite of a napping host: who may be invited, what still refuses, and the queue that spreads the work.</summary>
    public class StackInviteTests
    {
        private static StackFacts Ship(ulong id, float size) => new StackFacts
        {
            Grown = true, InRoom = true, Resting = true, ShipLanded = false, Size = size, Id = id, CooldownOver = true,
        };

        private static StackFacts Ground(ulong id, float size) => new StackFacts
        {
            Grown = true, ShipLanded = true, Resting = true, Size = size, Id = id, CooldownOver = true,
        };

        private static StackRules.InviteRefusal Check(StackFacts host, StackFacts guest, StackPlace place = StackPlace.Ship, int riders = 0, float d = 1f, bool otherFloor = false) =>
            StackRules.InviteCheck(host, riders, guest, d, otherFloor, place);

        [Fact]
        public void A_resting_smaller_neighbour_in_reach_may_be_invited()
        {
            Assert.Equal(StackRules.InviteRefusal.None, Check(Ship(1, 1f), Ship(2, 0.9f)));
            Assert.Equal(StackRules.InviteRefusal.None, Check(Ground(1, 1f), Ground(2, 0.9f), StackPlace.Surface));
        }

        [Fact]
        public void A_napping_guest_counts_as_idle()
        {
            // The host fills Resting for a napping slime, so a napper looks the same as a resting one.
            var guest = Ship(2, 0.9f);
            guest.Resting = true;
            Assert.True(StackRules.MayBeInvited(guest, StackPlace.Ship));
        }

        public static IEnumerable<object[]> Busy()
        {
            yield return new object[] { "job or trip", (Func<StackFacts, StackFacts>)(f => { f.HasJob = true; return f; }) };
            yield return new object[] { "super jump", (Func<StackFacts, StackFacts>)(f => { f.SuperJump = true; return f; }) };
            yield return new object[] { "launch or ejection", (Func<StackFacts, StackFacts>)(f => { f.Launching = true; return f; }) };
            yield return new object[] { "floating", (Func<StackFacts, StackFacts>)(f => { f.Floating = true; return f; }) };
            yield return new object[] { "in the chain", (Func<StackFacts, StackFacts>)(f => { f.InChain = true; return f; }) };
            yield return new object[] { "held", (Func<StackFacts, StackFacts>)(f => { f.Held = true; return f; }) };
            yield return new object[] { "fleeing", (Func<StackFacts, StackFacts>)(f => { f.Fleeing = true; return f; }) };
            yield return new object[] { "scared", (Func<StackFacts, StackFacts>)(f => { f.Scared = true; return f; }) };
            yield return new object[] { "hurt", (Func<StackFacts, StackFacts>)(f => { f.HurtRecent = true; return f; }) };
            yield return new object[] { "dancing", (Func<StackFacts, StackFacts>)(f => { f.Dancing = true; return f; }) };
            yield return new object[] { "already riding", (Func<StackFacts, StackFacts>)(f => { f.Riding = true; return f; }) };
            yield return new object[] { "has riders", (Func<StackFacts, StackFacts>)(f => { f.HasRiders = true; return f; }) };
            yield return new object[] { "cooldown", (Func<StackFacts, StackFacts>)(f => { f.CooldownOver = false; return f; }) };
            yield return new object[] { "hopping", (Func<StackFacts, StackFacts>)(f => { f.Hopping = true; return f; }) };
            yield return new object[] { "fed", (Func<StackFacts, StackFacts>)(f => { f.Fed = true; return f; }) };
            yield return new object[] { "moving", (Func<StackFacts, StackFacts>)(f => { f.Resting = false; return f; }) };
            yield return new object[] { "monster near", (Func<StackFacts, StackFacts>)(f => { f.MonsterNear = true; return f; }) };
            yield return new object[] { "too big", (Func<StackFacts, StackFacts>)(f => { f.TooBig = true; return f; }) };
        }

        [Theory]
        [MemberData(nameof(Busy))]
        public void A_busy_guest_is_never_invited(string why, Func<StackFacts, StackFacts> busy)
        {
            Assert.False(StackRules.MayBeInvited(busy(Ship(2, 0.9f)), StackPlace.Ship), why + " on the ship");
            var ground = busy(Ground(2, 0.9f));
            if (why == "too big") ground.TooBig = true;
            Assert.False(StackRules.MayBeInvited(ground, StackPlace.Surface), why + " on the surface");
            Assert.Equal(StackRules.InviteRefusal.Busy, Check(Ship(1, 1f), busy(Ship(2, 0.9f))));
        }

        [Fact]
        public void Size_order_still_decides_who_may_sit_on_whom()
        {
            Assert.Equal(StackRules.InviteRefusal.Larger, Check(Ship(1, 0.8f), Ship(2, 0.9f)));
            Assert.Equal(StackRules.InviteRefusal.Larger, Check(Ship(5, 0.9f), Ship(2, 0.9f))); // equal size: the lower id is the base
            Assert.Equal(StackRules.InviteRefusal.None, Check(Ship(1, 0.9f), Ship(2, 0.9f)));
        }

        [Fact]
        public void A_giant_host_on_the_surface_takes_any_size_but_a_giant_is_never_a_ship_host()
        {
            var giant = Ground(1, 0.5f); giant.TooBig = true;
            Assert.Equal(StackRules.InviteRefusal.None, Check(giant, Ground(2, 0.9f), StackPlace.Surface));
            Assert.Equal(StackRules.InviteRefusal.HostNotBase, Check(giant, Ship(2, 0.9f)));
        }

        [Fact]
        public void Rider_limits_decide()
        {
            Assert.Equal(StackRules.InviteRefusal.Full, Check(Ship(1, 1f), Ship(2, 0.9f), riders: StackRules.MaxGrownRiders));
            Assert.Equal(StackRules.InviteRefusal.None, Check(Ship(1, 1f), Ship(2, 0.9f), riders: StackRules.MaxGrownRiders - 1));
            var giant = Ground(1, 1f); giant.TooBig = true;
            Assert.Equal(StackRules.InviteRefusal.Full, Check(giant, Ground(2, 0.9f), StackPlace.Surface, riders: StackRules.MaxGiantRiders));
        }

        [Fact]
        public void Monster_near_the_host_refuses_and_a_busy_host_cannot_invite()
        {
            var host = Ship(1, 1f); host.MonsterNear = true;
            Assert.Equal(StackRules.InviteRefusal.HostNotBase, Check(host, Ship(2, 0.9f)));
            var jobHost = Ship(1, 1f); jobHost.HasJob = true;
            Assert.Equal(StackRules.InviteRefusal.HostNotBase, Check(jobHost, Ship(2, 0.9f)));
        }

        [Fact]
        public void Reach_and_floor_decide()
        {
            Assert.Equal(StackRules.InviteRefusal.Far, Check(Ship(1, 1f), Ship(2, 0.9f), d: StackRules.ShipJoinReach + 0.1f));
            Assert.Equal(StackRules.InviteRefusal.None, Check(Ship(1, 1f), Ship(2, 0.9f), d: StackRules.ShipJoinReach));
            Assert.Equal(StackRules.InviteRefusal.Far, Check(Ground(1, 1f), Ground(2, 0.9f), StackPlace.Surface, d: StackRules.JoinReach + 0.1f));
            Assert.Equal(StackRules.InviteRefusal.OtherFloor, Check(Ship(1, 1f), Ship(2, 0.9f), otherFloor: true));
        }

        [Fact]
        public void The_ceiling_still_decides_through_FitsUnder()
        {
            // The host checks the top of the stack with the guest against the measured headroom, as for any join.
            var seats = StackRules.SeatHeights(1f, new[] { new StackSlot(0.9f, 2) });
            float top = StackRules.StackTop(1f, seats, 0.9f);
            Assert.False(StackRules.FitsUnder(top, top));
            Assert.True(StackRules.FitsUnder(top + StackRules.CeilingGap, top));
        }

        /// <summary>The pick the host makes: nearest first, at most InviteTries guests, each checked by the pure rule.</summary>
        private static int Pick(StackFacts host, List<(StackFacts f, float d)> guests, out int tried)
        {
            guests.Sort((a, b) => a.d.CompareTo(b.d));
            tried = 0;
            for (int i = 0; i < guests.Count && i < StackRules.InviteTries; i++)
            {
                tried++;
                if (StackRules.InviteCheck(host, 0, guests[i].f, guests[i].d, false, StackPlace.Ship) == StackRules.InviteRefusal.None) return i;
            }
            return -1;
        }

        [Fact]
        public void The_nearest_valid_guest_is_picked_and_a_refusal_moves_on_to_the_next_up_to_the_cap()
        {
            var busy = Ship(2, 0.9f); busy.Dancing = true;
            var guests = new List<(StackFacts, float)> { (Ship(4, 0.7f), 3f), (busy, 1f), (Ship(3, 0.8f), 2f) };
            Assert.Equal(1, Pick(Ship(1, 1f), guests, out int tried)); // nearest (dancing) refused, next (id 3) taken
            Assert.Equal(2, tried);
            Assert.Equal(3u, guests[1].Item1.Id);

            var b2 = Ship(2, 0.9f); b2.Held = true; var b3 = Ship(3, 0.9f); b3.Scared = true; var b4 = Ship(4, 0.9f); b4.HasJob = true;
            var many = new List<(StackFacts, float)> { (b2, 1f), (b3, 2f), (b4, 3f), (Ship(5, 0.5f), 3.5f) };
            Assert.Equal(-1, Pick(Ship(1, 1f), many, out tried)); // the fourth is never tried
            Assert.Equal(StackRules.InviteTries, tried);
        }

        [Fact]
        public void The_retry_falls_inside_fifteen_to_thirty_seconds()
        {
            Assert.Equal(15f, StackRules.NextInvite(0f));
            Assert.Equal(30f, StackRules.NextInvite(1f));
            Assert.Equal(15f, StackRules.NextInvite(-5f));
            Assert.Equal(30f, StackRules.NextInvite(5f));
        }

        [Fact]
        public void The_queue_takes_at_most_the_cap_per_frame_oldest_first()
        {
            var q = new StackInviteQueue();
            for (ulong id = 1; id <= 10; id++) q.Enroll(id, 100f - id); // id 10 is the oldest
            var taken = new List<ulong>();
            q.TakeDue(100f, StackRules.InvitesPerFrame, taken);
            Assert.Equal(new ulong[] { 10, 9 }, taken);
            Assert.Equal(10, q.Count); // a host taken stays until the caller requeues it
        }

        [Fact]
        public void A_host_not_yet_due_is_not_taken_and_a_requeued_host_waits_fifteen_to_thirty_seconds()
        {
            var q = new StackInviteQueue();
            q.Enroll(1, 0f);
            var taken = new List<ulong>();
            q.TakeDue(0f, 2, taken);
            Assert.Single(taken);
            q.Requeue(1, 0f, 0.5f);
            q.TakeDue(14.9f, 2, taken);
            Assert.Empty(taken);
            q.TakeDue(30f, 2, taken);
            Assert.Single(taken);
            q.Remove(1);
            Assert.Equal(0, q.Count);
        }

        [Fact]
        public void No_host_starves_and_the_work_per_frame_never_exceeds_the_cap()
        {
            var q = new StackInviteQueue();
            var rng = new Random(3);
            const int hosts = 40;
            for (ulong id = 1; id <= hosts; id++) q.Enroll(id, 0f);
            var served = new int[hosts + 1];
            var taken = new List<ulong>();
            int peak = 0;
            for (int frame = 0; frame < 60 * 60; frame++) // one modelled minute at 60 frames a second
            {
                float now = frame / 60f;
                q.TakeDue(now, StackRules.InvitesPerFrame, taken);
                peak = Math.Max(peak, taken.Count);
                foreach (var id in taken) { served[id]++; q.Requeue(id, now, (float)rng.NextDouble()); }
            }
            Assert.True(peak <= StackRules.InvitesPerFrame, "peak " + peak);
            for (int id = 1; id <= hosts; id++) Assert.InRange(served[id], 2, 5); // first try at once, then every 15 to 30 s
        }

        [Fact]
        public void The_refusal_line_counts_invites()
        {
            Assert.Equal("Ship stack refused (NoBase): 3 so far, NoBase 3; invites sent 9, accepted 3, refused Busy 4.",
                StackRules.RefusalLine(StackRules.ShipJoinRefusal.NoBase, 3, "NoBase 3", "", StackRules.InviteText(9, 3, "Busy 4")));
            Assert.Equal("invites sent 0, accepted 0, refused none", StackRules.InviteText(0, 0, ""));
        }
    }
}
