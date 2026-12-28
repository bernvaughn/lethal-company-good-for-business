using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>A Gordion-shaped probe: a dock at -2.7 round the ship with crates and rails over it, three steps to a porch at -1.6, open sea.</summary>
    public class GordionDockFixtureTests
    {
        private const float Dock = -2.7f;
        private const int Half = 30;

        private static ProbeHit H(float y) => new ProbeHit { Y = y, NormalY = 1f };

        // Dock x -20..20, z -20..20. Casino porch for x in [-20,-14] at z 2..6 reached by three steps at x -13,-12,-11? Steps rise toward -x.
        private static ProbeCell[] Make()
        {
            var cells = new ProbeCell[(Half * 2 + 1) * (Half * 2 + 1)];
            for (int iz = -Half; iz <= Half; iz++)
                for (int ix = -Half; ix <= Half; ix++)
                {
                    ProbeCell c;
                    if (ix < -20 || ix > 20 || iz < -20 || iz > 20) c = new ProbeCell { OpenSea = true };
                    else
                    {
                        c = new ProbeCell { Hit = true, Y = Dock, NormalY = 1f };
                        var alts = new System.Collections.Generic.List<ProbeHit> { H(Dock) };
                        // Crates 1.5 m tall at x 4..5, z 6..7; a rail 1.4 m over the dock along z = 12.
                        if (ix >= 4 && ix <= 5 && iz >= 6 && iz <= 7) alts.Add(H(Dock + 1.5f));
                        if (iz == 12) alts.Add(H(Dock + 1.4f));
                        // Three steps of 0.37 m at x = -13, -12, -11 (rising toward -x) and a porch at -1.6 for x <= -14.
                        if (iz >= 0 && iz <= 6)
                        {
                            if (ix == -11) alts[0] = H(Dock + 0.37f);
                            else if (ix == -12) alts[0] = H(Dock + 0.74f);
                            else if (ix == -13) alts[0] = H(Dock + 1.1f);
                            else if (ix <= -14 && ix >= -18) alts[0] = H(Dock + 1.1f);
                        }
                        c.Alts = alts.Count > 1 ? alts.ToArray() : null;
                        c.Y = alts[alts.Count - 1].Y; c.NormalY = 1f;
                    }
                    cells[ProbeGrid.CellIndex(Half, ix, iz)] = c;
                }
            return cells;
        }

        [Fact]
        public void DockAndStepsAreGroundWithCratesAbove()
        {
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, Make(), Dock);
            Assert.True(g.IsGround(0, 0, Dock));
            Assert.True(g.IsGround(4, 6, Dock)); // under/at the crate column: the dock wins when the crate is too high to step on
            Assert.True(g.IsGround(0, 12, Dock)); // under the rail
            Assert.True(g.IsGround(-12, 3));     // a step
            Assert.True(g.IsGround(-16, 3, Dock + 1.1f)); // the porch
            Assert.Equal(0, g.Stats.DroppedIsland);
        }

        [Fact]
        public void RouteFromTheRampToThePorchIsShort()
        {
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, Make(), Dock);
            Assert.True(g.Path(0f, 0f, -16f, 3f, out var corners));
            float len = 0f, px = 0f, pz = 0f;
            foreach (var (x, z) in corners) { len += (float)System.Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)); px = x; pz = z; }
            Assert.True(len < 25f, $"route {len:0.0} m");
        }

        [Fact]
        public void WalkNodeOnACrateTopCountsAsGround()
        {
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, Make(), Dock);
            Assert.False(g.IsGround(4, 6, Dock + 1.5f));                 // the picked height is the dock
            Assert.True(g.IsGroundAny(4, 6, Dock + 1.5f, 0.6f));         // the crate top the probe also saw
            Assert.False(g.IsGroundAny(4, 6, Dock + 4f, 0.6f));          // nothing at that height
            Assert.False(g.IsGroundAny(40, 40, Dock, 0.6f));             // open sea
        }

        [Fact]
        public void ForcedLadderTargetReachesThePorchFromTheProbeRoute()
        {
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, Make(), Dock);
            Assert.True(g.Path(-9f, 3f, -16f, 3f, out var corners));
            var c3 = new System.Collections.Generic.List<(float x, float y, float z)>();
            foreach (var (x, z) in corners) c3.Add((x, g.Nearest(x, z, 2f, out _, out var y, out _) ? y : Dock, z));
            c3.Add((-16f, Dock + 1.1f, 3f));
            var targets = LadderJump.ForcedTargets((-9f, Dock, 3f), c3, 8f);
            Assert.NotEmpty(targets);
            Assert.Contains(targets, t => t.y >= Dock + 1f); // a target up on the porch: the 1.1 m step
        }

        [Fact]
        public void ProbeRouteCornersUseProbeHeightsAndEndAtTheGoal()
        {
            var corners = new System.Collections.Generic.List<(float x, float z)> { (-12f, 3f), (-14f, 3f) };
            var list = LadderJump.ProbeRouteCorners((-9f, Dock, 3f), (-16f, Dock + 1.1f, 3f), corners,
                c => c.x > -13f ? Dock + 0.74f : (float?)null);
            Assert.Equal(4, list.Count);
            Assert.Equal(Dock + 0.74f, list[1].y, 2);          // probe height at the first corner
            Assert.Equal(Dock + 1.1f, list[2].y, 2);           // no probe height: the goal's height
            Assert.Equal((-16f, Dock + 1.1f, 3f), list[3]);    // the goal is the last corner
            var targets = LadderJump.ForcedTargets((-9f, Dock, 3f), list, 8f);
            Assert.NotEmpty(targets);
        }

        [Fact]
        public void ProbeRouteCornersFallBackToTheStraightLine()
        {
            var list = LadderJump.ProbeRouteCorners((0f, 0f, 0f), (5f, 1.1f, 0f), null, c => null);
            Assert.Equal(2, list.Count);
            Assert.Equal((5f, 1.1f, 0f), list[1]);
        }

        [Fact]
        public void NoOpenDockCellStandsHigherThanTheDock()
        {
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, Make(), Dock);
            for (int x = -8; x <= 8; x++)
                for (int z = -8; z <= 8; z++)
                    if (g.IsGround(x, z)) Assert.True(g.IsGround(x, z, Dock), $"({x},{z})");
        }

        [Fact]
        public void LowReferenceHeightWouldHaveHiddenTheDockButSeedFloorDoesNot()
        {
            // The seed floor comes from the real dock, not a landing point 2.3 m above it.
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, Make(), Dock);
            Assert.Equal(Dock, g.Stats.SeedY, 2);
            Assert.True(g.Count > 500);
        }

        [Fact]
        public void FixtureRoundTrips()
        {
            var d = new ProbeFixtureData { Half = Half, Cell = 1f, OriginX = 0f, OriginZ = 0f, SeedX = 0f, SeedZ = 0f, SeedFloorY = Dock, Cells = Make() };
            var text = ProbeFixture.Write(d);
            var back = ProbeFixture.Parse(text);
            Assert.Equal(d.Half, back.Half);
            var a = ProbeFixture.Build(d); var b = ProbeFixture.Build(back);
            Assert.Equal(a.Count, b.Count);
            Assert.Equal(a.IsGround(-16, 3), b.IsGround(-16, 3));
        }

        [Fact]
        public void FlatOldRuleWithSingleHitsIsUnchanged()
        {
            var cells = Make();
            for (int i = 0; i < cells.Length; i++) cells[i].Alts = null;
            var g = ProbeGrid.FromCells(Half, 1f, 0f, 0f, 0f, 0f, cells);
            Assert.True(g.Count > 0);
        }
    }
}
