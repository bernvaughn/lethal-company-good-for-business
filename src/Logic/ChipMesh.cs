using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Plain mesh data for the Lucky Chip: a flat disc with a rim, like a poker chip. No game types.</summary>
    public static class ChipMesh
    {
        /// <summary>A disc along the Y axis, centred on the origin. Top, bottom and side are separate rings, so the edges are sharp.</summary>
        public static SlimeMeshData Disc(float radius, float thickness, int sides = 24)
        {
            if (sides < 3) sides = 3;
            float h = thickness * 0.5f;
            int cols = sides + 1;
            // Rings: top centre, top rim, side top, side bottom, bottom rim, bottom centre.
            // Top and bottom use their own vertices, so the normals stay flat.
            int verts = cols * 6;
            var d = new SlimeMeshData
            {
                Positions = new float[verts * 3],
                Normals = new float[verts * 3],
                Uvs = new float[verts * 2],
                Triangles = new int[sides * 3 * 2 + sides * 6]
            };
            void Put(int ring, int j, float r, float y, float nx, float ny, float nz)
            {
                int v = ring * cols + j;
                float ang = j / (float)sides * 2f * (float)Math.PI;
                float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
                d.Positions[v * 3] = c * r; d.Positions[v * 3 + 1] = y; d.Positions[v * 3 + 2] = s * r;
                d.Normals[v * 3] = nx != 0f || nz != 0f ? c : 0f; d.Normals[v * 3 + 1] = ny; d.Normals[v * 3 + 2] = nx != 0f || nz != 0f ? s : 0f;
                d.Uvs[v * 2] = j / (float)sides; d.Uvs[v * 2 + 1] = ring / 5f;
            }
            for (int j = 0; j < cols; j++)
            {
                Put(0, j, 0f, h, 0, 1, 0);
                Put(1, j, radius, h, 0, 1, 0);
                Put(2, j, radius, h, 1, 0, 0);
                Put(3, j, radius, -h, 1, 0, 0);
                Put(4, j, radius, -h, 0, -1, 0);
                Put(5, j, 0f, -h, 0, -1, 0);
            }
            int k = 0;
            for (int j = 0; j < sides; j++)
            {
                // Top fan, side quad, bottom fan. Wound so the faces look outward.
                int a = 0 * cols + j, b = 1 * cols + j;
                d.Triangles[k++] = a; d.Triangles[k++] = b + 1; d.Triangles[k++] = b;
                int s0 = 2 * cols + j, s1 = 3 * cols + j;
                d.Triangles[k++] = s0; d.Triangles[k++] = s0 + 1; d.Triangles[k++] = s1;
                d.Triangles[k++] = s0 + 1; d.Triangles[k++] = s1 + 1; d.Triangles[k++] = s1;
                int c0 = 5 * cols + j, e = 4 * cols + j;
                d.Triangles[k++] = c0; d.Triangles[k++] = e; d.Triangles[k++] = e + 1;
            }
            return d;
        }
    }
}
