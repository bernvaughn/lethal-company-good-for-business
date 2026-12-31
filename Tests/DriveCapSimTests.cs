using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>Model run: 67 slimes at 60 fps, a search that costs 150 ms without a limit. Uses the real DriveDeadline, SearchTurns and FrameCost.</summary>
    public class DriveCapSimTests
    {
        private readonly ITestOutputHelper _out;
        public DriveCapSimTests(ITestOutputHelper output) { _out = output; }

        private sealed class Result { public double Avg, Max, LongestTurn; public int Over4, FramesOver20; public string Window = ""; }

        private const long Hz = 1_000_000; // one tick is one microsecond
        private const double StepMs = 0.5;  // one candidate probe

        // A search is a list of candidate probes. Without a limit it runs them all.
        private static double RunSearch(int candidates, bool capped)
        {
            long now = 1000, start = now;
            var deadline = new DriveDeadline(start, Hz);
            for (int i = 0; i < candidates; i++)
            {
                if (capped && deadline.Over(now)) break;
                now += (long)(StepMs * 1000);
            }
            return (now - start) / 1000.0;
        }

        private Result Run(bool capped)
        {
            const int slimes = 67, frames = 60 * 60;
            var rng = new Random(333);
            var turns = new SearchTurns(3.0);
            var cost = new FrameCost();
            var due = new int[slimes];
            var interval = new int[slimes];
            for (int i = 0; i < slimes; i++) { interval[i] = i < 20 ? 30 : 60; due[i] = rng.Next(interval[i]); } // 20 Casino/Scavenger/Porter AI intervals at 2 Hz, the rest drive at 1 Hz
            var r = new Result();
            double sum = 0;
            for (int f = 0; f < frames; f++)
            {
                double frameMs = 1.0; // the rest of the mod
                for (int s = 0; s < slimes; s++)
                {
                    if (f < due[s]) continue;
                    if (!turns.TryBegin((ulong)s, f)) continue;
                    // 8% of searches are the heavy kind: 300 probes = 150 ms. The rest are 0.4 to 2 ms.
                    int candidates = rng.NextDouble() < 0.08 ? 300 : rng.Next(1, 5);
                    double ms = RunSearch(candidates, capped);
                    turns.End(f, ms);
                    frameMs += ms;
                    if (ms > r.LongestTurn) r.LongestTurn = ms;
                    due[s] = f + interval[s];
                }
                cost.Add("mod", frameMs);
                cost.EndFrame(f / 60f, f);
                sum += frameMs;
                if (frameMs > r.Max) r.Max = frameMs;
                if (frameMs > 4) r.Over4++;
                if (frameMs > 20) r.FramesOver20++;
            }
            r.Avg = sum / frames;
            r.Window = cost.WindowLine(60f);
            return r;
        }

        [Fact]
        public void ModelRunWithTheCapStaysUnderTheTargets()
        {
            var before = Run(false);
            var after = Run(true);
            var c = System.Globalization.CultureInfo.InvariantCulture;
            _out.WriteLine(string.Format(c, "no limit: avg {0:0.00} ms, max {1:0.0} ms, frames over 4 ms {2}, frames over 20 ms {3}, longest turn {4:0.0} ms", before.Avg, before.Max, before.Over4, before.FramesOver20, before.LongestTurn));
            _out.WriteLine(string.Format(c, "4 ms limit: avg {0:0.00} ms, max {1:0.0} ms, frames over 4 ms {2}, frames over 20 ms {3}, longest turn {4:0.0} ms", after.Avg, after.Max, after.Over4, after.FramesOver20, after.LongestTurn));
            Assert.True(before.LongestTurn >= 150);
            Assert.True(before.Max > 100);
            Assert.True(after.LongestTurn <= 5.0, "longest turn " + after.LongestTurn);
            Assert.True(after.Avg < 4.0, "avg " + after.Avg);
            Assert.Equal(0, after.FramesOver20);
        }
    }
}
