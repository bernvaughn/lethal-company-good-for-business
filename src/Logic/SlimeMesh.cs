using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Plain mesh data for the slime body. No game types, so tests can check it.</summary>
    public sealed class SlimeMeshData
    {
        public float[] Positions = new float[0]; // x, y, z per vertex
        public float[] Normals = new float[0];   // x, y, z per vertex
        public float[] Uvs = new float[0];       // u, v per vertex
        public int[] Triangles = new int[0];
        public int VertexCount => Positions.Length / 3;
    }

    /// <summary>
    /// Builds the slime body: a radius 1 sphere with a soft flat bottom.
    /// Normals are welded by position, so the UV seam and the poles have no visible line.
    /// </summary>
    public static class SlimeMesh
    {
        public const int DefaultLon = 48, DefaultLat = 32;
        public const float DefaultFloorY = -0.35f, DefaultRimSoftness = 0.3f;

        /// <summary>Smooth version of max(y, floorY). Equals floorY well below the floor and y well above it.</summary>
        public static float SmoothFloor(float y, float floorY, float softness)
        {
            if (softness <= 0f) return Math.Max(y, floorY);
            float d = Math.Abs(y - floorY);
            float h = Math.Max(softness - d, 0f) / softness;
            return Math.Max(y, floorY) + h * h * softness * 0.25f;
        }

        public static SlimeMeshData Build(int lon = DefaultLon, int lat = DefaultLat, float floorY = DefaultFloorY, float rimSoftness = DefaultRimSoftness)
        {
            int cols = lon + 1, rows = lat + 1;
            var pos = new float[cols * rows * 3];
            var uv = new float[cols * rows * 2];
            // The smooth floor sits a little above floorY near the rim. Shift so the lowest point is exactly floorY.
            float lift = SmoothFloor(-1f, floorY, rimSoftness) - floorY;
            for (int j = 0; j < rows; j++)
            {
                double theta = Math.PI * j / lat;
                float y = (float)-Math.Cos(theta);
                float ring = (float)Math.Sin(theta);
                float ys = SmoothFloor(y, floorY, rimSoftness) - lift;
                for (int i = 0; i < cols; i++)
                {
                    double phi = 2.0 * Math.PI * (i % lon) / lon; // last column repeats the first exactly
                    int k = j * cols + i;
                    pos[k * 3] = ring * (float)Math.Sin(phi);
                    pos[k * 3 + 1] = ys;
                    pos[k * 3 + 2] = ring * (float)Math.Cos(phi);
                    uv[k * 2] = (float)i / lon;
                    uv[k * 2 + 1] = (float)j / lat;
                }
            }
            var tris = new List<int>(lon * lat * 6);
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            var data = new SlimeMeshData { Positions = pos, Uvs = uv, Triangles = tris.ToArray() };
            data.Normals = WeldedNormals(pos, data.Triangles);
            return data;
        }

        /// <summary>Area weighted vertex normals. Vertices at the same position share one normal.</summary>
        public static float[] WeldedNormals(float[] pos, int[] tris)
        {
            int n = pos.Length / 3;
            var sums = new Dictionary<(int, int, int), double[]>();
            var keys = new (int, int, int)[n];
            for (int v = 0; v < n; v++)
            {
                keys[v] = ((int)Math.Round(pos[v * 3] * 10000.0), (int)Math.Round(pos[v * 3 + 1] * 10000.0), (int)Math.Round(pos[v * 3 + 2] * 10000.0));
                if (!sums.ContainsKey(keys[v])) sums[keys[v]] = new double[3];
            }
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                double ux = pos[b * 3] - pos[a * 3], uy = pos[b * 3 + 1] - pos[a * 3 + 1], uz = pos[b * 3 + 2] - pos[a * 3 + 2];
                double wx = pos[c * 3] - pos[a * 3], wy = pos[c * 3 + 1] - pos[a * 3 + 1], wz = pos[c * 3 + 2] - pos[a * 3 + 2];
                double nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx; // length = 2 x area
                foreach (int v in new[] { a, b, c })
                {
                    var s = sums[keys[v]];
                    s[0] += nx; s[1] += ny; s[2] += nz;
                }
            }
            var res = new float[n * 3];
            for (int v = 0; v < n; v++)
            {
                var s = sums[keys[v]];
                double len = Math.Sqrt(s[0] * s[0] + s[1] * s[1] + s[2] * s[2]);
                if (len < 1e-12) { res[v * 3 + 1] = 1f; continue; }
                res[v * 3] = (float)(s[0] / len); res[v * 3 + 1] = (float)(s[1] / len); res[v * 3 + 2] = (float)(s[2] / len);
            }
            return res;
        }
    }
}
