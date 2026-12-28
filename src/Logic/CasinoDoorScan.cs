using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Finds the casino doorway the way the ship's exit is found: by a walk. A grid of floor heights is flooded from under the games
    /// over the cells a player can step between. Every step from a cell inside the building to a cell outside it is a crossing; the
    /// crossings that lie together make an opening. Pure: the Unity side supplies the floor, the inside flag and the wall test.
    /// </summary>
    public static class CasinoDoorScan
    {
        /// <summary>The highest step between two neighbour cells that still joins them.</summary>
        public const float MaxStep = 0.6f;

        public readonly struct Door
        {
            public readonly float X, Y, Z, Width, NormalX, NormalZ;
            public readonly int Openings;
            public Door(float x, float y, float z, float width, float nx, float nz, int openings) { X = x; Y = y; Z = z; Width = width; NormalX = nx; NormalZ = nz; Openings = openings; }
        }

        /// <summary>
        /// floorY holds the floor height per cell (NaN for none), row by row (index iz * nx + ix). joined tells whether a walk from the
        /// first cell to the second is free of walls. The widest opening wins; a tie within 0.5 m goes to the one nearest the ship.
        /// </summary>
        public static bool Find(int nx, int nz, float cell, float ox, float oz, float[] floorY, bool[] inside, Func<int, int, int, int, bool> joined,
            IReadOnlyList<(int ix, int iz)> starts, float shipX, float shipZ, out Door door)
        {
            door = default;
            var seen = new bool[nx * nz];
            var queue = new Queue<int>();
            foreach (var (sx, sz) in starts)
            {
                if (sx < 0 || sz < 0 || sx >= nx || sz >= nz) continue;
                int i = sz * nx + sx;
                if (seen[i] || float.IsNaN(floorY[i]) || !inside[i]) continue;
                seen[i] = true; queue.Enqueue(i);
            }
            var exits = new List<CasinoDoorway.Exit>();
            var exitY = new List<float>();
            int[] dxs = { 1, -1, 0, 0 }, dzs = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % nx, cz = cur / nx;
                for (int k = 0; k < 4; k++)
                {
                    int jx = cx + dxs[k], jz = cz + dzs[k];
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    int j = jz * nx + jx;
                    if (float.IsNaN(floorY[j]) || Math.Abs(floorY[j] - floorY[cur]) > MaxStep) continue;
                    if (!joined(cx, cz, jx, jz)) continue;
                    if (inside[j])
                    {
                        if (!seen[j]) { seen[j] = true; queue.Enqueue(j); }
                        continue;
                    }
                    float mx = ox + (cx + jx) * 0.5f * cell, mz = oz + (cz + jz) * 0.5f * cell;
                    exits.Add(new CasinoDoorway.Exit(mx, mz, dxs[k], dzs[k]));
                    exitY.Add(floorY[cur]);
                }
            }
            var openings = CasinoDoorway.Openings(exits);
            if (openings.Count == 0) return false;
            CasinoOpening best = openings[0];
            float bestD = Dist(best.X, best.Z, shipX, shipZ);
            for (int i = 1; i < openings.Count; i++)
            {
                var o = openings[i];
                float d = Dist(o.X, o.Z, shipX, shipZ);
                if (o.Width > best.Width + 0.5f || (Math.Abs(o.Width - best.Width) <= 0.5f && d < bestD)) { best = o; bestD = d; }
            }
            // The door's height is the mean floor of the crossings that make this opening.
            float sum = 0f; int n = 0;
            for (int i = 0; i < exits.Count; i++)
                if (Dist(exits[i].X, exits[i].Z, best.X, best.Z) <= best.Width * 0.5f + CasinoDoorway.JoinMeters) { sum += exitY[i]; n++; }
            float y = n > 0 ? sum / n : exitY[0];
            door = new Door(best.X, y, best.Z, best.Width, best.NormalX, best.NormalZ, openings.Count);
            return true;
        }

        private static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
