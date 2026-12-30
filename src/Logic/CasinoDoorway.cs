using System;
using System.Collections.Generic;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>A gap in the casino wall: its middle, its width and the way out (unit normal, flat).</summary>
    public readonly struct CasinoOpening
    {
        public readonly float X, Z, Width, NormalX, NormalZ;
        public CasinoOpening(float x, float z, float width, float nx, float nz) { X = x; Z = z; Width = width; NormalX = nx; NormalZ = nz; }
    }

    /// <summary>Finds the doorway from points where rays left the roofed building without meeting a wall. Pure.</summary>
    public static class CasinoDoorway
    {
        public const float JoinMeters = 1f;
        public const float MinWidth = 1.2f;

        /// <summary>One exit point and the direction (flat) of the ray that made it.</summary>
        public readonly struct Exit
        {
            public readonly float X, Z, DirX, DirZ;
            public Exit(float x, float z, float dx, float dz) { X = x; Z = z; DirX = dx; DirZ = dz; }
        }

        /// <summary>Joins exit points that lie within <see cref="JoinMeters"/> of each other into openings. Thin ones are dropped.</summary>
        public static List<CasinoOpening> Openings(IReadOnlyList<Exit> exits)
        {
            var result = new List<CasinoOpening>();
            if (exits == null || exits.Count == 0) return result;
            var group = new int[exits.Count];
            for (int i = 0; i < group.Length; i++) group[i] = i;
            for (int i = 0; i < exits.Count; i++)
                for (int j = i + 1; j < exits.Count; j++)
                    if (Dist(exits[i].X, exits[i].Z, exits[j].X, exits[j].Z) <= JoinMeters) Union(group, i, j);
            var members = new Dictionary<int, List<int>>();
            for (int i = 0; i < exits.Count; i++)
            {
                int g = Find(group, i);
                if (!members.TryGetValue(g, out var l)) members[g] = l = new List<int>();
                l.Add(i);
            }
            foreach (var l in members.Values)
            {
                int a = l[0], b = l[0];
                float best = -1f;
                for (int i = 0; i < l.Count; i++)
                    for (int j = i; j < l.Count; j++)
                    {
                        float d = Dist(exits[l[i]].X, exits[l[i]].Z, exits[l[j]].X, exits[l[j]].Z);
                        if (d > best) { best = d; a = l[i]; b = l[j]; }
                    }
                if (best < MinWidth) continue;
                float ax = exits[b].X - exits[a].X, az = exits[b].Z - exits[a].Z;
                float nx = -az / best, nz = ax / best;
                float mx = 0f, mz = 0f;
                foreach (int i in l) { mx += exits[i].DirX; mz += exits[i].DirZ; }
                if (nx * mx + nz * mz < 0f) { nx = -nx; nz = -nz; }
                result.Add(new CasinoOpening((exits[a].X + exits[b].X) * 0.5f, (exits[a].Z + exits[b].Z) * 0.5f, best, nx, nz));
            }
            return result;
        }

        /// <summary>The opening nearest a point (the ship). False when there is none.</summary>
        public static bool Choose(IReadOnlyList<CasinoOpening> openings, float shipX, float shipZ, out CasinoOpening chosen)
        {
            chosen = default;
            if (openings == null || openings.Count == 0) return false;
            float best = float.MaxValue;
            foreach (var o in openings)
            {
                float d = Dist(o.X, o.Z, shipX, shipZ);
                if (d < best) { best = d; chosen = o; }
            }
            return true;
        }

        public static string Describe(IReadOnlyList<CasinoOpening> openings)
        {
            if (openings == null || openings.Count == 0) return "none";
            var sb = new StringBuilder();
            foreach (var o in openings)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(FormattableString.Invariant($"({o.X:0.0}, {o.Z:0.0}) {o.Width:0.0} m"));
            }
            return sb.ToString();
        }

        private static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static int Find(int[] g, int i) { while (g[i] != i) { g[i] = g[g[i]]; i = g[i]; } return i; }
        private static void Union(int[] g, int a, int b) { a = Find(g, a); b = Find(g, b); if (a != b) g[a] = b; }
    }
}
