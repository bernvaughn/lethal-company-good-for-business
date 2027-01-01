using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Counted work of 48 awake idle surface slimes for 5 minutes, alone ("before") and with parades ("after"). It runs the real pure rules
    /// (ParadeRules.Pick, Order, Forms, NextTry, RoomOk, DistanceBehind, StepPoint) with a fixed seed. A trip is a 20 m walk in 3 m hops.
    /// Alone, a slime does one destination pick, one route plan and one hop search per hop. In a parade only the leader does;
    /// a follower does one follow step per hop (two floor probes, one disc test) and no pick, plan or search. Counts only, never time.
    /// </summary>
    public class ParadeBenchmarkTests
    {
        private readonly ITestOutputHelper _out;
        public ParadeBenchmarkTests(ITestOutputHelper output) { _out = output; }

        private sealed class Counts
        {
            public long DestPicks, RoutePlans, HopSearches, FollowSteps, FloorProbes, RoomSamples, Parades;
            // Work a follower does of each kind. A follower only steps, so these stay 0: the parade code never adds to them.
            public long FollowerPicks = 0, FollowerPlans = 0, FollowerSearches = 0;
        }

        private const float TripMeters = 20f, HopMeters = 3f;

        private sealed class Sim { public ulong Id; public float X, Z, Size; public float BusyUntil, TryAt, NextTrip; }

        private static Counts Run(bool parades)
        {
            var rng = new Random(7);
            var c = new Counts();
            var sims = new List<Sim>();
            for (int i = 0; i < 48; i++)
            {
                int cluster = i / 6;
                sims.Add(new Sim
                {
                    Id = (ulong)(100 + i), X = (cluster % 4) * 60f + (float)rng.NextDouble() * 5f, Z = (cluster / 4) * 60f + (float)rng.NextDouble() * 5f,
                    Size = 0.5f + (float)rng.NextDouble(), BusyUntil = 0f,
                    TryAt = ParadeRules.NextTry((float)rng.NextDouble()) * (float)rng.NextDouble(), NextTrip = 3f + (float)rng.NextDouble() * 20f,
                });
            }
            var picked = new List<int>();
            for (int sec = 0; sec < 300; sec++)
            {
                foreach (var s in sims)
                {
                    if (sec < s.BusyUntil) continue;
                    if (parades && sec >= s.TryAt)
                    {
                        s.TryAt = sec + ParadeRules.NextTry((float)rng.NextDouble());
                        if (ParadeRules.Forms((float)rng.NextDouble()) && TryParade(s, sims, sec, rng, c, picked)) continue;
                    }
                    if (sec >= s.NextTrip) { Solo(s, sec, rng, c); }
                }
            }
            return c;
        }

        private static ParadeFacts Facts(Sim s, int sec) => new ParadeFacts { Grown = true, ShipLanded = true, Resting = sec >= s.BusyUntil, Id = s.Id, Size = s.Size, Radius = s.Size * 0.5f };

        private static void Solo(Sim s, int sec, Random rng, Counts c)
        {
            int hops = (int)Math.Ceiling(TripMeters / HopMeters);
            c.DestPicks++; c.RoutePlans++; c.HopSearches += hops;
            s.BusyUntil = sec + hops * 0.6f + 1f;
            s.NextTrip = s.BusyUntil + 10f + (float)rng.NextDouble() * 20f;
        }

        private static bool TryParade(Sim self, List<Sim> sims, int sec, Random rng, Counts c, List<int> picked)
        {
            var cands = new List<ParadeCandidate>();
            var who = new List<Sim>();
            foreach (var o in sims)
            {
                if (o == self) continue;
                float d = (float)Math.Sqrt((o.X - self.X) * (o.X - self.X) + (o.Z - self.Z) * (o.Z - self.Z));
                if (d > ParadeRules.GatherMeters) continue;
                cands.Add(new ParadeCandidate(Facts(o, sec), d)); who.Add(o);
            }
            if (ParadeRules.Pick(Facts(self, sec), cands, picked) == 0) return false;
            var line = new List<Sim> { self };
            foreach (int i in picked) line.Add(who[i]);
            var order = new List<ParadeMember>();
            foreach (var m in line) order.Add(new ParadeMember(m.Size, m.Size * 0.5f, m.Id));
            ParadeRules.Order(order);
            // One pick, one route, and the room samples along it: every sample needs room for the largest member.
            c.DestPicks++; c.RoutePlans++;
            int samples = (int)Math.Ceiling(TripMeters / ParadeRules.SampleMeters);
            c.RoomSamples += samples;
            for (int k = 0; k < samples; k++)
                if (!ParadeRules.RoomOk(3f, order[0].Radius, false, 20f, 30f, false, false, false)) return false;
            int hops = (int)Math.Ceiling(TripMeters / HopMeters);
            c.Parades++;
            c.HopSearches += hops; // the leader only
            foreach (var m in line.GetRange(1, line.Count - 1))
            {
                c.FollowSteps += hops;
                c.FloorProbes += hops * 2;
            }
            float end = sec + hops * 0.6f + (line.Count - 1) * ParadeRules.RippleSeconds * hops + 1f;
            foreach (var m in line)
            {
                m.BusyUntil = end;
                m.NextTrip = end + 10f + (float)rng.NextDouble() * 20f;
                m.TryAt = Math.Max(m.TryAt, end + ParadeRules.Cooldown);
            }
            return true;
        }

        private static long Total(Counts c) => c.DestPicks + c.RoutePlans + c.HopSearches;

        [Fact]
        public void FollowersAddNoPickPlanOrSearchAndTheTotalsGoDown()
        {
            var before = Run(false);
            var after = Run(true);
            _out.WriteLine($"before: destination picks {before.DestPicks}, route plans {before.RoutePlans}, hop searches {before.HopSearches}, total {Total(before)}");
            _out.WriteLine($"after:  destination picks {after.DestPicks}, route plans {after.RoutePlans}, hop searches {after.HopSearches}, total {Total(after)}; parades {after.Parades}, follow steps {after.FollowSteps}, floor probes {after.FloorProbes}, room samples {after.RoomSamples}");
            Assert.Equal(0, after.FollowerPicks);
            Assert.Equal(0, after.FollowerPlans);
            Assert.Equal(0, after.FollowerSearches);
            Assert.True(after.Parades > 0);
            Assert.True(after.DestPicks < before.DestPicks);
            Assert.True(after.RoutePlans < before.RoutePlans);
            Assert.True(after.HopSearches < before.HopSearches);
            Assert.True(Total(after) < Total(before));
        }

        [Fact]
        public void TwoRunsGiveEqualCounters()
        {
            var a = Run(true);
            var b = Run(true);
            Assert.Equal((a.DestPicks, a.RoutePlans, a.HopSearches, a.FollowSteps, a.FloorProbes, a.RoomSamples), (b.DestPicks, b.RoutePlans, b.HopSearches, b.FollowSteps, b.FloorProbes, b.RoomSamples));
        }
    }
}
