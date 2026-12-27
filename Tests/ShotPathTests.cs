using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// A two-story ship, ship-local. A hall along x with the exit double door (1.6 m) in the west wall at z -6.5 and a walkway outside;
    /// three side rooms with 1.2 m inner doorways (one reached through another) and one north room; a stair along the hall's north side
    /// up to a deck over the east half of the hall, with a railing and an opening for the stair. Walk map cells are 0.5 m,
    /// built with FloorFilter and WalkGraph as the game does.
    /// </summary>
    internal sealed class TwoStoryShip
    {
        public const float Cell = 0.5f;
        public const float DeckY = 4.96f;
        public static readonly P3 HullMin = new P3(-10f, -1f, -14.5f), HullMax = new P3(6.5f, 9f, 0f);
        public const float HullTop = 8.5f;
        public const float DoorX = -7f, DoorZ = -6.5f;
        public static readonly P3 DeckSlabLo = new P3(0f, 4.66f, -8f), DeckSlabHi = new P3(6f, DeckY, -5f);

        public readonly List<(string name, P3 lo, P3 hi)> Boxes = new List<(string, P3, P3)>();
        public WalkGraph Graph = null!;
        public int Start, Exit;
        public ExitCrossingResult Crossing = null!;

        private readonly List<FloorNode> _raw = new List<FloorNode>();

        private void Wall(string n, float x0, float x1, float z0, float z1, float y0 = 0f, float y1 = 8.5f) => Boxes.Add((n, new P3(x0, y0, z0), new P3(x1, y1, z1)));
        private void ZWall(string n, float x0, float x1, float z) => Wall(n, x0, x1, z - 0.05f, z + 0.05f);
        private void XWall(string n, float x, float z0, float z1) => Wall(n, x - 0.05f, x + 0.05f, z0, z1);

        public static bool Inside(FloorNode n) => n.X > DoorX;

        public TwoStoryShip(bool sealedRoom = false)
        {
            // The exit wall with the doorway at z -7.3..-5.7 and a header.
            Wall("WestSouth", -7.05f, -6.95f, -14.2f, -7.3f);
            Wall("WestNorth", -7.05f, -6.95f, -5.7f, -0.8f);
            Wall("DoorHeader", -7.05f, -6.95f, -7.3f, -5.7f, 2.6f, 8.5f);
            Wall("HallEast", 5.95f, 6.05f, -8f, -5f);
            // Hall south wall, doorways to rooms S1 (x -4.1..-2.9) and S2 (x 1.9..3.1).
            ZWall("HallSouth1", -6.95f, -4.1f, -8f); ZWall("HallSouth2", -2.9f, 1.9f, -8f); ZWall("HallSouth3", 3.1f, 6.05f, -8f);
            // Hall north wall, doorway to N2 (x 1.9..3.1).
            ZWall("HallNorth1", -6.95f, 1.9f, -5f); ZWall("HallNorth2", 3.1f, 6.05f, -5f);
            // S1 and S3 behind it (doorway x -4.1..-2.9 in the wall between).
            XWall("S1West", -5.5f, -12f, -8f); XWall("S1East", -2f, -12f, -8f);
            ZWall("S1South1", -5.5f, -4.1f, -12f); ZWall("S1South2", -2.9f, -2f, -12f);
            XWall("S3West", -5.5f, -14f, -12f); XWall("S3East", -2f, -14f, -12f); ZWall("S3South", -5.5f, -2f, -14f);
            // S2 and N2.
            XWall("S2West", 1f, -12f, -8f); XWall("S2East", 4f, -12f, -8f); ZWall("S2South", 1f, 4f, -12f);
            XWall("N2West", 1f, -5f, -1f); XWall("N2East", 4f, -5f, -1f); ZWall("N2North", 1f, 4f, -1f);
            // The deck over the east half of the hall: slab and a railing along its west edge, open where the stair arrives.
            Boxes.Add(("DeckSlab", DeckSlabLo, DeckSlabHi));
            Boxes.Add(("DeckRail", new P3(-0.05f, DeckY, -8f), new P3(0.05f, DeckY + 1f, -6f)));

            Floor(-7f, 6f, -8f, -5f, 0f, true, skipStair: true);          // hall (not under the stair)
            Floor(-10f, -7f, -8f, -5f, 0f, false);                        // walkway outside
            Floor(-5.5f, -2f, -12f, -8f, 0f, true);                       // S1
            Floor(-5.5f, -2f, -14f, -12f, 0f, true);                      // S3
            Floor(1f, 4f, -12f, -8f, 0f, true);                           // S2
            Floor(1f, 4f, -5f, -1f, 0f, true);                            // N2
            Floor(0f, 6f, -8f, -5f, DeckY, true);                         // the deck
            for (int k = 0; k < 11; k++)                                  // the stair, x -5.25..-0.25, 0.45 m a step
                foreach (float z in new[] { -5.75f, -5.25f }) AddNode(-5.25f + 0.5f * k, 0.45f * (k + 1), z, true);
            if (sealedRoom)
            {
                // A closed room with no doorway, beside S2.
                XWall("VaultWest", 4.5f, -12f, -8.6f); XWall("VaultEast", 6f, -12f, -8.6f); ZWall("VaultSouth", 4.5f, 6f, -12f); ZWall("VaultNorth", 4.5f, 6f, -8.6f);
                Floor(4.5f, 6f, -12f, -8.6f, 0f, true);
            }

            var wallsOnly = Boxes.Where(b => b.name != "DeckSlab").ToList();
            var kept = _raw.Where(n => !NearWall(n, wallsOnly)).ToList();
            var start = (-4.5f, 0f, DoorZ);
            List<FloorNode> list = sealedRoom ? kept : FloorFilter.Apply(kept, Cell, 0.55f, (a, b) => Line(a, b), start, out _);
            Graph = new WalkGraph(Cell, 0.55f, list, (a, b) => Line(list[a], list[b]));
            Start = Graph.NearestNode(start.Item1, start.Item2 + 0.1f, start.Item3, 2f);
            Crossing = ExitCrossing.Find(Graph, Start, Inside);
            Exit = Crossing.ExitNode;
        }

        private static bool NearWall(FloorNode n, List<(string name, P3 lo, P3 hi)> walls)
        {
            foreach (var (_, lo, hi) in walls)
            {
                if (n.Y + 0.3f < lo.Y || n.Y + 0.3f > hi.Y) continue;
                float dx = Math.Max(Math.Max(lo.X - n.X, n.X - hi.X), 0f), dz = Math.Max(Math.Max(lo.Z - n.Z, n.Z - hi.Z), 0f);
                if (Math.Sqrt(dx * dx + dz * dz) < 0.1f) return true;
            }
            return false;
        }

        private bool Line(FloorNode a, FloorNode b)
        {
            float y = Math.Max(a.Y, b.Y) + 0.3f;
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f, x = a.X + (b.X - a.X) * t, z = a.Z + (b.Z - a.Z) * t;
                foreach (var (_, lo, hi) in Boxes)
                    if (x >= lo.X && x <= hi.X && y >= lo.Y && y <= hi.Y && z >= lo.Z && z <= hi.Z) return true;
            }
            return false;
        }

        private void Floor(float x0, float x1, float z0, float z1, float y, bool covered, bool skipStair = false)
        {
            for (float x = x0 + 0.25f; x < x1; x += Cell)
                for (float z = z0 + 0.25f; z < z1; z += Cell)
                {
                    if (skipStair && x < 0f && z > -6f) continue;
                    AddNode(x, y, z, covered);
                }
        }

        private void AddNode(float x, float y, float z, bool covered) =>
            _raw.Add(new FloorNode { Ix = (int)Math.Floor(x / Cell), Iz = (int)Math.Floor(z / Cell), X = x, Y = y, Z = z, Kind = FloorKind.Ship, Covered = covered });

        /// <summary>The game's sphere sweep, as boxes: the path point is lifted by radius + 0.1 and a box is grown by the radius.</summary>
        public Func<P3, P3, float, int, ShotBlocker?> World()
        {
            return (a, b, r, leg) =>
            {
                float lift = r + 0.1f;
                int n = Math.Max(2, (int)(P3.Distance(a, b) / 0.05f));
                for (int i = 0; i <= n; i++)
                {
                    var p = P3.Lerp(a, b, i / (float)n);
                    p = new P3(p.X, p.Y + lift, p.Z);
                    foreach (var (name, lo, hi) in Boxes)
                        if (p.X > lo.X - r && p.X < hi.X + r && p.Y > lo.Y - r && p.Y < hi.Y + r && p.Z > lo.Z - r && p.Z < hi.Z + r)
                            return new ShotBlocker(name, "Room", p);
                }
                return null;
            };
        }

        /// <summary>A ray along the flat direction (dx, dz) from a point at height y: the distance to the nearest wall box, or null.</summary>
        public float? Ray(float x, float y, float z, float dx, float dz)
        {
            float? best = null;
            foreach (var (name, lo, hi) in Boxes)
            {
                if (y < lo.Y || y > hi.Y || name == "DeckSlab") continue;
                float t0 = 0f, t1 = 100f;
                if (!Clip(x, dx, lo.X, hi.X, ref t0, ref t1) || !Clip(z, dz, lo.Z, hi.Z, ref t0, ref t1)) continue;
                if (t0 > 0.05f && (best == null || t0 < best)) best = t0;
            }
            return best;
        }

        private static bool Clip(float p, float d, float lo, float hi, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-6f) return p >= lo && p <= hi;
            float a = (lo - p) / d, b = (hi - p) / d;
            if (a > b) { var s = a; a = b; b = s; }
            t0 = Math.Max(t0, a); t1 = Math.Min(t1, b);
            return t0 <= t1;
        }

        /// <summary>The doorway the game measures: the crossing, the narrowest jamb gap at three heights, the sanity rules.</summary>
        public ShotDoorway Doorway(out string? rejected)
        {
            var c = Crossing;
            float lx = -c.DirZ, lz = c.DirX;
            var hits = new List<(float, float)>();
            foreach (float h in new[] { 0.5f, 1f, 1.5f })
            {
                var l = Ray(c.Point.X, h, c.Point.Z, -lx, -lz);
                var r = Ray(c.Point.X, h, c.Point.Z, lx, lz);
                if (l.HasValue && r.HasValue) hits.Add((l.Value, r.Value));
            }
            bool ok = ExitRules.Narrowest(hits, out float gap, out float off);
            rejected = ok ? ExitRules.Check(gap, Math.Abs(off), 1f) : "no jamb hit";
            float cx = c.Point.X, cz = c.Point.Z, half = ExitRules.DefaultHalfWidth;
            if (rejected == null) { cx += lx * off; cz += lz * off; half = gap * 0.5f; }
            return new ShotDoorway(new P3(cx, c.Point.Y + 1f, cz), c.DirX, c.DirZ, half, c.Point.Y, c.Point.Y + 2.6f);
        }

        public IEnumerable<int> InsideNodes() => Enumerable.Range(0, Graph.Count).Where(i => Inside(Graph[i]));
    }

    public class ShotPathTests
    {
        private static readonly TwoStoryShip Ship = new TwoStoryShip();
        private const float R = 0.3f;

        private static ShotRouteResult Plan(TwoStoryShip ship, int node, int slot = 0, ShotDoorway? doorway = null)
        {
            var door = doorway ?? ship.Doorway(out _);
            var n = ship.Graph[node];
            var start = new P3(n.X, n.Y, n.Z);
            var path = ship.Graph.FindPath(node, ship.Exit);
            var corners = path == null ? new List<P3>() : ship.Graph.Corners(path).Select(c => new P3(c.x, c.y, c.z)).ToList();
            var widths = path == null ? new List<float>() : path.Select(i => ship.Graph[i].Width).ToList();
            var (dx, dz, ex) = ShotRoute.Spread(slot, door.NormalX, door.NormalZ);
            var target = new P3(door.Centre.X + dx * (6f + ex), 0f, door.Centre.Z + dz * (6f + ex));
            return ShotPath.Plan(start, corners, door, target, false, 0.4f, R, true, TwoStoryShip.HullMin, TwoStoryShip.HullMax, TwoStoryShip.HullTop,
                ship.World(), widths.Count > 0 ? ShotPath.CountDoorways(widths) : 1);
        }

        [Fact]
        public void TheExitCrossingIsTheRealDoorAndPointsOut()
        {
            Assert.True(Ship.Crossing.Found, Ship.Crossing.Why);
            Assert.Equal(TwoStoryShip.DoorX, Ship.Crossing.Point.X, 1);
            Assert.True(Math.Abs(Ship.Crossing.Point.Z - TwoStoryShip.DoorZ) <= 0.5f);
            Assert.True(Ship.Crossing.DirX < -0.9f);
        }

        [Fact]
        public void TheDoorwayIsTheMeasuredGapAndNotTheBoxAroundTheDoor()
        {
            var d = Ship.Doorway(out var rejected);
            Assert.Null(rejected);
            Assert.InRange(d.HalfWidth * 2f, 1.4f, 1.8f);
            Assert.True(Math.Abs(d.Centre.Z - TwoStoryShip.DoorZ) < 0.1f, $"centre z {d.Centre.Z}");
            Assert.True(Math.Abs(d.Centre.X - TwoStoryShip.DoorX) < 0.6f);
            Assert.True(d.NormalX < -0.9f);
        }

        [Fact]
        public void EveryWalkableNodeInsideTheShipFindsARouteOut()
        {
            int count = 0;
            var world = Ship.World();
            foreach (int node in Ship.InsideNodes())
            {
                var n = Ship.Graph[node];
                var r = Plan(Ship, node, node % 11);
                Assert.True(r.Ok, $"node ({n.X}, {n.Y}, {n.Z}): {r.Describe()}");
                Assert.True(r.DoorwaysPassed >= 1);
                Assert.Equal(r.Points.Count - 1, r.Segments);
                // No inside segment is blocked at the thin radius, none is inside the deck slab or under the lower floor.
                for (int s = 1; s <= r.DoorIndex; s++)
                {
                    var samples = DoorShot.ArcPoints(r.Points[s - 1], r.Points[s], s == 1 ? r.FirstPeak : 0f, 12);
                    for (int i = 0; i < samples.Count; i++)
                    {
                        var p = samples[i];
                        Assert.True(p.Y > -0.5f, $"node ({n.X}, {n.Y}, {n.Z}) goes under the floor");
                        bool inSlab = p.X > TwoStoryShip.DeckSlabLo.X && p.X < TwoStoryShip.DeckSlabHi.X && p.Z > TwoStoryShip.DeckSlabLo.Z && p.Z < TwoStoryShip.DeckSlabHi.Z
                            && p.Y + 0.4f > TwoStoryShip.DeckSlabLo.Y && p.Y < TwoStoryShip.DeckSlabHi.Y - 0.1f;
                        Assert.False(inSlab, $"node ({n.X}, {n.Y}, {n.Z}) goes through the deck slab at ({p.X}, {p.Y}, {p.Z})");
                        if (i > 0) Assert.Null(world(samples[i - 1], p, ShotPath.NarrowRadius, 1));
                    }
                }
                count++;
            }
            Assert.True(count > 150, $"only {count} nodes");
        }

        [Fact]
        public void FromAnInnerRoomTheShotPassesTheInnerDoorway()
        {
            // S3 is behind S1: the route goes S3 -> S1 -> hall -> exit. (The count of doorways comes from node widths, which the
            // floor filter measures without walls, so only "at least the exit" is asserted here.)
            int s3 = Ship.Graph.NearestNode(-3.75f, 0.1f, -13.25f, 1f);
            var r = Plan(Ship, s3);
            Assert.True(r.Ok, r.Describe());
            Assert.True(r.DoorwaysPassed >= 1);
            Assert.True(r.Segments >= 4, $"{r.Segments} segments");
            // The flight crosses both inner doorways (x -4.1..-2.9): it is at those z values only inside the gap.
            var line = new List<P3>();
            for (int i = 1; i <= r.DoorIndex; i++) line.AddRange(DoorShot.ArcPoints(r.Points[i - 1], r.Points[i], 0f, 40));
            foreach (float wallZ in new[] { -12f, -8f })
            {
                var at = line.Where(p => Math.Abs(p.Z - wallZ) < 0.05f).ToList();
                Assert.NotEmpty(at);
                Assert.All(at, p => Assert.InRange(p.X, -4.1f, -2.9f));
            }
        }

        [Fact]
        public void FromTheDeckTheShotGoesDownTheStairOpeningAndNeverThroughTheSlab()
        {
            int deck = Ship.Graph.NearestNode(3.25f, TwoStoryShip.DeckY + 0.1f, -6.75f, 1f);
            Assert.True(Ship.Graph[deck].Y > 4f);
            var r = Plan(Ship, deck);
            Assert.True(r.Ok, r.Describe());
            // It reaches the stair top, then the lower floor, in that order.
            int top = r.Points.FindIndex(p => p.X < 0.3f && p.Y > 4.4f);
            int low = r.Points.FindIndex(p => p.Y < 0.5f);
            Assert.True(top >= 0 && low > top, $"top {top} low {low}");
            Assert.All(r.Points.Take(r.DoorIndex + 1), p => Assert.True(p.Y > -0.5f));
        }

        [Fact]
        public void TheOutsideLegGoesStraightOutAndClearsTheHull()
        {
            int hall = Ship.Graph.NearestNode(-3.25f, 0.1f, -6.75f, 1f);
            var r = Plan(Ship, hall);
            Assert.True(r.Ok, r.Describe());
            var d = Ship.Doorway(out _);
            var dpt = r.Points[r.DoorIndex];
            var outPt = r.Points[r.DoorIndex + 1];
            Assert.Equal(d.Centre.Z, outPt.Z, 3);                       // along the normal, no sideways drift
            Assert.True(outPt.X < TwoStoryShip.HullMin.X, $"out point x {outPt.X}");
            Assert.True(r.Points[r.Points.Count - 1].X < TwoStoryShip.HullMin.X);
            Assert.True(outPt.X < dpt.X);
        }

        [Fact]
        public void EachSlotLeavesTowardItsOwnTarget()
        {
            int hall = Ship.Graph.NearestNode(-3.25f, 0.1f, -6.75f, 1f);
            var ends = Enumerable.Range(0, 11).Select(slot => Plan(Ship, hall, slot)).ToList();
            Assert.All(ends, r => Assert.True(r.Ok, r.Describe()));
            var targets = ends.Select(r => r.Points[r.Points.Count - 1]).ToList();
            for (int i = 0; i < targets.Count; i++)
                for (int j = i + 1; j < targets.Count; j++)
                    Assert.True(P3.Distance(targets[i], targets[j]) >= 1f, $"slots {i} and {j}");
        }

        [Fact]
        public void ASealedRoomHasNoRouteAndTheStraightWayNamesTheWall()
        {
            var sealedShip = new TwoStoryShip(sealedRoom: true);
            int vault = sealedShip.Graph.NearestNode(5.25f, 0.1f, -10f, 1f);
            Assert.True(vault >= 0);
            Assert.Null(sealedShip.Graph.FindPath(vault, sealedShip.Exit));   // the game falls back and logs "no walk route"
            var r = Plan(sealedShip, vault);                                    // with no corners the straight try fails on the wall
            Assert.False(r.Ok);
            Assert.Equal(1, r.FailLeg);
            Assert.True(r.Hit.HasValue || r.Reason.Length > 0);
        }

        [Fact]
        public void TheOldDoorBoxMeasureWouldHaveBeenRejected()
        {
            var c = Ship.Crossing;
            // 6.24 m wide, centred 4.4 m to one side of the crossing, as the play test log measured it.
            Assert.NotNull(ExitRules.Check(6.24f, 4.41f, 0.5f));
            Assert.True(c.Found);
        }
    }
}
