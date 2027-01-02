using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class WalkGraphTests
    {
        private const float Cell = 0.5f;

        private static FloorNode Node(int ix, int iz, float y, FloorKind kind) =>
            new FloorNode { Ix = ix, Iz = iz, X = ix * Cell, Y = y, Z = iz * Cell, Kind = kind };

        /// <summary>A grid of ship floor x 0..w-1, z 0..d-1, level at y.</summary>
        private static void Floor(List<FloorNode> list, int x0, int x1, int z0, int z1, float y, FloorKind kind)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++) list.Add(Node(x, z, y, kind));
        }

        private static WalkGraph Build(List<FloorNode> nodes, Func<FloorNode, FloorNode, bool>? wall = null) =>
            new WalkGraph(Cell, 0.55f, nodes, (a, b) => wall != null && wall(nodes[a], nodes[b]));

        /// <summary>Ship 0..9 x 0..9, a door gap at x=10 for z 4..6, a ramp to ground from x=10 to x=13.</summary>
        private static List<FloorNode> StandardShip(int doorX = 10)
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 9, 0, 9, 0f, FloorKind.Ship);
            for (int x = doorX; x <= doorX + 3; x++)
                for (int z = 4; z <= 6; z++) n.Add(Node(x, z, -0.1f * (x - doorX + 1), x >= doorX + 3 ? FloorKind.Ground : FloorKind.Link));
            return n;
        }

        // The wall closes x=9 | x=10 except at z 4..6.
        private static bool DoorWall(FloorNode a, FloorNode b) =>
            (a.Ix <= 9 && b.Ix >= 10 || b.Ix <= 9 && a.Ix >= 10) && !(a.Iz >= 4 && a.Iz <= 6 && b.Iz >= 4 && b.Iz <= 6);

        [Fact] public void FlatShip_RouteGoesThroughTheDoorToGround()
        {
            var nodes = StandardShip();
            var g = Build(nodes, DoorWall);
            int start = g.NearestNode(1f, 0f, 1f);
            var path = g.RouteOut(start, out var why);
            Assert.NotNull(path);
            Assert.Equal(NoRouteReason.None, why);
            Assert.Equal(FloorKind.Ground, g[path![path.Count - 1]].Kind);
            Assert.Contains(path, i => g[i].Ix == 10 && g[i].Iz >= 4 && g[i].Iz <= 6);
        }

        /// <summary>The real classifier calls the ramp ship floor, not a link. A door-size slime at the foot of it still reaches the doorway.</summary>
        [Fact] public void RampClassedAsShip_FromTheFootReachesTheDoorway()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 9, 0, 9, 0f, FloorKind.Ship);
            for (int x = 10; x <= 13; x++)
                for (int z = 4; z <= 6; z++) n.Add(Node(x, z, -0.1f * (x - 9), x == 13 ? FloorKind.Ground : FloorKind.Ship));
            var g = Build(n, DoorWall);
            int foot = g.NearestNode(13 * Cell, -0.4f, 5 * Cell);
            int doorway = g.NearestNode(9 * Cell, 0f, 5 * Cell);
            Assert.True(foot >= 0 && doorway >= 0);
            var path = g.FindPath(foot, doorway);
            Assert.NotNull(path);
            Assert.Equal(doorway, path![path.Count - 1]);
            // The doorway is where the throw starts, so the slime never has to walk deeper in.
            Assert.True(SlimeThrow.InDoorwayZone(0.4f, 0.6f, true));
        }

        [Fact] public void WiderShip_DoorOffset_StillFindsTheWay()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 29, 0, 9, 0f, FloorKind.Ship);
            for (int x = 30; x <= 33; x++)
                for (int z = 1; z <= 3; z++) n.Add(Node(x, z, 0f, x == 33 ? FloorKind.Ground : FloorKind.Link));
            var g = Build(n, (a, b) => (a.Ix <= 29 && b.Ix >= 30 || b.Ix <= 29 && a.Ix >= 30) && !(a.Iz >= 1 && a.Iz <= 3 && b.Iz >= 1 && b.Iz <= 3));
            var path = g.RouteOut(g.NearestNode(0.5f, 0f, 4f), out _);
            Assert.NotNull(path);
            Assert.Equal(FloorKind.Ground, g[path![path.Count - 1]].Kind);
        }

        [Fact] public void StepOverMax_IsRefused()
        {
            var n = new List<FloorNode> { Node(0, 0, 0f, FloorKind.Ship), Node(1, 0, 0.6f, FloorKind.Ground) };
            var g = Build(n);
            Assert.Null(g.RouteOut(0, out var why));
            Assert.Equal(NoRouteReason.GroundUnreachable, why);
        }

        [Fact] public void ClosedWall_GivesGroundUnreachable()
        {
            var g = Build(StandardShip(), (a, b) => (a.Ix <= 9 && b.Ix >= 10 || b.Ix <= 9 && a.Ix >= 10));
            Assert.Null(g.RouteOut(g.NearestNode(1f, 0f, 1f), out var why));
            Assert.Equal(NoRouteReason.GroundUnreachable, why);
        }

        [Fact] public void NoGroundNodes_GivesNoGround()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 4, 0, 4, 0f, FloorKind.Ship);
            var g = Build(n);
            Assert.Null(g.RouteOut(0, out var why));
            Assert.Equal(NoRouteReason.NoGround, why);
        }

        [Fact] public void NoStartFloor_IsReported()
        {
            var g = Build(StandardShip(), DoorWall);
            Assert.Null(g.RouteOut(-1, out var why));
            Assert.Equal(NoRouteReason.NoStartFloor, why);
        }

        [Fact] public void NearestGroundEnd_IsChosen()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 20, 0, 0, 0f, FloorKind.Ship);
            n[1] = Node(1, 0, 0f, FloorKind.Ground);
            n[19] = Node(19, 0, 0f, FloorKind.Ground);
            var g = Build(n);
            var path = g.RouteOut(3, out _);
            Assert.Equal(1, g[path![path.Count - 1]].Ix);
            path = g.RouteOut(17, out _);
            Assert.Equal(19, g[path![path.Count - 1]].Ix);
        }

        /// <summary>Two decks: lower y=0, upper y=3, joined by a stair of 0.5 m steps along x at z=0.</summary>
        private static List<FloorNode> TwoDecks()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 9, 0, 9, 0f, FloorKind.Ship);
            Floor(n, 10, 19, 0, 9, 3f, FloorKind.Ship);
            for (int s = 1; s <= 5; s++) n.Add(Node(9 + s, -1, 0.5f * s, FloorKind.Ship));
            return n;
        }

        [Fact] public void TwoDecks_PathClimbsTheStairs()
        {
            var n = TwoDecks();
            // The decks do not touch (the wall), only the stair joins them.
            var g = new WalkGraph(Cell, 0.55f, n, (a, b) => Math.Abs(n[a].Y - n[b].Y) > 0.01f && n[a].Iz >= 0 && n[b].Iz >= 0);
            int lo = g.NearestNode(1f, 0f, 1f), hi = g.NearestNode(7f, 3f, 3f);
            Assert.NotEqual(lo, hi);
            var path = g.FindPath(lo, hi);
            Assert.NotNull(path);
            Assert.Equal(3f, g[path![path.Count - 1]].Y);
            float top = 0f;
            foreach (int i in path) top = Math.Max(top, g[i].Y);
            Assert.Equal(3f, top);
            Assert.Equal(2, g.DeckCount());
        }

        [Fact] public void Corners_KeepStairNodes_DropLevelStraightOnes()
        {
            var n = TwoDecks();
            var g = new WalkGraph(Cell, 0.55f, n, (a, b) => Math.Abs(n[a].Y - n[b].Y) > 0.01f && n[a].Iz >= 0 && n[b].Iz >= 0);
            var path = g.FindPath(g.NearestNode(1f, 0f, 1f), g.NearestNode(7f, 3f, 3f))!;
            var corners = g.Corners(path);
            Assert.True(corners.Count < path.Count);
            int stair = 0;
            foreach (var c in corners) if (c.z < 0f) stair++;
            Assert.Equal(5, stair);
        }

        [Fact] public void NearestNode_PicksTheDeckThePointIsOn()
        {
            var n = new List<FloorNode> { Node(2, 2, 0f, FloorKind.Ship), Node(2, 2, 3f, FloorKind.Ship) };
            var g = Build(n);
            Assert.Equal(0, g.NearestNode(1f, 0.1f, 1f));
            Assert.Equal(1, g.NearestNode(1f, 3.1f, 1f));
            Assert.Equal(1, g.NearestNode(1f, 2.9f, 1f));
        }

        [Fact] public void NearestNode_FarAway_ReturnsMinusOne() =>
            Assert.Equal(-1, Build(StandardShip()).NearestNode(50f, 0f, 50f));

        [Fact] public void Reachable_StaysOnItsDeck_WhenNotJoined()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 3, 0, 3, 0f, FloorKind.Ship);
            Floor(n, 0, 3, 0, 3, 3f, FloorKind.Ship);
            var g = Build(n);
            Assert.Equal(16, g.Reachable(0).Count);
        }

        [Fact] public void OneDeck_CountsOne()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 9, 0, 9, 0f, FloorKind.Ship);
            Assert.Equal(1, Build(n).DeckCount());
        }

        // ---- FloorFilter on a synthetic two-story layout ----

        private static (List<FloorNode> nodes, int stairFirst, int stairLast) TwoStory()
        {
            var n = new List<FloorNode>();
            Floor(n, 0, 19, 0, 15, 0f, FloorKind.Ship);                      // lower deck 10 x 8 m
            Floor(n, 0, 19, 27, 34, 5f, FloorKind.Ship);                     // upper deck 10 x 4 m
            for (int s = 0; s <= 10; s++) n.Add(Node(0, 16 + s, 0.45f * (s + 1), FloorKind.Ship)); // one-cell stair, 0.45 m rises
            for (int x = 0; x <= 19; x++) n.Add(Node(x, 35, 6f, FloorKind.Ship));  // rail
            for (int x = 0; x <= 19; x++) n.Add(Node(x, 36, 9f, FloorKind.Ship));  // ledge
            Floor(n, 0, 19, 0, 15, 10f, FloorKind.Ship);                     // roof
            Floor(n, 40, 45, 0, 5, 3f, FloorKind.Ship);                      // shelf, isolated
            for (int i = 0; i < n.Count; i++)
            {
                var f = n[i];
                f.Covered = f.Y < 9.5f && f.Iz != 35 && !(f.Ix >= 40);       // the roof and the rail have no ceiling
                if (f.Ix >= 40) f.Covered = true;
                n[i] = f;
            }
            return (n, 0, 0);
        }

        private static List<FloorNode> Filter(List<FloorNode> raw, out FilterStats stats) =>
            FloorFilter.Apply(raw, Cell, 0.55f, null, (1f, 0f, 1f), out stats);

        [Fact] public void Filter_DropsRailLedgeRoofAndShelf_KeepsDecksAndStairs()
        {
            var (raw, _, _) = TwoStory();
            var kept = Filter(raw, out var stats);
            Assert.DoesNotContain(kept, k => k.Iz == 35 || k.Iz == 36);                    // rail and ledge
            Assert.DoesNotContain(kept, k => k.Y >= 9.9f);                                  // roof
            Assert.DoesNotContain(kept, k => k.Ix >= 40);                                   // shelf
            Assert.Equal(20 * 16 + 20 * 8 + 11, kept.Count);
            Assert.Equal(40, stats.Thin);
            Assert.Equal(320, stats.Roof);
            Assert.Equal(36, stats.CutOff);
            Assert.Equal(kept.Count, stats.Kept);
        }

        [Fact] public void Filter_DeckCountIsTwo_AndPathGoesDownAndUpTheStair()
        {
            var (raw, _, _) = TwoStory();
            var kept = Filter(raw, out _);
            var g = Build(kept);
            Assert.Equal(2, g.DeckCount());
            int lo = g.NearestNode(1f, 0f, 1f), hi = g.NearestNode(5f, 5f, 15f);
            var up = g.FindPath(lo, hi);
            var down = g.FindPath(hi, lo);
            Assert.NotNull(up);
            Assert.NotNull(down);
            Assert.Equal(5f, g[up![up.Count - 1]].Y);
            Assert.Equal(0f, g[down![down.Count - 1]].Y);
        }

        [Fact] public void Filter_FloorNearOnAStair_ReturnsTheStairHeight_NotTheRailOrDeck()
        {
            var (raw, _, _) = TwoStory();
            var g = Build(Filter(raw, out _));
            // Stair cell s = 4 sits at 2.25 m.
            Assert.True(g.FloorNear(0f, 20 * Cell, 2.25f + 0.1f, 0.3f, out float y));
            Assert.Equal(2.25f, y, 3);
            // A rail-high probe over the upper deck has no floor in the map at that height.
            Assert.False(g.FloorNear(3f, 35 * Cell, 6f, 0.3f, out _));
            Assert.True(g.FloorNear(3f, 30 * Cell, 5.1f, 0.3f, out float deck));
            Assert.Equal(5f, deck, 3);
        }

        [Fact] public void Filter_ReturnNode_FromRoofOrRail_PicksANearbyFloorBelow()
        {
            var (raw, _, _) = TwoStory();
            var g = Build(Filter(raw, out _));
            int fromRoof = g.ReturnNode(5f, 10f, 2f);
            Assert.True(g[fromRoof].Y == 0f);
            int fromRail = g.ReturnNode(5f, 6f, 35 * Cell);
            Assert.Equal(5f, g[fromRail].Y);
            Assert.True(Math.Abs(g[fromRail].Z - 35 * Cell) < 2f);
        }

        [Fact] public void Filter_SafeNode_NeverReturnsTheStartNode_AndHonoursTheCheck()
        {
            var (raw, _, _) = TwoStory();
            var g = Build(Filter(raw, out _));
            int start = g.NearestNode(5f, 0f, 4f);
            var s = g[start];
            int safe = g.SafeNode(s.X, s.Y, s.Z, 0.3f, 0f, _ => true);
            Assert.NotEqual(start, safe);
            Assert.True(Math.Abs(g[safe].X - s.X) + Math.Abs(g[safe].Z - s.Z) >= 0.3f - 1e-3f);
            int far = g.SafeNode(s.X, s.Y, s.Z, 0.3f, 0f, n => n.Z > 6f);
            Assert.True(g[far].Z > 6f);
            Assert.Equal(-1, g.SafeNode(s.X, s.Y, s.Z, 0.3f, 0f, _ => false));
        }

        [Fact] public void Filter_VanillaOneFloorShip_KeepsEveryNode()
        {
            var raw = StandardShip();
            for (int i = 0; i < raw.Count; i++) { var f = raw[i]; f.Covered = f.Kind == FloorKind.Ship; raw[i] = f; }
            var kept = FloorFilter.Apply(raw, Cell, 0.55f, DoorWallNodes, (1f, 0f, 1f), out var stats);
            Assert.Equal(raw.Count, kept.Count);
            Assert.Equal(0, stats.Thin + stats.Roof + stats.CutOff);
            Assert.Equal(1, Build(kept, DoorWall).DeckCount());
        }

        private static bool DoorWallNodes(FloorNode a, FloorNode b) => DoorWall(a, b);

        [Fact] public void MinWidth_SkipsNarrowNodes_ButNeverBlocksAHugeSlime()
        {
            var (raw, _, _) = TwoStory();
            var g = Build(Filter(raw, out _));
            int lo = g.NearestNode(1f, 0f, 1f), hi = g.NearestNode(5f, 5f, 15f);
            Assert.NotNull(g.FindPath(lo, hi, 0.5f));
            Assert.NotNull(g.FindPath(lo, hi, 50f)); // clamped
        }

        [Fact] public void SteppedBuild_GivesTheSameGraphAsTheSyncBuild()
        {
            var raw = StandardShip();
            var sync = Build(raw, DoorWall);
            var g = WalkGraph.Unlinked(Cell, raw);
            var steps = g.Link(0.55f, (a, b) => DoorWall(raw[a], raw[b]));
            int yields = 0;
            while (steps.MoveNext()) yields++;
            Assert.Equal(sync.Count, g.Count);
            for (int i = 0; i < g.Count; i++) Assert.Equal(sync.Degree(i), g.Degree(i));
            Assert.True(yields >= 0);
        }

        [Fact] public void FilterJob_GivesTheSameResultAsApply()
        {
            var raw = StandardShip();
            var a = FloorFilter.Apply(raw, Cell, 0.55f, DoorWall, (1f, 0f, 1f), out var statsA);
            var job = new FloorFilter.Job(raw, Cell, 0.55f, DoorWall, (1f, 0f, 1f));
            var steps = job.Steps();
            int yields = 0;
            while (steps.MoveNext()) yields++;
            Assert.Equal(a.Count, job.Result.Count);
            Assert.Equal(statsA.CutOff, job.Stats.CutOff);
            Assert.Equal(statsA.Thin, job.Stats.Thin);
            Assert.True(yields >= 1);
        }

        [Fact] public void FindGroundBridge_MatchesABruteForceScan_OnARandomMap()
        {
            var rng = new Random(11);
            for (int round = 0; round < 20; round++)
            {
                var nodes = new List<FloorNode>();
                Floor(nodes, 0, 11, 0, 11, 0f, FloorKind.Ship);
                for (int k = 0; k < 60; k++)
                {
                    int x = rng.Next(-12, 30), z = rng.Next(-12, 30);
                    if (x >= 0 && x <= 11 && z >= 0 && z <= 11) continue;
                    nodes.Add(Node(x, z, (float)(rng.NextDouble() * 3.0 - 1.5), rng.Next(3) == 0 ? FloorKind.Link : FloorKind.Ground));
                }
                var g = Build(nodes);
                int start = g.NearestNode(2f, 0f, 2f);
                bool found = g.FindGroundBridge(start, 4f, 2f, out int from, out int gnd, out _, 3f);
                var reach = g.Reachable(start);
                float best = float.MaxValue;
                for (int a = 0; a < nodes.Count; a++)
                {
                    if (!reach.Contains(a) || nodes[a].Kind == FloorKind.Ground) continue;
                    for (int b = 0; b < nodes.Count; b++)
                    {
                        if (reach.Contains(b) || nodes[b].Kind != FloorKind.Ground) continue; // a link beside ground counts in the graph; here links stay apart from ground
                        float dx = nodes[a].X - nodes[b].X, dz = nodes[a].Z - nodes[b].Z;
                        float flat = (float)Math.Sqrt(dx * dx + dz * dz), dy = Math.Abs(nodes[a].Y - nodes[b].Y);
                        float limit = nodes[b].Y < nodes[a].Y ? 3f : 2f;
                        if (flat > 4f || dy > limit) continue;
                        best = Math.Min(best, flat + 2f * dy);
                    }
                }
                if (best < float.MaxValue) Assert.True(found);
                if (found && best < float.MaxValue)
                {
                    float dx = nodes[from].X - nodes[gnd].X, dz = nodes[from].Z - nodes[gnd].Z;
                    float cost = (float)Math.Sqrt(dx * dx + dz * dz) + 2f * Math.Abs(nodes[from].Y - nodes[gnd].Y);
                    Assert.True(cost <= best + 1e-4f); // links that join ground may do better than ground alone, never worse
                }
            }
        }

        [Fact] public void TwoStory_GroundAcrossAGap_BridgeGivesARouteFromEveryFloor()
        {
            var (raw, _, _) = TwoStory();
            var kept = Filter(raw, out _);
            // Ground 1.5 m beyond the lower deck edge (x = 9.5), 0.4 m lower, with no link between.
            for (int x = 23; x <= 26; x++) for (int z = 0; z <= 3; z++) kept.Add(Node(x, z, -0.4f, FloorKind.Ground));
            var g = Build(kept);
            int lower = g.NearestNode(1f, 0f, 1f), upper = g.NearestNode(5f, 5f, 15f);
            Assert.Null(g.RouteOut(lower, out var why));
            Assert.Equal(NoRouteReason.GroundUnreachable, why);
            Assert.False(g.FindGroundBridge(lower, 1f, 2f, out _, out _, out float nearest));
            Assert.True(nearest > 1f);
            Assert.True(g.FindGroundBridge(lower, 4f, 2f, out int from, out int gnd, out _));
            g.AddEdge(from, gnd);
            Assert.NotNull(g.RouteOut(lower, out _));
            Assert.NotNull(g.RouteOut(upper, out _)); // the stair joins the upper deck to the same bridge
        }

        [Fact] public void Stair_EveryStepIsAMapFloorWithinOneEdge_DownAndUp()
        {
            var (raw, _, _) = TwoStory();
            var g = Build(Filter(raw, out _));
            // Down: from the upper deck edge (y 5) the first stair cell is within one edge, then each step is.
            float y = 5f;
            for (int iz = 26; iz >= 16; iz--)
            {
                Assert.True(g.FloorNear(0f, iz * Cell, y, 0.7f, out float step), $"no floor at z cell {iz} from y {y}");
                Assert.True(Math.Abs(step - y) <= 0.55f);
                y = step;
            }
            Assert.True(g.FloorNear(0f, 15 * Cell, y, 0.7f, out float low));
            Assert.Equal(0f, low, 3);
            // Up: the same steps in the other direction.
            y = 0f;
            for (int iz = 16; iz <= 26; iz++)
            {
                Assert.True(g.FloorNear(0f, iz * Cell, y, 0.7f, out float step));
                y = step;
            }
            Assert.True(g.FloorNear(0f, 27 * Cell, y, 0.7f, out float top));
            Assert.Equal(5f, top, 3);
            // The stairwell next to the stair has no floor: a candidate there is refused.
            Assert.False(g.FloorNear(2f, 20 * Cell, 2.25f, 0.7f, out _));
        }
    }
}
