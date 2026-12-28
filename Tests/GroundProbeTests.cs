using GoodForBusiness.Logic;
using System;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GroundProbeTests
    {
        private static ProbeCell Dock(float y = 0f) => new ProbeCell { Hit = true, Y = y, NormalY = 1f };

        // Dock over x in [-10, 10], z in [-10, 10]. Water for x > 10.
        private static ProbeGrid Flat(System.Func<int, int, ProbeCell>? over = null) =>
            ProbeGrid.Build(20, 1f, 0f, 0f, 0f, 0f, (ix, iz) =>
            {
                if (over != null) { var o = over(ix, iz); if (o.Hit || o.Water || o.KeepOut) return o; }
                if (ix > 10) return new ProbeCell { Hit = true, Y = -3f, NormalY = 1f, Water = true };
                if (ix < -10 || iz < -10 || iz > 10) return default;
                return Dock();
            });

        [Fact]
        public void FromCells_GivesTheSameGridAsBuild()
        {
            ProbeCell Sample(int ix, int iz) => ix > 10 ? new ProbeCell { Hit = true, Y = -3f, NormalY = 1f, Water = true }
                : ix < -10 || iz < -10 || iz > 10 ? default : Dock();
            var built = ProbeGrid.Build(20, 1f, 0f, 0f, 0f, 0f, Sample);
            var cells = new ProbeCell[41 * 41];
            for (int iz = -20; iz <= 20; iz++)
                for (int ix = -20; ix <= 20; ix++) cells[ProbeGrid.CellIndex(20, ix, iz)] = Sample(ix, iz);
            var from = ProbeGrid.FromCells(20, 1f, 0f, 0f, 0f, 0f, cells);
            Assert.Equal(built.Count, from.Count);
            Assert.Equal(built.Stats.DroppedEdge, from.Stats.DroppedEdge);
            for (float x = -20f; x <= 20f; x += 1f)
                for (float z = -20f; z <= 20f; z += 1f) Assert.Equal(built.IsGround(x, z), from.IsGround(x, z));
        }

        [Fact]
        public void FlatDockIsGroundAwayFromEdge()
        {
            var g = Flat();
            Assert.True(g.IsGround(0, 0));
            Assert.True(g.IsGround(8, 0));
        }

        [Fact]
        public void EdgeBandNextToWaterIsDropped()
        {
            var g = Flat();
            Assert.False(g.IsGround(10, 0));
            Assert.False(g.IsGround(9, 0));
            Assert.False(g.IsGround(11, 0)); // water itself
        }

        [Fact]
        public void EdgeBandNextToNoSurfaceIsDropped()
        {
            var g = Flat();
            Assert.False(g.IsGround(-10, 0));
            Assert.False(g.IsGround(-9, 0));
            Assert.True(g.IsGround(-7, 0));
        }

        [Fact]
        public void BigDropIsAnEdge()
        {
            var g = Flat((ix, iz) => ix >= 0 && iz < -3 ? Dock(-3f) : default);
            Assert.False(g.IsGround(0, -2)); // dock edge above a cliff
            Assert.True(g.IsGround(0, 4));
        }

        [Fact]
        public void KeepOutIsNotGroundButMakesNoEdge()
        {
            var g = Flat((ix, iz) => Math.Abs(ix) <= 1 && Math.Abs(iz) <= 1 ? new ProbeCell { Hit = true, Y = 0f, NormalY = 1f, KeepOut = true } : default);
            Assert.False(g.IsGround(0, 0));
            Assert.True(g.IsGround(3, 0));
            Assert.True(g.IsGround(2, 2));
        }

        [Fact]
        public void SteepSlopeIsDropped()
        {
            var g = Flat((ix, iz) => ix == 4 && iz == 4 ? new ProbeCell { Hit = true, Y = 0f, NormalY = 0.5f } : default);
            Assert.False(g.IsGround(4, 4));
            Assert.Equal(1, g.Stats.DroppedSlope);
        }

        [Fact]
        public void StepTooHighSplitsGround()
        {
            // A 1 m tall platform on the right half is not joined by 0.6 m steps.
            var g = Flat((ix, iz) => ix >= 3 && ix <= 9 ? Dock(0.9f) : default);
            Assert.True(g.IsGround(0, 0));
            Assert.False(g.IsGround(6, 0));
            Assert.True(g.Stats.DroppedIsland > 0);
        }

        [Fact]
        public void StairsOfLowRiseJoinTwoLevels()
        {
            // A dock level 1.2 m up, reached by steps of 0.3 m (one per cell): one walkable piece.
            var g = Flat((ix, iz) => ix >= 2 && ix <= 9 ? Dock(Math.Min(1.2f, (ix - 1) * 0.3f)) : default);
            Assert.True(g.IsGround(0, 0));
            Assert.True(g.IsGround(7, 0));
            Assert.Equal(0, g.Stats.DroppedIsland);
        }

        [Fact]
        public void LowerLevelBesideAStairIsNotAnEdge()
        {
            // A 1.2 m lower neighbour 1.5 m away is a stair, not a cliff (0.8 per metre): the upper cell stays ground.
            var g = Flat((ix, iz) => ix >= 3 ? Dock(-1.2f) : default);
            Assert.True(g.IsGround(1, 0));
        }

        [Fact]
        public void SlopeOfThreeQuartersIsWalkable()
        {
            var g = Flat((ix, iz) => ix == 4 && iz == 4 ? new ProbeCell { Hit = true, Y = 0f, NormalY = 0.75f } : default);
            Assert.True(g.IsGround(4, 4));
            Assert.Equal(0, g.Stats.DroppedSlope);
        }

        [Fact]
        public void FarBelowIsMeasuredFromTheSeedHeight()
        {
            // The whole dock is 10 m up. Nothing on it is far below the seed; a pit 6 m under it is.
            var g = ProbeGrid.Build(20, 1f, 0f, 0f, 0f, 0f, (ix, iz) =>
                Math.Abs(ix) > 10 || Math.Abs(iz) > 10 ? new ProbeCell { OpenSea = true } : iz > 6 ? Dock(4f) : Dock(10f));
            Assert.Equal(10f, g.Stats.SeedY);
            Assert.True(g.Stats.FarBelow > 0);
            Assert.True(g.IsGround(0, 0));
            Assert.True(g.Stats.NoHit > 0);
        }

        [Fact]
        public void IslandNotJoinedToSeedIsDropped()
        {
            var g = ProbeGrid.Build(20, 1f, 0f, 0f, 0f, 0f, (ix, iz) =>
                Math.Abs(ix) <= 6 && Math.Abs(iz) <= 6 ? Dock() : Math.Abs(ix - 15) <= 3 && Math.Abs(iz) <= 3 ? Dock() : default);
            Assert.True(g.IsGround(0, 0));
            Assert.False(g.IsGround(15, 0));
        }

        [Fact]
        public void NoSeedNearGivesNoGround()
        {
            var g = ProbeGrid.Build(20, 1f, 0f, 0f, 18f, 18f, (ix, iz) => Math.Abs(ix) <= 6 && Math.Abs(iz) <= 6 ? Dock() : default);
            Assert.Equal(0, g.Count);
        }

        [Fact]
        public void NearestFindsTheClosestGroundCell()
        {
            var g = Flat();
            Assert.True(g.Nearest(9.8f, 0f, 4f, out var x, out var y, out var z));
            Assert.Equal(8f, x);
            Assert.Equal(0f, z);
            Assert.Equal(0f, y);
            Assert.False(g.Nearest(15f, 0f, 2f, out _, out _, out _));
        }

        [Fact]
        public void PathGoesAroundAKeepOutBlock()
        {
            var g = Flat((ix, iz) => ix == 0 && iz >= -6 && iz <= 6 ? new ProbeCell { Hit = true, Y = 0f, NormalY = 1f, KeepOut = true } : default);
            Assert.True(g.Path(-5, 0, 5, 0, out var corners));
            Assert.Equal((5f, 0f), corners[corners.Count - 1]);
            Assert.True(corners.Count >= 2);
            foreach (var c in corners.GetRange(0, corners.Count - 1)) Assert.True(g.IsGround(c.x, c.z));
        }

        [Fact]
        public void PathFailsAcrossAGap()
        {
            var g = Flat((ix, iz) => ix == 0 ? default : default);
            Assert.False(g.Path(-5, 0, 15, 0, out _));
        }

        [Fact]
        public void NoHitSeaCellsCountAsOpenSea()
        {
            var g = ProbeGrid.Build(20, 1f, 0f, 0f, 0f, 0f, (ix, iz) =>
            {
                if (ix < -10 || ix > 10 || iz < -10 || iz > 10) return new ProbeCell { OpenSea = true };
                return Dock();
            });
            Assert.True(g.Stats.OpenSea > 0);
            Assert.Equal(0, g.Stats.WaterTrigger);
            Assert.Equal(g.Stats.OpenSea, g.Stats.Water);
            Assert.True(g.IsGround(0, 0));
        }

        [Fact]
        public void WaterTriggerCellsAreCountedSeparately()
        {
            var g = Flat();
            Assert.True(g.Stats.WaterTrigger > 0);
            Assert.Equal(g.Stats.DroppedWater, g.Stats.WaterTrigger);
        }
    }
}
