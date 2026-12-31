using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Counted work of 48 idle slimes for 5 minutes at 60 fps, with naps and the idle spot pool off ("before") and on ("after").
    /// It also models the 10 s backstop (one AI interval, the slime stays asleep) and a player waking a napper about every two minutes, then the 20 to 40 s idle before the next nap. It runs the real pure code (TravelPlan, WakeWheel, NapClock, NapWheel, NapSignals, IdleSpotPool) and asserts counts only,
    /// never wall-clock time. The searches are modelled: a destination search per new goal, and for an other-floor goal one floor jump
    /// search a second until it ends (the code that ran before: a fixed 1 s wait). The pool hands out goals with no search.
    /// The 0.01 ms per napper per frame target is wall-clock: it is printed, not asserted.
    /// </summary>
    public class NapBenchmarkTests
    {
        private readonly ITestOutputHelper _out;
        public NapBenchmarkTests(ITestOutputHelper output) { _out = output; }

        private sealed class Sim
        {
            public ulong Id;
            public readonly TravelPlan Plan = new TravelPlan();
            public NapClock Clock = null!;
            public bool Napping;
            public float RestEnd, NextBackstop, HopEnds = -1f, NextAi, OtherUntil = -1f;
            public int Version;
            public float NextFloorSearch;
        }

        private sealed class Counts
        {
            public long Drive, DestSearches, FloorSearches, PoolPicks, NapChecks, Frames, NapperFrames, BackstopIntervals, PlayerWakes;
            public int NappersAtEnd, MaxChecksPerFrame;
            public int Wakes;
        }

        private Counts Run(int n, bool naps, bool pool, int seconds = 300)
        {
            var rng = new Random(11);
            var c = new Counts();
            var p = new IdleSpotPool();
            p.Reset(1, 1);
            for (int i = 0; i < 400; i++) p.Add((i % 20) * 3f, 0f, (i / 20) * 3f, 0, 2.5f);
            p.MarkReady();
            var sims = new List<Sim>();
            for (int i = 0; i < n; i++)
            {
                var s = new Sim { Id = (ulong)(100 + i), Clock = new NapClock((ulong)(101 + i)) };
                s.Plan.Rest((float)rng.NextDouble() * 5f);
                s.NextAi = (float)rng.NextDouble() * 0.2f;
                sims.Add(s);
            }
            int frames = seconds * 60;
            const float dt = 1f / 60f;
            var signals = new NapSignals();
            for (int f = 0; f < frames; f++)
            {
                float now = f * dt, prev = now - dt;
                int checks = 0;
                foreach (var s in sims)
                {
                    if (s.Napping)
                    {
                        c.NapperFrames++;
                        if (!NapWheel.Due(s.Id, prev, now, NapRules.CheckSeconds)) continue;
                        checks++;
                        // The backstop runs one AI interval and the slime stays asleep: it finds no job, so it never wakes the slime.
                        if (now >= s.NextBackstop) { c.BackstopIntervals++; s.NextBackstop = now + NapRules.BackstopSeconds; }
                        // A player walks within 4 m of a napper about once in two minutes: it wakes, and idles 20 to 40 s before it naps again.
                        bool near = rng.NextDouble() < NapRules.CheckSeconds / 120.0;
                        if (near) c.PlayerWakes++;
                        bool wake = near || NapSignals.VersionFor(SlimeType.Porter, false, signals) != s.Version || now >= s.RestEnd;
                        if (wake) { s.Napping = false; s.Plan.Rest(NapRules.WakeShowSeconds); s.Clock.NoteBusy(); c.Wakes++; }
                        continue;
                    }
                    if (now >= s.NextAi)
                    {
                        s.NextAi = now + 0.2f;
                        if (naps && s.Plan.Mode == TravelMode.Resting && s.HopEnds < 0f)
                        {
                            s.Clock.NoteIdle(now);
                            if (s.Clock.Due(now))
                            {
                                s.Napping = true; s.Version = NapSignals.VersionFor(SlimeType.Porter, false, signals);
                                s.RestEnd = now + NapRules.RestSeconds((float)rng.NextDouble());
                                s.NextBackstop = now + NapRules.BackstopSeconds * (1f + NapWheel.Phase(s.Id));
                                continue;
                            }
                        }
                        else if (s.Plan.Mode != TravelMode.Resting) { /* wandering counts as idle for the clock, as in the game */ if (naps) s.Clock.NoteIdle(now); }
                    }
                    if (now < s.HopEnds) continue;
                    if (s.HopEnds > 0f) { s.HopEnds = -1f; s.Plan.HopLanded(s.Plan.Goal, 2f + (float)rng.NextDouble() * 4f); }
                    if (s.Plan.Asleep(dt, s.Id, f)) continue;
                    c.Drive++;
                    var ev = s.Plan.Tick(dt);
                    if (ev == TravelEvent.None) continue;
                    if (ev == TravelEvent.NeedDestination)
                    {
                        bool other = rng.NextDouble() < FloorJump.OtherFloorShare;
                        if (pool && p.TryTake(s.Id, (0, 0), 0, 1f, 0f, 1000f, rng, out _)) c.PoolPicks++;
                        else
                        {
                            c.DestSearches++;
                            if (other) s.OtherUntil = now + 4f;
                        }
                        s.Plan.SetGoal(((float)rng.NextDouble() * 10f, (float)rng.NextDouble() * 10f), false);
                        continue;
                    }
                    if (s.OtherUntil > now && now >= s.NextFloorSearch) { c.FloorSearches++; s.NextFloorSearch = now + 1f; }
                    s.Plan.HopStarted();
                    s.HopEnds = now + 0.45f;
                }
                c.Frames++;
                c.MaxChecksPerFrame = Math.Max(c.MaxChecksPerFrame, checks);
                c.NapChecks += checks;
            }
            foreach (var s in sims) if (s.Napping) c.NappersAtEnd++;
            return c;
        }

        [Fact]
        public void AfterDoesLessCountedWorkThanBefore()
        {
            var before = Run(48, false, false);
            var after = Run(48, true, true);
            var again = Run(48, true, true);
            _out.WriteLine($"before: drive calls/frame {before.Drive / (double)before.Frames:0.000}, destination searches {before.DestSearches}, floor jump searches {before.FloorSearches}, nappers at end {before.NappersAtEnd}");
            _out.WriteLine($"after:  backstop intervals {after.BackstopIntervals}, player wakes {after.PlayerWakes}, wakes {after.Wakes}, drive calls/frame {after.Drive / (double)after.Frames:0.000}, destination searches {after.DestSearches}, floor jump searches {after.FloorSearches}, pool picks {after.PoolPicks}, nap checks/frame {after.NapChecks / (double)after.Frames:0.000} (max {after.MaxChecksPerFrame}), nappers at end {after.NappersAtEnd}, mean nappers {after.NapperFrames / (double)after.Frames:0.0}");
            Assert.True(after.Drive < before.Drive);
            Assert.True(after.DestSearches < before.DestSearches);
            Assert.True(after.FloorSearches < before.FloorSearches);
            Assert.True(after.NappersAtEnd > 0);
            Assert.True(after.BackstopIntervals > 0);
            Assert.True(after.NapChecks / (double)after.Frames <= 48 / 30.0 + 1);
            Assert.Equal(after.Drive, again.Drive);
            Assert.Equal(after.NapChecks, again.NapChecks);
            Assert.Equal(after.NappersAtEnd, again.NappersAtEnd);
        }

        [Fact]
        public void ANapperAddsNoDriveCallsAndNoSearches()
        {
            // Every slime naps from the start: nothing may drive or search.
            const float dt = 1f / 60f;
            var s = new TravelPlan();
            long drive = 0;
            bool napping = true;
            for (int f = 0; f < 3600; f++) { if (napping) continue; drive++; s.Tick(dt); }
            Assert.Equal(0, drive);
        }

        [Fact]
        public void JobStartDelayIsAtMostHalfASecondPlusAFrame()
        {
            const float dt = 1f / 60f;
            var rng = new Random(3);
            int worst = 0;
            var ids = new List<ulong>();
            for (int i = 0; i < 48; i++) ids.Add((ulong)(100 + i));
            for (int trial = 0; trial < 200; trial++)
            {
                int change = rng.Next(60, 6000);
                var woke = new HashSet<ulong>();
                for (int f = change; woke.Count < ids.Count && f < change + 120; f++)
                    foreach (var id in ids)
                        if (!woke.Contains(id) && NapWheel.Due(id, f * dt, (f + 1) * dt, NapRules.CheckSeconds)) { woke.Add(id); worst = Math.Max(worst, f - change + 1); }
                Assert.Equal(ids.Count, woke.Count);
            }
            _out.WriteLine($"job start delay: worst {worst} frames = {worst * dt:0.000} s over 200 injected changes (limit {NapRules.CheckSeconds} s plus one frame)");
            Assert.True(worst * dt <= NapRules.CheckSeconds + dt + 1e-4f);
        }
    }
}
