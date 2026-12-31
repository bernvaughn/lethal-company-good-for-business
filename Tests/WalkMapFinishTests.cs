using System;
using System.Collections.Generic;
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
    }
}
