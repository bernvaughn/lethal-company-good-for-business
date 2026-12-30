using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One standable surface in a probe column.</summary>
    public struct ProbeHit
    {
        public float Y;
        public float NormalY;
    }

    /// <summary>What one downward probe found at one grid cell.</summary>
    public struct ProbeCell
    {
        /// <summary>Every standable hit of the column, lowest first. Null for a cell with one hit: <see cref="Y"/> is then the floor.
        /// With several, <see cref="ProbeGrid.FromCells"/> picks one by walking from the seed, one step at a time.</summary>
        public ProbeHit[]? Alts;
        public bool Hit;
        public float Y;
        public float NormalY;
        public bool Water;
        /// <summary>Ship, outer deck, sell desk zone or a blocked area. Not ground, but not an edge either.</summary>
        public bool KeepOut;
        /// <summary>Sea with no floor: a water trigger, or nothing solid within reach, or the top solid far below the landing ground. Only the count uses it.</summary>
        public bool OpenSea;
    }

    public struct ProbeStats
    {
        public int Ground, DroppedEdge, DroppedWater, DroppedKeepOut, DroppedSlope, DroppedIsland;
        /// <summary>Open sea cells (no hit, or far below the dock) that were dropped. Counted in the water total.</summary>
        public int OpenSea;
        /// <summary>Of the open sea: columns with no solid hit, and hits more than 4 m under the seed's ground.</summary>
        public int NoHit, FarBelow;
        /// <summary>Height of the ground the grid is seeded from (NaN when the seed found none).</summary>
        public float SeedY;
        /// <summary>Cells with a water trigger.</summary>
        public int WaterTrigger;
        /// <summary>Water total: water triggers plus open sea.</summary>
        public int Water => WaterTrigger + OpenSea;
    }

    /// <summary>
    /// Ground found by probing, for a moon with no nav mesh (the Company). A grid of down-casts is filtered to solid, near-level
    /// cells that are away from edges and water and joined to a seed point at the ship. Pure rule: the Unity side supplies cells.
    /// </summary>
    public sealed class ProbeGrid
    {
        /// <summary>The slope a player can walk: 45 degrees.</summary>
        public const float MinNormalY = 0.7f;
        public const float EdgeMargin = 1.5f;
        /// <summary>A drop steeper than this per metre to a neighbour is a cliff, so the cell is an edge. Stairs are not.</summary>
        public const float MaxDrop = 1f;
        /// <summary>Two neighbours join when the rise per metre between them is at most this (stairs, ramps).</summary>
        public const float MaxStep = 0.75f;
        public const float FarBelowMeters = 4f;
        public const float SeedReach = 6f;
        /// <summary>A cell near the seed starts the flood when its floor is within this of the seed floor.</summary>
        public const float SeedFloorTolerance = 0.5f;

        private readonly int _half, _n;
        private readonly float _cell, _ox, _oz;
        private readonly bool[] _ground;
        private readonly float[] _y;
        private readonly ProbeHit[]?[] _alts;

        public int Count { get; private set; }
        public ProbeStats Stats;

        public static readonly ProbeGrid Empty = new ProbeGrid(0, 1f, 0f, 0f);

        private ProbeGrid(int half, float cell, float ox, float oz)
        {
            _half = half; _n = half * 2 + 1; _cell = cell; _ox = ox; _oz = oz;
            _ground = new bool[_n * _n];
            _y = new float[_n * _n];
            _alts = new ProbeHit[_n * _n][];
        }

        private int Idx(int ix, int iz) => (iz + _half) * _n + ix + _half;
        private bool In(int ix, int iz) => ix >= -_half && ix <= _half && iz >= -_half && iz <= _half;
        private (int ix, int iz) CellOf(float x, float z) => ((int)Math.Round((x - _ox) / _cell), (int)Math.Round((z - _oz) / _cell));

        /// <summary>The cell (ix, iz) is centred on (ox + ix * cell, oz + iz * cell). The seed is a world XZ point at the ship.</summary>
        public static ProbeGrid Build(int half, float cell, float ox, float oz, float seedX, float seedZ, Func<int, int, ProbeCell> sample)
        {
            var cells = new ProbeCell[(half * 2 + 1) * (half * 2 + 1)];
            for (int iz = -half; iz <= half; iz++)
                for (int ix = -half; ix <= half; ix++) cells[CellIndex(half, ix, iz)] = sample(ix, iz);
            return FromCells(half, cell, ox, oz, seedX, seedZ, cells);
        }

        /// <summary>Where the cell (ix, iz) sits in the cell array of <see cref="FromCells"/>: row by row from (-half, -half).</summary>
        public static int CellIndex(int half, int ix, int iz) => (iz + half) * (half * 2 + 1) + ix + half;

        /// <summary>The grid from cells that are already sampled. <see cref="Build"/> is this with the sampling done in one go.</summary>
        public static ProbeGrid FromCells(int half, float cell, float ox, float oz, float seedX, float seedZ, ProbeCell[] cells, float seedFloorY = float.NaN)
        {
            var g = new ProbeGrid(half, cell, ox, oz);
            int n = g._n;
            cells = g.ResolveAlts(cells, seedX, seedZ, seedFloorY);
            int m = (int)Math.Ceiling(EdgeMargin / cell);
            var cand = new bool[n * n];
            var st = new ProbeStats();
            st.SeedY = float.NaN;
            if (!float.IsNaN(seedFloorY)) st.SeedY = seedFloorY;
            else
            {
                var (qx, qz) = g.CellOf(seedX, seedZ);
                float bd0 = float.MaxValue;
                int r0 = (int)Math.Ceiling(SeedReach / cell);
                for (int iz = qz - r0; iz <= qz + r0; iz++)
                    for (int ix = qx - r0; ix <= qx + r0; ix++)
                    {
                        if (!g.In(ix, iz)) continue;
                        var c0 = cells[g.Idx(ix, iz)];
                        float d0 = (ix - qx) * (ix - qx) + (iz - qz) * (iz - qz);
                        if (!c0.Hit || c0.Water || d0 >= bd0) continue;
                        bd0 = d0; st.SeedY = c0.Y;
                    }
            }
            for (int iz = -half; iz <= half; iz++)
                for (int ix = -half; ix <= half; ix++)
                {
                    var c = cells[g.Idx(ix, iz)];
                    if (!c.Hit) { if (c.OpenSea && !c.Water) { st.OpenSea++; st.NoHit++; } continue; }
                    if (!c.KeepOut && !float.IsNaN(st.SeedY) && c.Y < st.SeedY - FarBelowMeters && !c.Water) { st.OpenSea++; st.FarBelow++; }
                    if (c.Water) { st.DroppedWater++; st.WaterTrigger++; continue; }
                    if (c.KeepOut) { st.DroppedKeepOut++; continue; }
                    if (c.NormalY < MinNormalY) { st.DroppedSlope++; continue; }
                    bool edge = false;
                    for (int dz = -m; dz <= m && !edge; dz++)
                        for (int dx = -m; dx <= m && !edge; dx++)
                        {
                            if (dx * dx + dz * dz > m * m) continue;
                            int jx = ix + dx, jz = iz + dz;
                            if (!g.In(jx, jz)) { edge = true; break; }
                            var o = cells[g.Idx(jx, jz)];
                            if (o.KeepOut && o.Hit) continue; // the ship and the desk stand on solid dock
                            if (!o.Hit || o.Water) { edge = true; continue; }
                            float dist = (float)Math.Sqrt(dx * dx + dz * dz) * cell;
                            if (c.Y - o.Y > MaxDrop * dist) edge = true; // a cliff, not a stair
                        }
                    if (edge) { st.DroppedEdge++; continue; }
                    cand[g.Idx(ix, iz)] = true;
                    g._y[g.Idx(ix, iz)] = c.Y;
                    g._alts[g.Idx(ix, iz)] = c.Alts;
                }

            // Keep only the part joined to the seed.
            var (sx, sz) = g.CellOf(seedX, seedZ);
            int reach = (int)Math.Ceiling(SeedReach / cell);
            var q = new Queue<int>();
            for (int iz = sz - reach; iz <= sz + reach; iz++)
                for (int ix = sx - reach; ix <= sx + reach; ix++)
                {
                    if (!g.In(ix, iz) || !cand[g.Idx(ix, iz)]) continue;
                    float d = (ix - sx) * (ix - sx) + (iz - sz) * (iz - sz);
                    if (d * cell * cell > SeedReach * SeedReach) continue;
                    // Every cell near the seed on the seed's own floor starts the flood, so one odd cell cannot cut the dock off.
                    if (!float.IsNaN(st.SeedY) && Math.Abs(g._y[g.Idx(ix, iz)] - st.SeedY) > SeedFloorTolerance) continue;
                    int k = g.Idx(ix, iz);
                    g._ground[k] = true; q.Enqueue(k); g.Count++;
                }
            if (q.Count > 0)
            {
                while (q.Count > 0)
                {
                    int cur = q.Dequeue();
                    int cx = cur % n - half, cz = cur / n - half;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dz == 0) continue;
                            int jx = cx + dx, jz = cz + dz;
                            if (!g.In(jx, jz)) continue;
                            int j = g.Idx(jx, jz);
                            if (g._ground[j] || !cand[j] || Math.Abs(g._y[j] - g._y[cur]) > MaxStep * cell) continue;
                            g._ground[j] = true; g.Count++; q.Enqueue(j);
                        }
                }
            }
            for (int i = 0; i < cand.Length; i++) if (cand[i] && !g._ground[i]) st.DroppedIsland++;
            st.Ground = g.Count;
            g.Stats = st;
            return g;
        }

        /// <summary>
        /// Picks one hit for each cell that has several. A flood from the seed cell takes, in each neighbour, the hit nearest the
        /// height it came from, if one lies within a walkable step. So a crate top, a rail or a roof above the dock never wins over
        /// the floor, and three steps up to a porch join the dock. Cells the flood does not reach keep the hit nearest the seed floor.
        /// </summary>
        private ProbeCell[] ResolveAlts(ProbeCell[] cells, float seedX, float seedZ, float seedFloorY)
        {
            bool any = false;
            for (int i = 0; i < cells.Length && !any; i++) any = cells[i].Alts != null && cells[i].Alts!.Length > 1;
            if (!any) return cells;
            var res = (ProbeCell[])cells.Clone();
            var done = new bool[res.Length];
            var (sx, sz) = CellOf(seedX, seedZ);
            int reach = (int)Math.Ceiling(SeedReach / _cell);
            float refY = seedFloorY;
            if (float.IsNaN(refY))
            {
                // The nearest column with a standable hit; its lowest hit is the dock.
                float bd = float.MaxValue;
                for (int iz = sz - reach; iz <= sz + reach; iz++)
                    for (int ix = sx - reach; ix <= sx + reach; ix++)
                    {
                        if (!In(ix, iz)) continue;
                        var c = cells[Idx(ix, iz)];
                        float d = (ix - sx) * (ix - sx) + (iz - sz) * (iz - sz);
                        if (!c.Hit || c.Water || d >= bd) continue;
                        bd = d; refY = c.Alts != null && c.Alts.Length > 0 ? c.Alts[0].Y : c.Y;
                    }
            }
            if (float.IsNaN(refY)) return res;
            // Cells that no flood reaches take the hit nearest the seed floor.
            for (int i = 0; i < res.Length; i++) PickNearest(ref res[i], refY);
            var q = new Queue<int>();
            for (int iz = sz - reach; iz <= sz + reach; iz++)
                for (int ix = sx - reach; ix <= sx + reach; ix++)
                {
                    if (!In(ix, iz)) continue;
                    int k = Idx(ix, iz);
                    var c = res[k];
                    if (!c.Hit || c.Water || c.Alts == null || (ix - sx) * (ix - sx) + (iz - sz) * (iz - sz) > reach * reach) continue;
                    if (Math.Abs(c.Y - refY) > SeedFloorTolerance) continue;
                    done[k] = true; q.Enqueue(k);
                }
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int cx = cur % _n - _half, cz = cur / _n - _half;
                float curY = res[cur].Y;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int jx = cx + dx, jz = cz + dz;
                        if ((dx == 0 && dz == 0) || !In(jx, jz)) continue;
                        int j = Idx(jx, jz);
                        if (done[j] || !res[j].Hit || res[j].Alts == null) continue;
                        float dist = (float)Math.Sqrt(dx * dx + dz * dz) * _cell;
                        int bi = -1; float bdv = float.MaxValue;
                        var alts = cells[j].Alts!;
                        for (int a = 0; a < alts.Length; a++)
                        {
                            float dv = Math.Abs(alts[a].Y - curY);
                            if (dv > MaxStep * dist || dv >= bdv || Covered(alts, a)) continue;
                            bdv = dv; bi = a;
                        }
                        if (bi < 0) continue;
                        res[j].Y = alts[bi].Y; res[j].NormalY = alts[bi].NormalY;
                        done[j] = true; q.Enqueue(j);
                    }
            }
            return res;
        }

        private static bool Covered(ProbeHit[] alts, int i)
        {
            for (int j = 0; j < alts.Length; j++)
                if (j != i && alts[j].Y > alts[i].Y + 0.01f && alts[j].Y - alts[i].Y < ProbeSurface.Headroom) return true;
            return false;
        }

        private static void PickNearest(ref ProbeCell c, float refY)
        {
            if (!c.Hit || c.Alts == null || c.Alts.Length == 0) return;
            int bi = -1; float bd = float.MaxValue;
            for (int a = 0; a < c.Alts.Length; a++)
            {
                if (Covered(c.Alts, a)) continue;
                float d = Math.Abs(c.Alts[a].Y - refY);
                if (d < bd - 0.01f) { bd = d; bi = a; }
            }
            if (bi < 0) bi = c.Alts.Length - 1; // all covered: the top one
            c.Y = c.Alts[bi].Y; c.NormalY = c.Alts[bi].NormalY;
        }

        /// <summary>True when the world XZ point lies in a ground cell and, if given, within 0.8 m of its height.</summary>
        public bool IsGround(float x, float z, float? y = null)
        {
            var (ix, iz) = CellOf(x, z);
            if (!In(ix, iz) || !_ground[Idx(ix, iz)]) return false;
            return !y.HasValue || Math.Abs(y.Value - _y[Idx(ix, iz)]) <= 0.8f;
        }

        /// <summary>
        /// True when the XZ point lies in a ground cell and a surface of that column (the picked one, or any other the probe saw: a crate top,
        /// a platform by the door) is within <paramref name="tol"/> of the height. A walk node on such a surface is still ground, not a link.
        /// </summary>
        public bool IsGroundAny(float x, float z, float y, float tol)
        {
            var (ix, iz) = CellOf(x, z);
            if (!In(ix, iz) || !_ground[Idx(ix, iz)]) return false;
            if (Math.Abs(y - _y[Idx(ix, iz)]) <= tol) return true;
            var alts = _alts[Idx(ix, iz)];
            if (alts == null) return false;
            foreach (var a in alts) if (Math.Abs(y - a.Y) <= tol) return true;
            return false;
        }

        /// <summary>The ground cell centre nearest to the point, within maxR metres.</summary>
        public bool Nearest(float x, float z, float maxR, out float hx, out float hy, out float hz)
        {
            hx = hy = hz = 0f;
            if (Count == 0) return false;
            var (cx, cz) = CellOf(x, z);
            int r = (int)Math.Ceiling(maxR / _cell) + 1;
            float bd = float.MaxValue;
            bool found = false;
            for (int iz = cz - r; iz <= cz + r; iz++)
                for (int ix = cx - r; ix <= cx + r; ix++)
                {
                    if (!In(ix, iz) || !_ground[Idx(ix, iz)]) continue;
                    float px = _ox + ix * _cell, pz = _oz + iz * _cell;
                    float d = (px - x) * (px - x) + (pz - z) * (pz - z);
                    if (d > maxR * maxR || d >= bd) continue;
                    bd = d; hx = px; hy = _y[Idx(ix, iz)]; hz = pz; found = true;
                }
            return found;
        }

        /// <summary>Every ground cell centre within maxR of the point, nearest first. For the last-resort landing of a slime that found no spot.</summary>
        public List<(float x, float y, float z)> GroundWithin(float x, float z, float maxR)
        {
            var list = new List<(float d, float x, float y, float z)>();
            if (Count == 0) return new List<(float, float, float)>();
            var (cx, cz) = CellOf(x, z);
            int r = (int)Math.Ceiling(maxR / _cell) + 1;
            for (int iz = cz - r; iz <= cz + r; iz++)
                for (int ix = cx - r; ix <= cx + r; ix++)
                {
                    if (!In(ix, iz) || !_ground[Idx(ix, iz)]) continue;
                    float px = _ox + ix * _cell, pz = _oz + iz * _cell;
                    float d = (px - x) * (px - x) + (pz - z) * (pz - z);
                    if (d > maxR * maxR) continue;
                    list.Add((d, px, _y[Idx(ix, iz)], pz));
                }
            list.Sort((a, b) => a.d.CompareTo(b.d));
            var res = new List<(float, float, float)>(list.Count);
            foreach (var e in list) res.Add((e.x, e.y, e.z));
            return res;
        }

        /// <summary>A walk over ground cells, as corners (the start is left out, the end is the goal). False with no route.</summary>
        public bool Path(float fx, float fz, float tx, float tz, out List<(float x, float z)> corners)
        {
            corners = new List<(float x, float z)>();
            if (!Nearest(fx, fz, 4f, out var ax, out _, out var az) || !Nearest(tx, tz, 4f, out var bx, out _, out var bz)) return false;
            var (sx, sz) = CellOf(ax, az);
            var (ex, ez) = CellOf(bx, bz);
            int s = Idx(sx, sz), e = Idx(ex, ez);
            var prev = new int[_n * _n];
            for (int i = 0; i < prev.Length; i++) prev[i] = -1;
            prev[s] = s;
            var q = new Queue<int>();
            q.Enqueue(s);
            while (q.Count > 0 && prev[e] < 0)
            {
                int cur = q.Dequeue();
                int cx = cur % _n - _half, cz = cur / _n - _half;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int jx = cx + dx, jz = cz + dz;
                        if ((dx == 0 && dz == 0) || !In(jx, jz)) continue;
                        int j = Idx(jx, jz);
                        if (prev[j] >= 0 || !_ground[j]) continue;
                        if (dx != 0 && dz != 0 && (!_ground[Idx(cx + dx, cz)] || !_ground[Idx(cx, cz + dz)])) continue;
                        prev[j] = cur; q.Enqueue(j);
                    }
            }
            if (prev[e] < 0) return false;
            var cells = new List<int>();
            for (int c = e; c != s; c = prev[c]) cells.Add(c);
            cells.Add(s);
            cells.Reverse();
            // String pulling: skip a cell when the straight line to a later cell stays on ground.
            int at = 0;
            while (at < cells.Count - 1)
            {
                int next = at + 1;
                for (int k = cells.Count - 1; k > at + 1; k--)
                    if (Clear(cells[at], cells[k])) { next = k; break; }
                corners.Add((_ox + (cells[next] % _n - _half) * _cell, _oz + (cells[next] / _n - _half) * _cell));
                at = next;
            }
            corners.Add((tx, tz));
            return true;
        }

        private bool Clear(int a, int b)
        {
            float ax = a % _n - _half, az = a / _n - _half, bx = b % _n - _half, bz = b / _n - _half;
            float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            int steps = (int)Math.Ceiling(len * 4f);
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                int ix = (int)Math.Round(ax + (bx - ax) * t), iz = (int)Math.Round(az + (bz - az) * t);
                if (!In(ix, iz) || !_ground[Idx(ix, iz)]) return false;
            }
            return true;
        }
    }
}
