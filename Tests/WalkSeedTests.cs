using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class WalkSeedTests
    {
        private const float Cell = 0.5f;
        private const float Step = 0.6f;

        private static FloorNode N(int ix, int iz, float y, FloorKind k, bool covered = false) =>
            new FloorNode { Ix = ix, Iz = iz, X = (ix + 0.5f) * Cell, Y = y, Z = (iz + 0.5f) * Cell, Kind = k, Covered = covered };

        // Covered deck 50 x 50 nodes at y 0 (x, z in [-12.5, 12.5]); hull-bottom pocket 6 x 6 at y -1.5 under the door at (-5.5, -6.65);
        // dock ground at y -2.2 on the far side, 20 m from the pocket, not joined to the deck.
        private static List<FloorNode> Gordion(out int deck)
        {
            var l = new List<FloorNode>();
            for (int ix = -25; ix < 25; ix++) for (int iz = -25; iz < 25; iz++) l.Add(N(ix, iz, 0f, FloorKind.Ship, true));
            deck = l.Count;
            for (int ix = -14; ix < -8; ix++) for (int iz = -16; iz < -10; iz++) l.Add(N(ix, iz, -1.5f, FloorKind.Ship));
            for (int ix = 40; ix < 60; ix++) for (int iz = -10; iz < 10; iz++) l.Add(N(ix, iz, -2.2f, FloorKind.Ground));
            return l;
        }

        [Fact]
        public void NearestNodeSeedAtTheWrongFloorKeepsOnlyThePocket()
        {
            var raw = Gordion(out _);
            // The old rule: the seed is the node nearest the point, which is the pocket under the deck.
            var kept = FloorFilter.Apply(raw, Cell, Step, null, null, out var stats);
            // With no start the covered deck stays; the failure needs the start at the wrong floor.
            Assert.True(stats.CutOff < 50);
            var g = new WalkGraph(Cell, Step, raw, (a, b) => false);
            int old = g.NearestNode(-5.5f, -1.4f, -6.65f, 2f);
            Assert.Equal(-1.5f, g[old].Y);
            Assert.DoesNotContain(0, g.Reachable(old));
        }

        [Fact]
        public void SeedAtTheWrongFloorStillKeepsTheDeck()
        {
            var raw = Gordion(out int deck);
            var kept = FloorFilter.Apply(raw, Cell, Step, null, (-5.5f, -1.5f, -6.65f), out var stats);
            int ship = 0;
            foreach (var n in kept) if (n.Kind == FloorKind.Ship && n.Covered) ship++;
            Assert.Equal(deck, ship);
            Assert.True(stats.CutOff <= 36);
        }

        [Fact]
        public void PickChoosesTheCoveredComponent()
        {
            var raw = Gordion(out _);
            var g = new WalkGraph(Cell, Step, raw, (a, b) => false);
            int s = WalkSeed.Pick(g, -5.5f, -1.4f, -6.65f);
            Assert.True(g[s].Covered);
        }

        [Fact]
        public void PickFallsBackToNearestWithoutCoveredNodes()
        {
            var raw = new List<FloorNode>();
            for (int ix = 0; ix < 4; ix++) for (int iz = 0; iz < 4; iz++) raw.Add(N(ix, iz, 0f, FloorKind.Ship));
            var g = new WalkGraph(Cell, Step, raw, (a, b) => false);
            Assert.Equal(g.NearestNode(1f, 0.1f, 1f, 2f), WalkSeed.Pick(g, 1f, 0.1f, 1f));
        }

        [Fact]
        public void BridgeReachesLinkJoinedToGroundWithAnOverTwoMetreDrop()
        {
            var raw = new List<FloorNode>();
            for (int ix = 0; ix < 6; ix++) for (int iz = 0; iz < 6; iz++) raw.Add(N(ix, iz, 0f, FloorKind.Ship, true));
            for (int ix = 8; ix < 14; ix++) for (int iz = 0; iz < 6; iz++) raw.Add(N(ix, iz, -2.5f, ix < 10 ? FloorKind.Link : FloorKind.Ground));
            var g = new WalkGraph(Cell, Step, raw, (a, b) => false);
            Assert.False(g.FindGroundBridge(0, 4f, 2f, out _, out _, out _));
            Assert.True(g.FindGroundBridge(0, 4f, 2f, out int from, out int to, out _, 3f));
            Assert.Equal(FloorKind.Ship, g[from].Kind);
            Assert.Equal(-2.5f, g[to].Y);
        }

        [Fact]
        public void BridgeRefusesTheSameGapUpward()
        {
            var raw = new List<FloorNode>();
            for (int ix = 0; ix < 6; ix++) for (int iz = 0; iz < 6; iz++) raw.Add(N(ix, iz, -2.5f, FloorKind.Ship, true));
            for (int ix = 8; ix < 14; ix++) for (int iz = 0; iz < 6; iz++) raw.Add(N(ix, iz, 0f, FloorKind.Ground));
            var g = new WalkGraph(Cell, Step, raw, (a, b) => false);
            Assert.False(g.FindGroundBridge(0, 4f, 2f, out _, out _, out _, 3f));
        }

        [Fact]
        public void MapHealthWarnsOnGordionNumbers()
        {
            Assert.NotNull(WalkMapHealth.Check(4044, 36, 446, 4 * 3763, true));
            Assert.NotNull(WalkMapHealth.Check(2559, 2559, 446, 4 * 3763, true));
            Assert.Null(WalkMapHealth.Check(2559, 2528, 4463, 4463, true));
            Assert.Null(WalkMapHealth.Check(2559, 2528, 100, 4463, false));
        }

        [Fact]
        public void RoofTallyWarnsAboveThree()
        {
            var t = new RoofTally();
            for (int i = 0; i < 120; i++) t.Add(SpotRefusal.NoGround);
            for (int i = 0; i < 11; i++) t.Add(SpotRefusal.HopNoStartFloor);
            Assert.True(RoofTally.ShouldWarn(31));
            Assert.False(RoofTally.ShouldWarn(3));
            Assert.Contains("31 slimes above the roof", t.Warning(31));
            Assert.Contains("no ground 120", t.Warning(31));
            Assert.Contains("hop start floor 11", t.Warning(31));
        }

        [Fact]
        public void FirstRoofRetryComesAfterTwoSecondsThenEveryTen()
        {
            Assert.Equal(2f, RoofRetry.Delay(0));
            Assert.Equal(10f, RoofRetry.Delay(1));
            Assert.Equal(10f, RoofRetry.Delay(5));
        }

        [Fact]
        public void RoofRetryIsDueEveryTenSeconds()
        {
            Assert.False(RoofRetry.Due(19.9f, 10f));
            Assert.True(RoofRetry.Due(20f, 10f));
        }
    }
}
