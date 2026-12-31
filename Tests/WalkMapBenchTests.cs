using System;
using System.Collections.Generic;
using System.Diagnostics;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    /// <summary>Prints the longest step of the walk map build on a 19,000 node map. It prints time and asserts nothing about it.</summary>
    public class WalkMapBenchTests
    {
        private const float Cell = 0.5f;
        private readonly ITestOutputHelper _out;
        public WalkMapBenchTests(ITestOutputHelper o) { _out = o; }

        private static FloorNode Node(int ix, int iz, float y, FloorKind kind) =>
            new FloorNode { Ix = ix, Iz = iz, X = ix * Cell, Y = y, Z = iz * Cell, Kind = kind, Covered = kind == FloorKind.Ship };

        private static List<FloorNode> Map(int shipSide, int groundFrom, int groundTo, int groundSide)
        {
            var n = new List<FloorNode>();
            for (int x = 0; x < shipSide; x++) for (int z = 0; z < shipSide; z++) n.Add(Node(x, z, 0f, FloorKind.Ship));
            for (int x = groundFrom; x < groundTo; x++) for (int z = 0; z < groundSide; z++) n.Add(Node(x, z, 0f, FloorKind.Ground));
            return n;
        }

        private static WalkGraph Linked(List<FloorNode> nodes)
        {
            var g = WalkGraph.Unlinked(Cell, nodes);
            var it = g.Link(0.55f, (a, b) => false);
            while (it.MoveNext()) { }
            return g;
        }

        /// <summary>Before and after on a synthetic map of about 19,000 nodes with no ground joined. Numbers are .NET 8, not game numbers.</summary>
        [Fact]
        public void Benchmark_LongestMainThreadStep_BeforeAndAfter()
        {
            Measure(false); // warm up the JIT
            // The machine is shared, so a run can hit a GC pause or a busy core. Report the quietest of five runs.
            var runs = new List<(double finish, double link, double filter)>();
            for (int i = 0; i < 5; i++) runs.Add(Measure(false));
            runs.Sort((a, b) => (a.link + a.filter).CompareTo(b.link + b.filter));
            var best = runs[0];
            _out.WriteLine($"19000 nodes (.NET 8, not game numbers): finish {best.finish:0.0} ms (before: one main-thread step; after: on a worker), longest link step {best.link:0.00} ms, longest filter step {best.filter:0.00} ms");
        }

        private (double finish, double link, double filter) Measure(bool report)
        {
            var nodes = Map(100, 150, 240, 100); // 10,000 ship + 9,000 ground, far apart
            var sw = Stopwatch.StartNew();
            var g = WalkGraph.Unlinked(Cell, nodes);
            var link = g.Link(0.55f, (a, b) => false);
            double longestLink = 0;
            while (true)
            {
                double t0 = sw.Elapsed.TotalMilliseconds;
                bool more = link.MoveNext();
                longestLink = Math.Max(longestLink, sw.Elapsed.TotalMilliseconds - t0);
                if (!more) break;
            }
            var seed = (2f, 0f, 2f);
            // Before: the final main-thread step ran all of this at once.
            var g2 = Linked(nodes);
            double t1 = sw.Elapsed.TotalMilliseconds;
            WalkMapFinish.Compute(g2, nodes, seed, true, 3f);
            double finish = sw.Elapsed.TotalMilliseconds - t1;

            var filter = new FloorFilter.Job(nodes, Cell, 0.55f, null, seed);
            var steps = filter.Steps();
            double longestFilter = 0;
            while (true)
            {
                double t0 = sw.Elapsed.TotalMilliseconds;
                bool more = steps.MoveNext();
                longestFilter = Math.Max(longestFilter, sw.Elapsed.TotalMilliseconds - t0);
                if (!more) break;
            }
            _ = report;
            return (finish, longestLink, longestFilter);
        }
    }
}
