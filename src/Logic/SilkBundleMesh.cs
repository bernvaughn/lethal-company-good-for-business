using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Plain mesh data for the Silk Bundle: a spindle of wrapped silk. No game types, so tests can check it.</summary>
    public static class SilkBundleMesh
    {
        /// <summary>
        /// A solid of revolution along the X axis, centred on the origin. The radius is
        /// <paramref name="radius"/> * sin(pi t) ^ <paramref name="roundness"/>: a low roundness gives a full body with
        /// short tips, a high one gives a pointed spindle. The tips close at a point.
        /// </summary>
        public static SlimeMeshData Spindle(float length, float radius, float roundness = 0.6f, int segments = 12, int sides = 10)
        {
            if (segments < 2) segments = 2;
            if (sides < 3) sides = 3;
            if (roundness < 0.1f) roundness = 0.1f;
            int rows = segments + 1, cols = sides + 1;
            var data = new SlimeMeshData
            {
                Positions = new float[rows * cols * 3],
                Normals = new float[rows * cols * 3],
                Uvs = new float[rows * cols * 2],
                Triangles = new int[segments * sides * 6]
            };
            for (int i = 0; i < rows; i++)
            {
                float t = i / (float)segments;
                float x = (t - 0.5f) * length;
                float r = radius * (float)Math.Pow(Math.Sin(Math.PI * t), roundness);
                // Slope of the profile, for the normal. The ends are vertical.
                float dr = radius * roundness * (float)Math.Pow(Math.Max(Math.Sin(Math.PI * t), 1e-3), roundness - 1f) * (float)(Math.Cos(Math.PI * t) * Math.PI) / length;
                float nx = -dr, ny = 1f;
                float nl = (float)Math.Sqrt(nx * nx + ny * ny);
                nx /= nl; ny /= nl;
                for (int j = 0; j < cols; j++)
                {
                    float ang = j / (float)sides * 2f * (float)Math.PI;
                    float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
                    int v = i * cols + j;
                    data.Positions[v * 3] = x;
                    data.Positions[v * 3 + 1] = c * r;
                    data.Positions[v * 3 + 2] = s * r;
                    data.Normals[v * 3] = nx;
                    data.Normals[v * 3 + 1] = ny * c;
                    data.Normals[v * 3 + 2] = ny * s;
                    data.Uvs[v * 2] = j / (float)sides;
                    data.Uvs[v * 2 + 1] = t;
                }
            }
            int k = 0;
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * cols + j, b = a + 1, c2 = a + cols, d = c2 + 1;
                    data.Triangles[k++] = a; data.Triangles[k++] = c2; data.Triangles[k++] = b;
                    data.Triangles[k++] = b; data.Triangles[k++] = c2; data.Triangles[k++] = d;
                }
            return data;
        }
    }
}
