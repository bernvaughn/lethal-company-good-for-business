using System;
using System.Collections.Generic;
using System.Diagnostics;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    public class WalkMapFinishTests
    {
        private const float Cell = 0.5f;
        private readonly ITestOutputHelper _out;
        public WalkMapFinishTests(ITestOutputHelper o) { _out = o; }

        private static FloorNode Node(int ix, int iz, float y, FloorKind kind) =>
            new FloorNode { Ix = ix, Iz = iz, X = ix * Cell, Y = y, Z = iz * Cell, Kind = kind, Covered = kind == FloorKind.Ship };

        private static List<FloorNode> Map(int shipSide, int groundFrom, int groundTo, int groundSide)
        {
            var n = new List<FloorNode>();
            for (int x = 0; x < shipSide; x++) for (int z = 0; z < shipSide; z++) n.Add(Node(x, z, 0f, FloorKind.Ship));
            for (int x = groundFrom; x < groundTo; x++) for (int z = 0; z < groundSide; z++) n.Add(Node(x, z, 0f, FloorKind.Ground));
            return n;
        }

        private static WalkGraph Linked(List<FloorNode> nodes, out int linkSteps)
        {
            var g = WalkGraph.Unlinked(Cell, nodes);
            var it = g.Link(0.55f, (a, b) => false);
            linkSteps = 0;
            while (it.MoveNext()) linkSteps++;
            return g;
        }

        [Fact]
        public void Joined_SameRouteComponentsAndWidthsAsTheDirectCalls()
        {
            var nodes = Map(10, 10, 14, 10); // ground touches the ship
            var g1 = Linked(nodes, out _);
            var g2 = Linked(nodes, out _);
            var fin = WalkMapFinish.Compute(g1, nodes, (2f, 0f, 2f), true, 3f);

            int start = WalkSeed.Pick(g2, 2f, 0.1f, 2f);
            var path = g2.RouteOut(start, out var why);
            Assert.Equal(start, fin.Start);
            Assert.Equal(path, fin.Path);
            Assert.Equal(why, fin.Why);
            Assert.Equal(ShipOpenings.FreeWidths(g2), fin.Widths);
            Assert.Equal(g2.DeckCount(), fin.Decks);
            Assert.Equal(100, fin.ShipNodes);
            Assert.Equal(40, fin.GroundNodes);
            Assert.All(fin.Comp, c => Assert.Equal(0, c));
            Assert.False(fin.BridgeTried);
        }

        [Fact]
        public void ACutOffGround_IsBridged_LikeTheDirectCalls()
        {
            var nodes = Map(10, 16, 20, 10); // a 3 m gap
            var g1 = Linked(nodes, out _);
            var g2 = Linked(nodes, out _);
            var fin = WalkMapFinish.Compute(g1, nodes, (2f, 0f, 2f), true, 6f);

            int start = WalkSeed.Pick(g2, 2f, 0.1f, 2f);
            Assert.Null(g2.RouteOut(start, out var why));
            Assert.Equal(NoRouteReason.GroundUnreachable, why);
            Assert.True(g2.FindGroundBridge(start, 6f, 2f, out int from, out int gnd, out _, 3f));
            g2.AddEdge(from, gnd);
            var path = g2.RouteOut(start, out _);

            Assert.True(fin.BridgeTried);
            Assert.True(fin.Bridged);
            Assert.Equal(from, fin.BridgeFrom);
            Assert.Equal(gnd, fin.BridgeGround);
            Assert.Equal(path, fin.Path);
        }

        [Fact]
        public void InOrbit_NoRouteIsLooked_For()
        {
            var nodes = Map(6, 0, 0, 0);
            var fin = WalkMapFinish.Compute(Linked(nodes, out _), nodes, (1f, 0f, 1f), false, 3f);
            Assert.Null(fin.Path);
            Assert.False(fin.BridgeTried);
            Assert.True(fin.HasExtent);
            Assert.True(fin.DeckNodes.Count > 0);
        }

        [Fact]
        public void LinkYieldsEvery32Nodes()
        {
            var nodes = Map(20, 0, 0, 0); // 400 nodes
            Linked(nodes, out int steps);
            Assert.Equal(400 / FloorFilter.LinkEvery, steps);
        }

        [Fact]
        public void TheFilter_GivesTheSameResultWithFinerYields_AndYieldsMore()
        {
            var raw = Map(30, 30, 34, 10);
            var job = new FloorFilter.Job(raw, Cell, 0.55f, null, (3f, 0f, 3f));
            var it = job.Steps();
            int steps = 0;
            while (it.MoveNext()) steps++;
            var direct = FloorFilter.Apply(raw, Cell, 0.55f, null, (3f, 0f, 3f), out var stats);
            Assert.Equal(direct.Count, job.Result.Count);
            Assert.Equal(stats.Kept, job.Stats.Kept);
            Assert.True(steps > 900 / FloorFilter.SliceEvery);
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
            var g2 = Linked(nodes, out _);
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
