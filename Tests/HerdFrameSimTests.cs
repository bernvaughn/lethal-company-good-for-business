using System;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Model run of a landed herd at 60 fps for 5 minutes. The real ThinkBudget, SearchTurns, AiStagger and FrameCost run; the costs are
    /// drawn from a model scaled from the owner's 2026-12-30 log (67 slimes: hop drive 8.0 ms/frame, AI interval 4.1 ms/frame, longest 30.6 ms).
    /// These numbers come from a model. They are not a play test.
    /// </summary>
    public class HerdFrameSimTests
    {
        private readonly ITestOutputHelper _out;
        public HerdFrameSimTests(ITestOutputHelper output) { _out = output; }

        private const int Fps = 60, Frames = Fps * 60 * 5;
        private const double MotionMs = 0.03;       // hop arcs, tumble, bounce, sync: per slime per frame, never deferred
        private const double BaseMs = 0.3;          // the rest of the mod: client-side views, patches
        private const double CheckMs = 0.05;        // one timed check (separate, under map, under hull, shut door, building)
        private const double ScanMs = 0.15;         // danger scan
        private const int Checks = 5;

        private sealed class Result
        {
            public double Avg, Max, Motion;
            public int Over4, Over20, WaitHop, WaitAi, WaitScan, WaitCheck;
            public string Landing = "";
        }

        // Cost of one AI interval, in ms, with no limit: mostly cheap, sometimes a search, rarely a long one (log: longest 30.6 ms).
        private static double AiCost(Random r) { double x = r.NextDouble(); return x < 0.90 ? 0.8 : x < 0.98 ? 8.0 : 30.0; }
        // Cost of one hop decision with no limit (the 4 ms turn limit of PR 337 applies in both runs).
        private static double DriveCost(Random r) { double x = r.NextDouble(); return x < 0.90 ? 1.2 : x < 0.98 ? 20.0 : 100.0; }

        private static Result Run(int slimes, bool shared)
        {
            var rng = new Random(2026);
            var think = new ThinkBudget(ThinkBudget.ThinkMs);
            var turns = shared ? new SearchTurns(ThinkBudget.ThinkMs, think.Budget) : new SearchTurns(3.0);
            var cost = new FrameCost();
            cost.StartLanding();
            var aiDue = new int[slimes]; var aiSince = new int[slimes]; var aiWaited = new int[slimes];
            var driveDue = new int[slimes]; var driveSince = new int[slimes];
            var scanDue = new int[slimes]; var scanSince = new int[slimes];
            var checkDue = new int[slimes, Checks]; var checkSince = new int[slimes, Checks];
            for (int i = 0; i < slimes; i++)
            {
                aiDue[i] = (int)AiStagger.Offset((ulong)i + 1, Fps / 2.0);
                driveDue[i] = rng.Next(Fps);
                scanDue[i] = rng.Next(Fps / 2);
                for (int k = 0; k < Checks; k++) checkDue[i, k] = rng.Next(Fps);
                aiSince[i] = driveSince[i] = scanSince[i] = -1;
                for (int k = 0; k < Checks; k++) checkSince[i, k] = -1;
            }
            var r = new Result();
            double sum = 0, aiSpent = 0;
            for (int f = 0; f < Frames; f++)
            {
                double frameMs = BaseMs + MotionMs * slimes; // motion always runs
                r.Motion += MotionMs * slimes;
                aiSpent = 0;
                for (int s = 0; s < slimes; s++)
                {
                    ulong id = (ulong)s + 1;
                    // AI interval: it costs its search when it runs. The domain limit is 4 ms per turn when shared, none today.
                    if (f >= aiDue[s])
                    {
                        if (aiSince[s] < 0) aiSince[s] = f;
                        bool run = shared ? think.TryBegin(ThinkBudget.Key(id, 0), f, AiStagger.MaxWaitFrames)
                                          : aiSpent <= 2.0 || aiWaited[s] >= 3;
                        if (run)
                        {
                            double ms = AiCost(rng) + ScanMs * (shared ? 0 : 1);
                            if (shared) { ms = Math.Min(ms, DriveDeadline.LimitMs); think.End(f, ms); }
                            aiSpent += ms; frameMs += ms;
                            r.WaitAi = Math.Max(r.WaitAi, f - aiSince[s]);
                            aiSince[s] = -1; aiWaited[s] = 0; aiDue[s] = f + Fps / 2;
                        }
                        else aiWaited[s]++;
                    }
                    if (shared && f >= scanDue[s])
                    {
                        if (scanSince[s] < 0) scanSince[s] = f;
                        if (think.TryBegin(ThinkBudget.Key(id, 1), f, ThinkBudget.DangerScanWait))
                        {
                            think.End(f, ScanMs); frameMs += ScanMs;
                            r.WaitScan = Math.Max(r.WaitScan, f - scanSince[s]);
                            scanSince[s] = -1; scanDue[s] = f + Fps / 2;
                        }
                    }
                    for (int k = 0; k < Checks; k++)
                    {
                        if (f < checkDue[s, k]) continue;
                        if (!shared) { frameMs += CheckMs; checkDue[s, k] = f + Fps; continue; }
                        if (checkSince[s, k] < 0) checkSince[s, k] = f;
                        if (!think.TryBegin(ThinkBudget.Key(id, 2 + k), f, ThinkBudget.TimedCheckWait)) continue;
                        think.End(f, CheckMs); frameMs += CheckMs;
                        r.WaitCheck = Math.Max(r.WaitCheck, f - checkSince[s, k]);
                        checkSince[s, k] = -1; checkDue[s, k] = f + Fps;
                    }
                    if (f >= driveDue[s])
                    {
                        if (driveSince[s] < 0) driveSince[s] = f;
                        if (turns.TryBegin(id, f))
                        {
                            double ms = Math.Min(DriveCost(rng), DriveDeadline.LimitMs);
                            turns.End(f, ms); frameMs += ms;
                            r.WaitHop = Math.Max(r.WaitHop, f - driveSince[s]);
                            driveSince[s] = -1; driveDue[s] = f + Fps;
                        }
                    }
                }
                cost.Add("mod", frameMs);
                cost.EndFrame(f / (float)Fps, f);
                sum += frameMs;
                if (frameMs > r.Max) r.Max = frameMs;
                if (frameMs > FrameCost.HostAvgMs) r.Over4++;
                if (frameMs > FrameCost.HostMaxMs) r.Over20++;
            }
            r.Avg = sum / Frames;
            r.Landing = cost.EndLanding(slimes) ?? "";
            return r;
        }

        private void Print(string label, Result r)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            _out.WriteLine(string.Format(c, "{0}: avg {1:0.00} ms, max {2:0.0} ms, frames over 4 ms {3}, over 20 ms {4}, longest wait in frames: hop {5}, AI {6}, scan {7}, check {8}",
                label, r.Avg, r.Max, r.Over4, r.Over20, r.WaitHop, r.WaitAi, r.WaitScan, r.WaitCheck));
        }

        [Fact]
        public void ThirtySlimesMeetTheHostBudgetWithTheSharedCap()
        {
            var before = Run(30, shared: false);
            var after = Run(30, shared: true);
            Print("30 slimes, separate caps (before)", before);
            Print("30 slimes, shared think cap (after)", after);
            _out.WriteLine(after.Landing);
            Assert.True(after.Avg <= FrameCost.HostAvgMs, "avg " + after.Avg);
            Assert.True(after.Max <= FrameCost.HostMaxMs, "max " + after.Max);
            Assert.Equal(0, after.Over20);
            Assert.True(after.Over20 <= before.Over20);
            Assert.True(after.Max < before.Max);
            // Motion ran in every frame: it never asks the think budget.
            Assert.Equal(MotionMs * 30 * Frames, after.Motion, 3);
            Assert.True(after.WaitHop <= ThinkBudget.HopDecisionWait, "hop wait " + after.WaitHop);
            Assert.True(after.WaitAi <= ThinkBudget.AiIntervalWait, "AI wait " + after.WaitAi);
            Assert.True(after.WaitScan <= ThinkBudget.DangerScanWait, "scan wait " + after.WaitScan);
            Assert.True(after.WaitCheck <= ThinkBudget.TimedCheckWait, "check wait " + after.WaitCheck);
        }

        [Fact]
        public void SeventySlimesReport()
        {
            Print("70 slimes, separate caps (before)", Run(70, shared: false));
            var after = Run(70, shared: true);
            Print("70 slimes, shared think cap (after)", after);
            _out.WriteLine(after.Landing);
            Assert.True(after.WaitAi <= ThinkBudget.AiIntervalWait + 1);
        }
    }
}
