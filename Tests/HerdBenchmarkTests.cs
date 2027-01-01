using System;
using System.Collections.Generic;
using System.Diagnostics;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// The frame-budget guard. It runs the real pure per-frame code of a herd for 5 minutes at 60 fps: TravelPlan with the wake wheel,
    /// HopBackoff, IdleScale, RouteFollow, PlanQueue and the pooled A* on a synthetic landed walk map, SlimeTravel.NextHopPoint3,
    /// the item snapshot rules and FrameCost. It asserts counted work only (drive calls, A* expansions, plans, scans, bytes). PlanQueue gets a modelled
    /// cost, not a clock, so the counts are identical on every run. The ms figures are printed, never asserted.
    ///
    /// The 4 ms average / 20 ms maximum budget is not guarded here. It cannot measure: Unity physics casts of the hop test, the nav mesh, Mono/Boehm GC pauses, rendering, other mods, the real
    /// scene item count, or the cost of the game's own frame. Those need a play test.
    /// </summary>
    public class HerdBenchmarkTests
    {
        private readonly ITestOutputHelper _out;
        public HerdBenchmarkTests(ITestOutputHelper output) { _out = output; }

        private sealed class Slime
        {
            public ulong Id;
            public readonly TravelPlan Plan = new TravelPlan();
            public readonly HopBackoff Backoff = new HopBackoff();
            public readonly RouteFollow Route = new RouteFollow();
            public (float x, float y, float z) Pos;
            public float HopEnds = -1f;
            public bool Riding;
            public readonly List<(float x, float y, float z)> View = new List<(float, float, float)>();
            public readonly List<(float x, float y, float z)> Corners = new List<(float, float, float)>();
        }

        /// <summary>Modelled cost of one A* expansion in ms. PlanQueue sees this, never a clock, so the counts are the same on every machine.</summary>
        private const double ModelMsPerExpansion = 0.001;

        private sealed class Result
        {
            public double AvgMs, MaxMs, DrivePerFrame, ExpandedPerFrame, ScansPerSecond, KbPerFrame;
            public int Plans, WorstDrive, WorstExpanded, WorstPlans, Deferred;
            public long TotalDrive, TotalExpanded;
        }

        private Result Run(int count, int seconds, int riding = 0)
        {
            var g = HopPlanBenchTests.SyntheticMap(out var nodes);
            var rng = new Random(5);
            var queue = new PlanQueue();
            var snapshot = new ItemSnapshotRules();
            var cost = new FrameCost();
            var slimes = new List<Slime>();
            for (int i = 0; i < count; i++)
            {
                var n = nodes[rng.Next(400)];
                var s = new Slime { Id = (ulong)(100 + i), Pos = (n.X, n.Y, n.Z) };
                s.Plan.Rest((float)rng.NextDouble() * 5f);
                s.Riding = i < riding;
                slimes.Add(s);
            }
            var stackFacts = new StackFacts { Grown = true, ShipLanded = true, Resting = true, Size = 1f };
            int frames = seconds * 60;
            const float dt = 1f / 60f;
            var ms = new double[frames];
            long drive = 0, expanded = 0; int plans = 0, worstDrive = 0, worstExpanded = 0, worstPlans = 0;
            int build = 1;
            long bytes0 = 0; int warm = 120;
            for (int f = 0; f < frames; f++)
            {
                if (f == warm) bytes0 = GC.GetAllocatedBytesForCurrentThread();
                float now = f * dt;
                long t0 = Stopwatch.GetTimestamp();
                int idleAboard = 0;
                long drive0 = drive, expanded0 = expanded; int plans0 = plans;
                foreach (var s in slimes) if (!s.Riding && s.Plan.Mode == TravelMode.Resting) idleAboard++;
                if (snapshot.Due(now)) { /* one scene scan per 2 s: modelled as a walk over a 400 item array */ double sum = 0; for (int k = 0; k < 400; k++) sum += k; if (sum < 0) throw new Exception(); }
                foreach (var s in slimes)
                {
                    // A rider runs no drive, no plan and no job search: only the wake check, on its timer.
                    if (s.Riding) { if (f % 30 == (int)(s.Id % 30) && StackRules.BreakReason(stackFacts, stackFacts, false, false) != StackLeave.None) throw new Exception(); continue; }
                    if (now < s.HopEnds) continue; // mid-hop: motion code, not the drive
                    if (s.HopEnds > 0f) { s.HopEnds = -1f; s.Plan.HopLanded((s.Pos.x, s.Pos.z), RestFor(rng, idleAboard)); }
                    if (s.Plan.Asleep(dt, s.Id, f)) continue;
                    drive++;
                    var ev = s.Plan.Tick(dt);
                    if (ev == TravelEvent.None) continue;
                    if (ev == TravelEvent.NeedDestination)
                    {
                        var goal = nodes[rng.Next(nodes.Count)];
                        s.Plan.SetGoal((goal.X, goal.Z), false);
                        s.Route.Clear();
                        continue;
                    }
                    if (s.Backoff.Waiting(now)) { s.Plan.Delay(s.Backoff.Left(now)); continue; }
                    int gi = g.NearestNode(s.Plan.Goal.x, -0.5f, s.Plan.Goal.z, 6f);
                    if (gi < 0) { s.Plan.Rest(2f); continue; }
                    var goalNode = g[gi];
                    var goal3 = (goalNode.X, goalNode.Y, goalNode.Z);
                    if (!s.Route.TryFollow(build, 3, goal3, s.Pos, s.View))
                    {
                        if (!queue.TryBegin(f, s.Id)) { s.Plan.Delay(0.03f); continue; }
                        int start = g.NearestNode(s.Pos.x, s.Pos.y, s.Pos.z, 6f);
                        var path = start < 0 ? null : g.FindPath(start, gi);
                        expanded += g.LastExpanded; plans++;
                        queue.End(f, s.Id, g.LastExpanded * ModelMsPerExpansion);
                        if (path == null) { s.Route.NoteNoRoute(build, 3, goal3, now); s.Plan.Rest(2f); continue; }
                        s.View.Clear();
                        foreach (var c in g.Corners(path)) s.View.Add(c);
                        s.Route.Set(build, 3, goal3, s.View);
                    }
                    s.Corners.Clear();
                    s.Corners.AddRange(s.View);
                    if (!SlimeTravel.NextHopPoint3(s.Pos, s.Corners, 2.5f, out var next)) { s.Plan.HopLanded((s.Pos.x, s.Pos.z), RestFor(rng, idleAboard)); continue; }
                    if (rng.NextDouble() < 0.03) { s.Backoff.Refused(now); s.Plan.HopFailed(2f); continue; } // another slime in the way
                    s.Backoff.Hopped();
                    s.Pos = next;
                    s.Plan.HopStarted();
                    s.HopEnds = now + 0.45f;
                }
                // The frame timers of the mod: a few nested timers per slime, as the game has.
                cost.Add("goo update", 0.0, false, 0.0);
                cost.EndFrame(now, f);
                worstDrive = Math.Max(worstDrive, (int)(drive - drive0));
                worstExpanded = Math.Max(worstExpanded, (int)(expanded - expanded0));
                worstPlans = Math.Max(worstPlans, plans - plans0);
                ms[f] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - bytes0;
            double sumMs = 0, max = 0;
            for (int f = warm; f < frames; f++) { sumMs += ms[f]; if (ms[f] > max) max = ms[f]; }
            return new Result
            {
                AvgMs = sumMs / (frames - warm), MaxMs = max, DrivePerFrame = drive / (double)frames,
                ExpandedPerFrame = expanded / (double)frames, ScansPerSecond = snapshot.Scans / (double)seconds,
                KbPerFrame = bytes / (double)(frames - warm) / 1024.0, Plans = plans,
                WorstDrive = worstDrive, WorstExpanded = worstExpanded, WorstPlans = worstPlans, Deferred = queue.Deferred,
                TotalDrive = drive, TotalExpanded = expanded,
            };
        }

        private static float RestFor(Random rng, int idleAboard) => (2f + (float)rng.NextDouble() * 4f) * IdleScale.RestScale(idleAboard);

        private static string Line(int n, Result r) => FormattableString.Invariant($"{n} slimes: avg {r.AvgMs:0.000} ms, max {r.MaxMs:0.00} ms (printed only), drive calls/frame {r.DrivePerFrame:0.0} (worst {r.WorstDrive}), A* expansions/frame {r.ExpandedPerFrame:0.0} (worst {r.WorstExpanded}), plans {r.Plans} (worst/frame {r.WorstPlans}), deferred {r.Deferred}, scans/s {r.ScansPerSecond:0.00}, {r.KbPerFrame:0.00} KB/frame");

        [Fact]
        public void FortyEightSlimesStayInsideTheWorkLimits()
        {
            var r = Run(48, 300);
            _out.WriteLine(Line(48, r));
            // Counted work only. Time is printed, never asserted: the 4 ms / 20 ms budget needs a play test.
            Assert.True(r.DrivePerFrame <= 10.5, "drive calls per frame " + r.DrivePerFrame);
            Assert.True(r.WorstDrive <= 40, "worst-frame drive calls " + r.WorstDrive);
            Assert.True(r.ExpandedPerFrame <= 25, "A* expansions per frame " + r.ExpandedPerFrame);
            Assert.True(r.WorstExpanded <= 3200, "worst-frame A* expansions " + r.WorstExpanded);
            Assert.True(r.Plans <= 1400, "plans " + r.Plans);
            Assert.True(r.WorstPlans <= 3, "worst-frame plans " + r.WorstPlans);
            Assert.True(r.ScansPerSecond <= 0.51, "scans per second " + r.ScansPerSecond);
            Assert.True(r.KbPerFrame < 2, "KB per frame " + r.KbPerFrame);
        }

        [Fact]
        public void TwelveSlimesStayInsideTheSmallWorkLimits()
        {
            var r = Run(12, 300);
            _out.WriteLine(Line(12, r));
            Assert.True(r.DrivePerFrame <= 4.5, "drive calls per frame " + r.DrivePerFrame);
            Assert.True(r.WorstDrive <= 14, "worst-frame drive calls " + r.WorstDrive);
            Assert.True(r.ExpandedPerFrame <= 10, "A* expansions per frame " + r.ExpandedPerFrame);
            Assert.True(r.WorstExpanded <= 3200, "worst-frame A* expansions " + r.WorstExpanded);
            Assert.True(r.WorstPlans <= 2, "worst-frame plans " + r.WorstPlans);
            Assert.True(r.KbPerFrame < 2, "KB per frame " + r.KbPerFrame);
        }

        [Fact]
        public void TwoRunsGiveEqualCounters()
        {
            var a = Run(12, 60);
            var b = Run(12, 60);
            Assert.Equal(a.TotalDrive, b.TotalDrive);
            Assert.Equal(a.TotalExpanded, b.TotalExpanded);
            Assert.Equal(a.Plans, b.Plans);
            Assert.Equal(a.Deferred, b.Deferred);
            Assert.Equal(a.WorstDrive, b.WorstDrive);
            Assert.Equal(a.WorstExpanded, b.WorstExpanded);
        }

        [Fact]
        public void HalfStackedHerdDoesNoMoreWorkThanAFreeHerd()
        {
            var free = Run(48, 300);
            var stacked = Run(48, 300, 24);
            _out.WriteLine("free:    " + Line(48, free));
            _out.WriteLine("stacked: " + Line(48, stacked) + " (24 riding)");
            // Counted work only. A rider skips the drive and the plan: it adds one wake check per 0.5 s.
            Assert.True(stacked.DrivePerFrame <= free.DrivePerFrame, "drive calls per frame " + stacked.DrivePerFrame + " vs " + free.DrivePerFrame);
            Assert.True(stacked.ExpandedPerFrame <= free.ExpandedPerFrame, "A* expansions per frame " + stacked.ExpandedPerFrame + " vs " + free.ExpandedPerFrame);
            Assert.True(stacked.Plans <= free.Plans, "plans " + stacked.Plans + " vs " + free.Plans);
        }
    
        [Fact]
        public void FullDeckShipHerdJoinsStacksAndStopsSearching()
        {
            // 48 grown slimes, a deck pool of 16 spots, a 3.4 m ceiling (two riders fit under it). Model of the destination step:
            // pool take, else join a stack (PickBase and FitsUnder), else the fallback deck search. Counted work only.
            var stacked = FullDeck(true);
            var free = FullDeck(false);
            _out.WriteLine($"full deck, stacks: joins {stacked.Joins}, formed {stacked.Formed}, headroom measures {stacked.Measures}, steady fallbacks {stacked.SteadyFallbacks}, pool takes {stacked.PoolTakes}, drive calls {stacked.Drive}");
            _out.WriteLine($"full deck, no stacks: steady fallbacks {free.SteadyFallbacks}, drive calls {free.Drive}");
            Assert.Equal(0, stacked.SteadyFallbacks);
            Assert.True(free.SteadyFallbacks > 0, "the control herd must search");
            Assert.True(stacked.Measures <= stacked.Formed, "headroom measures " + stacked.Measures + " formed " + stacked.Formed);
            Assert.True(stacked.Joins <= 32, "joins " + stacked.Joins);
            Assert.True(stacked.PoolTakes <= 16, "pool takes " + stacked.PoolTakes);
            Assert.True(stacked.Drive <= free.Drive, "drive calls " + stacked.Drive + " vs " + free.Drive);
        }

        private sealed class DeckResult { public int Joins, Formed, Measures, SteadyFallbacks, PoolTakes; public long Drive; }

        private static DeckResult FullDeck(bool stacks)
        {
            const int count = 48, spots = 16, frames = 60 * 120, steadyFrom = 60 * 20;
            const float headroom = 3.4f;
            var r = new DeckResult();
            var rng = new Random(11);
            var state = new int[count];      // 0 needs a spot, 1 holds a spot (base), 2 rides
            var riders = new int[count];
            var sizes = new float[count];
            for (int i = 0; i < count; i++) { sizes[i] = 1.0f - i * 0.004f; }
            var measured = new bool[count];
            var next = new int[count];
            for (int i = 0; i < count; i++) next[i] = i * 10; // staggered, biggest first
            int free = spots;
            for (int f = 0; f < frames; f++)
            {
                for (int i = 0; i < count; i++)
                {
                    if (state[i] == 2 || f < next[i]) continue;
                    r.Drive++;
                    if (state[i] == 1) { next[i] = f + 60 * (4 + rng.Next(4)); continue; } // a base rests in place
                    if (free > 0) { free--; state[i] = 1; r.PoolTakes++; next[i] = f + 60 * 5; continue; }
                    bool joined = false;
                    if (stacks)
                    {
                        var self = new StackFacts { Grown = true, InRoom = true, Resting = true, Size = sizes[i], Id = (ulong)(i + 1) };
                        var cands = new List<StackCandidate>();
                        var idx = new List<int>();
                        for (int b = 0; b < count; b++)
                        {
                            if (state[b] != 1 || b == i) continue;
                            if (!FitsWith(riders[b], sizes[b], sizes[i], headroom)) continue; // cached headroom: no cast
                            cands.Add(new StackCandidate(new StackFacts { Grown = true, InRoom = true, Resting = true, Size = sizes[b], Id = (ulong)(b + 1) }, riders[b], 2f));
                            idx.Add(b);
                        }
                        int pick = StackRules.PickBase(self, cands, StackPlace.Ship);
                        if (pick >= 0)
                        {
                            int b = idx[pick];
                            if (riders[b] == 0) { if (!measured[b]) { measured[b] = true; r.Measures++; } r.Formed++; }
                            riders[b]++; state[i] = 2; r.Joins++; joined = true;
                        }
                    }
                    if (!joined) { if (f >= steadyFrom) r.SteadyFallbacks++; next[i] = f + 60 * 5; }
                }
            }
            return r;
        }

        private static bool FitsWith(int riders, float baseSize, float newSize, float headroom)
        {
            var slots = new List<StackSlot>();
            for (int k = 0; k < riders; k++) slots.Add(new StackSlot(newSize, (ulong)(900 + k))); // riders are smaller than the base
            var all = StackRules.Insert(slots, new StackSlot(newSize, 999));
            var seats = StackRules.SeatHeights(baseSize, all);
            return StackRules.FitsUnder(headroom, StackRules.StackTop(baseSize, seats, all[all.Count - 1].Size));
        }
}
}
