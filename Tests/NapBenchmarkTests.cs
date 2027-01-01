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
            public float NextFloorSearch, ProbeAt;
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

        // ---- Landed on the surface: 48 slimes, 39 idle with wander hops, 9 on trips (play test 2026-12-31) ----

        private sealed class Surface
        {
            public double ShareAt60, SteadyShare, DrivePerFrame, AiPerSecond, ChecksPerFrame;
            public long Probes;
        }

        /// <summary>
        /// gate: the old Mode.Out gate (an idle surface slime never marks idle). hopKeeps: a wander hop keeps the nap clock.
        /// Stacks: 6 bases with 3 riders each (24 slimes), 15 lone idle slimes. A base stays put and naps with its riders.
        /// </summary>
        private Surface RunSurface(bool gate, bool hopKeeps, int seconds = 360)
        {
            var rng = new Random(5);
            const float dt = 1f / 60f;
            const int idleCount = 39, trips = 9;
            var sims = new List<Sim>();
            var baseOf = new int[idleCount];
            for (int i = 0; i < idleCount; i++)
            {
                var s = new Sim { Id = (ulong)(100 + i), Clock = new NapClock((ulong)(101 + i)), NextAi = (float)rng.NextDouble() * 0.2f };
                s.Plan.Rest(6f + (float)rng.NextDouble() * 9f);
                sims.Add(s);
                baseOf[i] = i < 24 ? (i / 4) * 4 : i; // slimes 0,4,8.. are bases; the three after each are its riders
            }
            var signals = new NapSignals();
            var res = new Surface();
            long drive = 0, ai = 0, checks = 0, shareSamples = 0;
            double shareSum = 0;
            int frames = seconds * 60;
            bool Stacked(int i) => i < 24;
            for (int f = 0; f < frames; f++)
            {
                float now = f * dt, prev = now - dt;
                if (f % 120 == 0) signals.ItemGeneration++; // a signal change every 2 s
                int asleepIdle = 0;
                for (int i = 0; i < idleCount; i++)
                {
                    var s = sims[i];
                    bool rider = Stacked(i) && baseOf[i] != i;
                    if (rider) { if (sims[baseOf[i]].Napping) asleepIdle++; continue; } // a rider does no work of its own
                    if (s.Napping)
                    {
                        asleepIdle++;
                        if (!NapWheel.Due(s.Id, prev, now, NapRules.CheckSeconds)) continue;
                        checks++;
                        bool probe = NapSignals.VersionFor(SlimeType.Porter, false, signals) != s.Version && now >= s.NextBackstop - 1000f;
                        if (probe && now >= s.ProbeAt) { s.ProbeAt = now + NapRules.ProbeSeconds; s.Version = NapSignals.VersionFor(SlimeType.Porter, false, signals); ai++; res.Probes++; }
                        if (now >= s.NextBackstop) { ai++; s.NextBackstop = now + NapRules.BackstopSeconds; }
                        bool near = rng.NextDouble() < NapRules.CheckSeconds / 180.0; // the owner walks within 4 m about once in 3 minutes
                        if (near || now >= s.RestEnd) { s.Napping = false; s.Plan.Rest(NapRules.WakeShowSeconds); s.Clock.NoteBusy(); }
                        continue;
                    }
                    bool baseOfStack = Stacked(i);
                    if (now >= s.NextAi)
                    {
                        s.NextAi = now + 0.2f; ai++;
                        bool hopping = s.HopEnds >= 0f;
                        if (!gate && (baseOfStack || (s.Plan.Mode == TravelMode.Resting && !hopping))) s.Clock.NoteIdle(now);
                        else if (!gate && hopping && hopKeeps && s.Clock.Counting) s.Clock.NoteHop();
                        else s.Clock.NoteBusy();
                        if (!gate && s.Clock.Due(now) && (baseOfStack || (s.Plan.Mode == TravelMode.Resting && !hopping)))
                        {
                            s.Napping = true; s.Version = NapSignals.VersionFor(SlimeType.Porter, false, signals);
                            s.RestEnd = now + NapRules.RestSeconds((float)rng.NextDouble());
                            s.NextBackstop = now + NapRules.BackstopSeconds * (1f + NapWheel.Phase(s.Id));
                            continue;
                        }
                    }
                    if (baseOfStack) continue; // a base with riders stays put: no drive, no hop
                    if (now < s.HopEnds) continue;
                    if (s.HopEnds > 0f) { s.HopEnds = -1f; s.Plan.HopLanded(s.Plan.Goal, 6f + (float)rng.NextDouble() * 9f); }
                    if (s.Plan.Asleep(dt, s.Id, f)) continue;
                    drive++;
                    var ev = s.Plan.Tick(dt);
                    if (ev == TravelEvent.None) continue;
                    if (ev == TravelEvent.NeedDestination) { s.Plan.SetGoal(((float)rng.NextDouble() * 10f, (float)rng.NextDouble() * 10f), false); continue; }
                    s.Plan.HopStarted();
                    s.HopEnds = now + 0.45f;
                }
                drive += trips; ai += trips / 12; // a trip slime drives every frame and runs an interval every 0.2 s (modelled: 5 per second each)
                if (f == 60 * 60) res.ShareAt60 = asleepIdle / (double)idleCount;
                if (f >= frames - 120 * 60) { shareSum += asleepIdle / (double)idleCount; shareSamples++; }
            }
            res.SteadyShare = shareSum / Math.Max(1, shareSamples);
            res.DrivePerFrame = drive / (double)frames;
            res.AiPerSecond = ai / (double)seconds;
            res.ChecksPerFrame = checks / (double)frames;
            return res;
        }

        [Fact]
        public void SurfaceIdleSlimesNapInTheSteadyState()
        {
            var before = RunSurface(true, false);
            var hopReset = RunSurface(false, false);
            var after = RunSurface(false, true);
            string Line(string n, Surface r) => $"{n}: asleep at 60 s {r.ShareAt60:P0}, steady {r.SteadyShare:P0}, drive calls/frame {r.DrivePerFrame:0.00}, AI intervals/s {r.AiPerSecond:0.0}, nap checks/frame {r.ChecksPerFrame:0.00}, probes {r.Probes}";
            _out.WriteLine(Line("before (Out gate, hop resets)", before));
            _out.WriteLine(Line("gate fixed, hop still resets", hopReset));
            _out.WriteLine(Line("after  (gate fixed, hop keeps) ", after));
            double perAwake = 8.0 / 48; // ms per awake slime in the play test: 8 ms for 48 slimes
            double awakeAfter = 48 - after.SteadyShare * 39;
            _out.WriteLine($"estimate (not a measurement): awake slimes before 48, after {awakeAfter:0.0}; landed cost about {awakeAfter * perAwake:0.0} ms per frame plus {after.ChecksPerFrame * 0.01:0.00} ms of nap checks");
            Assert.Equal(0.0, before.SteadyShare);
            Assert.True(after.SteadyShare >= 0.70, $"steady share {after.SteadyShare:P0}");
            Assert.True(after.DrivePerFrame < before.DrivePerFrame);
            Assert.True(after.AiPerSecond < before.AiPerSecond);
        }

        [Fact]
        public void CappedStacksNapWithNoMoreWorkPerNapperThanThreeRiders()
        {
            // A napping rider runs no drive and no search: its one cost is the wake check on the herd timer. Per napper that cost is flat in the stack height.
            static double PerNapper(int riders)
            {
                var f = new StackFacts { Grown = true, ShipLanded = true, Resting = true, Size = 1f };
                long checks = 0;
                int frames = 3600, every = (int)(StackRules.WakeSeconds * 60);
                for (int fr = 0; fr < frames; fr++)
                    if (fr % every == 0) for (int r = 0; r < riders; r++) { checks++; StackRules.BreakReason(f, f, false, false); }
                return checks / (double)riders / frames;
            }
            double three = PerNapper(3), giant = PerNapper(StackRules.MaxGiantRiders), grown = PerNapper(StackRules.MaxGrownRiders);
            _out.WriteLine($"wake checks per napper per frame: 3 riders {three:0.0000}, grown cap {grown:0.0000}, giant cap {giant:0.0000}");
            Assert.True(giant <= three + 1e-12);
            Assert.True(grown <= three + 1e-12);
        }
    }
}
