using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShipOpeningsTests
    {
        private const float Cell = 0.5f;

        private static FloorNode Node(int x, int z, bool covered = true, float y = 0f, FloorKind kind = FloorKind.Ship) =>
            new FloorNode { Ix = x, Iz = z, X = x * Cell, Y = y, Z = z * Cell, Kind = kind, Covered = covered, Width = 3f };

        /// <summary>Two rooms (x 0..9 and x 11..20, z 0..9) joined by a door of doorCells cells at x = 10.</summary>
        private static List<FloorNode> TwoRooms(int doorCells)
        {
            var n = new List<FloorNode>();
            for (int x = 0; x <= 20; x++)
                for (int z = 0; z <= 9; z++)
                    if (x != 10 || (z >= 3 && z < 3 + doorCells)) n.Add(Node(x, z));
            return n;
        }

        private static WalkGraph Build(List<FloorNode> n, Func<FloorNode, FloorNode, bool>? wall = null) =>
            new WalkGraph(Cell, 0.55f, n, (a, b) => wall != null && wall(n[a], n[b]));

        private static int Find(WalkGraph g, int ix, int iz)
        {
            for (int i = 0; i < g.Count; i++) if (g[i].Ix == ix && g[i].Iz == iz) return i;
            return -1;
        }

        [Fact]
        public void TheDoorIsAnOpening_TheRoomIsNot()
        {
            var g = Build(TwoRooms(3));
            var w = ShipOpenings.FreeWidths(g);
            Assert.Equal(1.5f, w[Find(g, 10, 4)], 3);
            Assert.True(w[Find(g, 5, 5)] >= ShipOpenings.MaxWidth - 0.01f || w[Find(g, 5, 5)] >= 4.5f);
        }

        [Fact]
        public void AThinWallSplitsARun()
        {
            // One room 10 wide, a wall with a gap of 2 cells between nodes: the nodes stay, the edges do not.
            var n = new List<FloorNode>();
            for (int x = 0; x <= 9; x++) for (int z = 0; z <= 9; z++) n.Add(Node(x, z));
            var g = Build(n, (a, b) => (a.Iz < 5) != (b.Iz < 5) && !(a.Ix >= 4 && a.Ix <= 5 && b.Ix >= 4 && b.Ix <= 5));
            var w = ShipOpenings.FreeWidths(g);
            Assert.Equal(2.5f, w[Find(g, 0, 4)], 3); // the wall cuts the z run at five cells
            Assert.Equal(5f, w[Find(g, 4, 4)], 3);   // the gap lets the run through
        }

        [Fact]
        public void AStairNarrowerThanTheBodyIsAnOpening()
        {
            var n = new List<FloorNode>();
            for (int s = 0; s < 8; s++) { n.Add(Node(s, 0, true, 0.4f * s)); n.Add(Node(s, 1, true, 0.4f * s)); }
            var g = Build(n);
            var w = ShipOpenings.FreeWidths(g);
            Assert.True(w[Find(g, 3, 0)] <= 1.0f);
            Assert.True(ShipOpenings.Overlaps(g, w, g[Find(g, 3, 0)].X, g[Find(g, 3, 0)].Y, g[Find(g, 3, 0)].Z, 1.0f, 2f, out _));
        }

        [Fact]
        public void TheOpenDeckIsNeverAnOpening()
        {
            var n = new List<FloorNode>();
            for (int x = 0; x < 3; x++) n.Add(Node(x, 0, false));
            var g = Build(n);
            var w = ShipOpenings.FreeWidths(g);
            foreach (float f in w) Assert.Equal(ShipOpenings.MaxWidth, f);
            Assert.False(ShipOpenings.Overlaps(g, w, 0.5f, 0f, 0f, 1.1f, 2.2f, out _));
        }

        [Fact]
        public void OverlapsNearTheDoorNotInTheRoom()
        {
            var g = Build(TwoRooms(3));
            var w = ShipOpenings.FreeWidths(g);
            Assert.True(ShipOpenings.Overlaps(g, w, 5f, 0f, 2f, 1.1f, 2.2f, out float width));
            Assert.Equal(1.5f, width, 3);
            Assert.False(ShipOpenings.Overlaps(g, w, 3f, 0f, 2f, 1.1f, 2.2f, out _));
            Assert.False(ShipOpenings.Overlaps(g, w, 5f, 0f, 2f, 1.1f, 1.4f, out _)); // a small body fits the door
        }

        [Fact]
        public void OrderExitsPrefersTheHeadingSide()
        {
            var spots = new List<(float x, float z)> { (-2f, 0f), (2.5f, 0f) };
            var order = ShipOpenings.OrderExits(spots, (0f, 0f), (1f, 0f));
            Assert.Equal(1, order[0]);
            var back = ShipOpenings.OrderExits(spots, (0f, 0f), (-1f, 0f));
            Assert.Equal(0, back[0]);
        }

        [Fact]
        public void RegionStopsAtANarrowDoorAndPassesAWideOne()
        {
            var narrow = Build(TwoRooms(3));
            var wn = ShipOpenings.FreeWidths(narrow);
            var rn = ShipOpenings.Region(narrow, wn, Find(narrow, 5, 5), 2.2f);
            Assert.Contains(Find(narrow, 9, 5), rn);
            Assert.DoesNotContain(Find(narrow, 15, 5), rn);
            var wide = Build(TwoRooms(7));
            var ww = ShipOpenings.FreeWidths(wide);
            var rw = ShipOpenings.Region(wide, ww, Find(wide, 5, 5), 2.2f);
            Assert.Contains(Find(wide, 15, 5), rw);
        }
    }
}
