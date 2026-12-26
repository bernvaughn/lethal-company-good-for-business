using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Plain mesh data for the banana, its mark and the slime stem: a bent, tapered tube.
    /// No game types, so tests can check it.
    /// </summary>
    public static class BananaMesh
    {
        /// <summary>
        /// A tube along an arc in the X-Y plane, centred on the origin. The tube bends up at both ends by
        /// <paramref name="bendDegrees"/> in total. The radius shrinks to <paramref name="tipRadius"/> at both ends.
        /// </summary>
        public static SlimeMeshData Tube(float length, float radius, float tipRadius, float bendDegrees, int segments = 12, int sides = 8)
        {
            if (segments < 2) segments = 2;
            if (sides < 3) sides = 3;
            int rows = segments + 1, cols = sides + 1;
            var data = new SlimeMeshData
            {
                Positions = new float[rows * cols * 3],
                Normals = new float[rows * cols * 3],
                Uvs = new float[rows * cols * 2],
                Triangles = new int[segments * sides * 6]
            };
            float bend = bendDegrees * (float)Math.PI / 180f;
            // Arc radius from length and bend. A straight tube has no bend.
            float arc = bend > 1e-4f ? length / bend : 0f;
            for (int i = 0; i < rows; i++)
            {
                float t = i / (float)segments;
                // Centre point and forward direction along the path.
                float cx, cy, fx, fy;
                if (arc > 0f)
                {
                    float a = (t - 0.5f) * bend;
                    cx = arc * (float)Math.Sin(a);
                    cy = arc * (1f - (float)Math.Cos(a)) - arc * (1f - (float)Math.Cos(bend * 0.5f)) * 0.5f;
                    fx = (float)Math.Cos(a);
                    fy = (float)Math.Sin(a);
                }
                else
                {
                    cx = (t - 0.5f) * length;
                    cy = 0f;
                    fx = 1f;
                    fy = 0f;
                }
                // The path bends up, so a side normal in the plane points (-fy, fx).
                float nx = -fy, ny = fx;
                float taper = 1f - (float)Math.Pow(Math.Abs(2f * t - 1f), 3);
                float r = tipRadius + (radius - tipRadius) * taper;
                for (int j = 0; j < cols; j++)
                {
                    float ang = j / (float)sides * 2f * (float)Math.PI;
                    float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
                    float ox = nx * c, oy = ny * c, oz = s;
                    int v = i * cols + j;
                    data.Positions[v * 3] = cx + ox * r;
                    data.Positions[v * 3 + 1] = cy + oy * r;
                    data.Positions[v * 3 + 2] = oz * r;
                    data.Normals[v * 3] = ox;
                    data.Normals[v * 3 + 1] = oy;
                    data.Normals[v * 3 + 2] = oz;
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
