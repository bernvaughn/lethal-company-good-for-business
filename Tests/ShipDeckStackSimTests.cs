using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// A model of a full ship deck (about 6 by 13 m, keep-clear discs, a door lane, a 3.4 m ceiling) with the real stack rules.
    /// Time is a step count, never a clock. The model is not the real ship: it proves the rules, the play test proves the deck.
    /// </summary>
    public class ShipDeckStackSimTests
    {
        private readonly ITestOutputHelper _out;
        public ShipDeckStackSimTests(ITestOutputHelper output) { _out = output; }

        private sealed class Goo { public float X, Z, Size; public int Base = -1; public int Riders; public bool Napping; public float NapAt, TryAt; }

        private static StackFacts Facts(int i, Goo g, bool landed) => new StackFacts
        {
            Grown = true, InRoom = true, InHull = true, Aboard = true, ShipLanded = landed, Resting = true, Size = g.Size, Id = (ulong)(i + 1),
        };

        private static (int stacked, int keepClearViolations, int tooHigh) Run(bool landed, bool joinBeforeNap, bool allNapAtZero)
        {
            const int count = 24; const float headroom = 3.4f;
            var rng = new Random(5);
            var keep = new ShipStackSpot();
            foreach (var (x, z) in new[] { (-2.5f, -5f), (2.5f, -5f), (2.5f, 5f), (-2.5f, 3f) }) keep.AddStation(x, z);
            keep.SetLane(0f, 6f, 0f, 0f);
            var goos = new List<Goo>();
            for (int i = 0; i < count; i++)
            {
                float x, z; int guard = 0;
                do { x = (float)(rng.NextDouble() * 5 - 2.5); z = (float)(rng.NextDouble() * 12 - 6); } while (keep.Blocked(x, z, 0.4f) && ++guard < 100);
                goos.Add(new Goo { X = x, Z = z, Size = 1.0f - i * 0.01f, Napping = allNapAtZero, NapAt = allNapAtZero ? 0 : 20 + rng.Next(20), TryAt = 4 + rng.Next(5) });
            }
            for (int t = 0; t < 60; t++) // one modelled second per step
            {
                for (int i = 0; i < count; i++)
                {
                    var g = goos[i];
                    if (g.Base >= 0 || t < g.TryAt) continue;
                    bool napDue = t >= g.NapAt;
                    // A napping slime runs no idle tick: it may only join through the join-before-nap step.
                    if (g.Napping || napDue) { if (!joinBeforeNap || g.Riders > 0) { g.Napping = true; continue; } }
                    g.TryAt = t + 4 + rng.Next(5);
                    var cands = new List<StackCandidate>();
                    var idx = new List<int>();
                    for (int b = 0; b < count; b++)
                    {
                        var o = goos[b];
                        if (b == i || o.Base >= 0) continue;
                        float d = (float)Math.Sqrt((o.X - g.X) * (o.X - g.X) + (o.Z - g.Z) * (o.Z - g.Z));
                        if (keep.Blocked(o.X, o.Z, 0.4f) || !Fits(goos, b, g.Size, headroom)) continue;
                        cands.Add(new StackCandidate(Facts(b, o, landed), o.Riders, d)); idx.Add(b);
                    }
                    int pick = StackRules.PickBase(Facts(i, g, landed), cands, StackPlace.Ship);
                    if (pick >= 0) { g.Base = idx[pick]; goos[g.Base].Riders++; g.Napping = goos[g.Base].Napping; }
                    else if (napDue) g.Napping = true;
                }
            }
            int stacked = 0, bad = 0, high = 0;
            for (int i = 0; i < count; i++)
            {
                var g = goos[i];
                if (g.Base >= 0 || g.Riders > 0) stacked++;
                if (g.Riders > 0 && keep.Blocked(g.X, g.Z, 0.4f)) bad++;
                if (g.Riders > 0 && !Fits(goos, i, 0f, headroom, true)) high++;
            }
            return (stacked, bad, high);
        }

        private static bool Fits(List<Goo> goos, int b, float newSize, float headroom, bool existingOnly = false)
        {
            var slots = new List<StackSlot>();
            for (int k = 0; k < goos.Count; k++) if (goos[k].Base == b) slots.Add(new StackSlot(goos[k].Size, (ulong)(k + 1)));
            if (!existingOnly) slots = StackRules.Insert(slots, new StackSlot(newSize, 999));
            slots.Sort((a, c) => c.Size.CompareTo(a.Size));
            float baseTop = goos[b].Size;
            var seats = StackRules.SeatHeights(baseTop, slots);
            return StackRules.FitsUnder(headroom, StackRules.StackTop(baseTop, seats, slots.Count == 0 ? baseTop : slots[slots.Count - 1].Size));
        }

        [Theory]
        [InlineData(false)] // orbit: before the first landing or between moons
        [InlineData(true)]  // landed
        public void Full_deck_mostly_stacks_in_a_minute_and_keeps_the_rules(bool landed)
        {
            var (stacked, bad, high) = Run(landed, true, false);
            _out.WriteLine($"landed {landed}: {stacked} of 24 in stacks, keep-clear violations {bad}, too high {high}");
            Assert.True(stacked > 12, "stacked " + stacked);
            Assert.Equal(0, bad);
            Assert.Equal(0, high);
        }

        [Fact]
        public void Every_slime_napping_at_second_zero_still_stacks_through_the_join_before_nap()
        {
            var (stacked, bad, high) = Run(false, true, true);
            _out.WriteLine($"all nap at 0: {stacked} of 24 in stacks");
            Assert.True(stacked > 12, "stacked " + stacked);
            Assert.Equal(0, bad);
            Assert.Equal(0, high);
        }
    }
}
