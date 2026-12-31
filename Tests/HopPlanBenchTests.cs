using System;
using System.Collections.Generic;
using System.Diagnostics;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Runs the idle-wander path requests of 48 slimes over a synthetic landed walk map through the current planner, and prints ms and bytes
    /// per frame. This is the "before" measurement for the path-planning change; it asserts nothing about speed (CI noise).
    /// It cannot measure Unity physics casts, the nav mesh, the Mono GC or rendering.
    /// </summary>
    public class HopPlanBenchTests
    {
        private readonly ITestOutputHelper _out;
        public HopPlanBenchTests(ITestOutputHelper output) { _out = output; }

        private const float Cell = 0.5f;

        /// <summary>A ship deck of 20 x 20 cells, a door, and a ground field of 60 x 60 cells: about 4000 nodes.</summary>
        internal static WalkGraph SyntheticMap(out List<FloorNode> nodes)
        {
            nodes = new List<FloorNode>();
            FloorNode N(int x, int z, float y, FloorKind k) => new FloorNode { Ix = x, Iz = z, X = x * Cell, Y = y, Z = z * Cell, Kind = k, Width = 2f };
            for (int x = 0; x < 20; x++) for (int z = 0; z < 20; z++) nodes.Add(N(x, z, 0f, FloorKind.Ship));
            for (int x = 20; x < 80; x++) for (int z = 0; z < 60; z++) nodes.Add(N(x, z, -0.5f, x < 22 ? FloorKind.Link : FloorKind.Ground));
            var list = nodes;
            return new WalkGraph(Cell, 0.55f, list, (a, b) =>
                (list[a].Ix <= 19 && list[b].Ix >= 20 || list[b].Ix <= 19 && list[a].Ix >= 20) && !(list[a].Iz >= 8 && list[a].Iz <= 11 && list[b].Iz >= 8 && list[b].Iz <= 11));
        }

        [Fact]
        public void BenchPlannerAfterPooling()
        {
            var g = SyntheticMap(out var nodes);
            var rng = new Random(7);
            const int slimes = 48, seconds = 60, fps = 60;
            // One idle hop about every 1.2 s per slime plans a path to a goal on the ship or the ground.
            var perFrame = new double[seconds * fps];
            int searches = 0;
            long bytes0 = GC.GetAllocatedBytesForCurrentThread();
            double worst = 0, sum = 0;
            for (int f = 0; f < perFrame.Length; f++)
            {
                long t0 = Stopwatch.GetTimestamp();
                for (int s = 0; s < slimes; s++)
                {
                    if (rng.NextDouble() > 1.0 / (1.2 * fps)) continue;
                    int a = rng.Next(0, 400), b = rng.Next(0, nodes.Count);
                    var path = g.FindPath(a, b);
                    searches++;
                    if (path != null) g.Corners(path);
                }
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                perFrame[f] = ms; sum += ms; if (ms > worst) worst = ms;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - bytes0;
            _out.WriteLine(FormattableString.Invariant(
                $"AFTER pooled A* (before was avg 0.652 ms/frame, 47.6 KB/frame): nodes {nodes.Count}, slimes {slimes}, searches {searches}, avg {sum / perFrame.Length:0.000} ms/frame, worst frame {worst:0.00} ms, {bytes / (double)perFrame.Length / 1024.0:0.0} KB/frame"));
            Assert.True(searches > 0);
        }
    }
}
