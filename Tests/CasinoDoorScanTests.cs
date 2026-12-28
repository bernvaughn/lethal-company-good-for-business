using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoDoorScanTests
    {
        // Cells of 0.5 m. Interior x 0..20, z 0..12 (world), floor at -1.6. A solid front wall on the line z = 0
        // with a 3 m gap at x 4..7 (the doorway, far from the middle of the wall). The grid reaches 4 m round.
        private const float Cell = 0.5f, Ox = -4f, Oz = -4f, Floor = -1.6f;
        private const int Nx = 56, Nz = 40;

        private static (float[] floor, bool[] inside) Grid()
        {
            var floor = new float[Nx * Nz];
            var inside = new bool[Nx * Nz];
            for (int iz = 0; iz < Nz; iz++)
                for (int ix = 0; ix < Nx; ix++)
                {
                    float x = Ox + ix * Cell, z = Oz + iz * Cell;
                    floor[iz * Nx + ix] = Floor;
                    inside[iz * Nx + ix] = x >= 0f && x <= 20f && z >= 0f && z <= 12f;
                }
            return (floor, inside);
        }

        // Walls all round: no walk from an inside cell to an outside one, except through gaps in the front wall (z = 0).
        private static Func<int, int, int, int, bool> Walls(bool[] inside, params (float from, float to)[] gaps) => (ax, az, bx, bz) =>
        {
            if (inside[az * Nx + ax] == inside[bz * Nx + bx]) return true;
            float x = Ox + ax * Cell, z = Oz + Math.Min(az, bz) * Cell;
            if (Math.Abs(z - -0.5f) > 0.01f) return false; // not the front wall
            foreach (var g in gaps) if (x >= g.from && x <= g.to) return true;
            return false;
        };

        [Fact]
        public void FindsTheSideGapInASolidFrontWall()
        {
            var (floor, inside) = Grid();
            var starts = new List<(int, int)> { ((int)((10f - Ox) / Cell), (int)((6f - Oz) / Cell)) };
            Assert.True(CasinoDoorScan.Find(Nx, Nz, Cell, Ox, Oz, floor, inside, Walls(inside, (4f, 7f)), starts, 10f, -20f, out var d));
            Assert.InRange(d.X, 4f, 7f); // the gap, not the middle of the wall (x = 10)
            Assert.InRange(d.Width, 2f, 3.6f);
            Assert.Equal(Floor, d.Y, 2);
            Assert.True(d.NormalZ < -0.9f); // out of the building, towards the ship side
        }

        [Fact]
        public void SolidWallGivesNoDoor()
        {
            var (floor, inside) = Grid();
            var starts = new List<(int, int)> { ((int)((10f - Ox) / Cell), (int)((6f - Oz) / Cell)) };
            Assert.False(CasinoDoorScan.Find(Nx, Nz, Cell, Ox, Oz, floor, inside, Walls(inside), starts, 10f, -20f, out _));
        }

        [Fact]
        public void ADoorHigherThanAStepIsNotWalked()
        {
            var (floor, inside) = Grid();
            for (int iz = 0; iz < Nz; iz++)
                for (int ix = 0; ix < Nx; ix++)
                    if (!inside[iz * Nx + ix]) floor[iz * Nx + ix] = Floor + 2f; // the outside floor is 2 m higher: no walk
            var starts = new List<(int, int)> { ((int)((10f - Ox) / Cell), (int)((6f - Oz) / Cell)) };
            Assert.False(CasinoDoorScan.Find(Nx, Nz, Cell, Ox, Oz, floor, inside, Walls(inside, (4f, 7f)), starts, 10f, -20f, out _));
        }

        [Fact]
        public void TheWiderOpeningWinsAndATieGoesToTheShip()
        {
            var (floor, inside) = Grid();
            // Two gaps in the front wall: a 1.5 m one at x 1..2.5 and a 3 m one at x 12..15.
            var J = Walls(inside, (1f, 2.5f), (12f, 15f));
            var starts = new List<(int, int)> { ((int)((10f - Ox) / Cell), (int)((6f - Oz) / Cell)) };
            Assert.True(CasinoDoorScan.Find(Nx, Nz, Cell, Ox, Oz, floor, inside, J, starts, 0f, -20f, out var d));
            Assert.InRange(d.X, 12f, 15f);
            Assert.Equal(2, d.Openings);
        }
    }
}
