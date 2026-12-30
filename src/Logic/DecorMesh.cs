using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure meshes for the slime's added shapes. Unit shapes, a bake that places parts in body space, no game types.</summary>
    public static class DecorMesh
    {
        private sealed class Builder
        {
            public readonly List<float> P = new List<float>(), N = new List<float>();
            public readonly List<int> T = new List<int>();
            public int Count => P.Count / 3;
            public int Add(float x, float y, float z, float nx, float ny, float nz)
            {
                P.Add(x); P.Add(y); P.Add(z); N.Add(nx); N.Add(ny); N.Add(nz);
                return Count - 1;
            }
            public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
            public SlimeMeshData ToData() => new SlimeMeshData { Positions = P.ToArray(), Normals = N.ToArray(), Uvs = new float[Count * 2], Triangles = T.ToArray() };
        }

        /// <summary>A grid of vertices, rows by columns. Triangles wind the same way as the slime body, so the front faces out.</summary>
        private static void Grid(Builder b, int first, int rows, int cols)
        {
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < cols - 1; i++)
                {
                    int a = first + j * cols + i, c = a + cols;
                    b.Tri(a, a + 1, c);
                    b.Tri(a + 1, c + 1, c);
                }
        }

        /// <summary>Unit sphere, radius 1.</summary>
        public static SlimeMeshData Sphere(int lon = 12, int lat = 8)
        {
            var b = new Builder();
            for (int j = 0; j <= lat; j++)
            {
                double th = Math.PI * j / lat;
                float y = (float)-Math.Cos(th), ring = (float)Math.Sin(th);
                for (int i = 0; i <= lon; i++)
                {
                    double ph = 2.0 * Math.PI * i / lon;
                    float x = ring * (float)Math.Sin(ph), z = ring * (float)Math.Cos(ph);
                    b.Add(x, y, z, x, y, z);
                }
            }
            Grid(b, 0, lat + 1, lon + 1);
            return b.ToData();
        }

        /// <summary>Unit cylinder: radius 1, y from -1 to 1, with caps.</summary>
        public static SlimeMeshData Cylinder(int segs = 12)
        {
            var b = new Builder();
            for (int j = 0; j < 2; j++)
            {
                float y = j == 0 ? -1f : 1f;
                for (int i = 0; i <= segs; i++)
                {
                    double ph = 2.0 * Math.PI * i / segs;
                    float x = (float)Math.Sin(ph), z = (float)Math.Cos(ph);
                    b.Add(x, y, z, x, 0f, z);
                }
            }
            Grid(b, 0, 2, segs + 1);
            Cap(b, 0, segs, 0f, -1f, 0f, 0f, -1f, 0f, reverse: true);
            Cap(b, segs + 1, segs, 0f, 1f, 0f, 0f, 1f, 0f, reverse: false);
            return b.ToData();
        }

        // Copy the rim so the flat end has its own normals and meets the wall exactly.
        private static void Cap(Builder b, int rim, int segments, float x, float y, float z, float nx, float ny, float nz, bool reverse)
        {
            int centre = b.Add(x, y, z, nx, ny, nz);
            int first = b.Count;
            for (int i = 0; i <= segments; i++)
            {
                int p = 3 * (rim + i);
                b.Add(b.P[p], b.P[p + 1], b.P[p + 2], nx, ny, nz);
            }
            for (int i = first; i < first + segments; i++)
            {
                if (reverse) b.Tri(centre, i + 1, i);
                else b.Tri(centre, i, i + 1);
            }
        }

        /// <summary>Unit cube: half size 1, flat faces.</summary>
        public static SlimeMeshData Cube()
        {
            var b = new Builder();
            var faces = new (float nx, float ny, float nz, float ax, float ay, float az, float bx, float by, float bz)[]
            {
                (1, 0, 0, 0, 0, -1, 0, 1, 0), (-1, 0, 0, 0, 0, 1, 0, 1, 0),
                (0, 1, 0, 1, 0, 0, 0, 0, -1), (0, -1, 0, 1, 0, 0, 0, 0, 1),
                (0, 0, 1, 1, 0, 0, 0, 1, 0), (0, 0, -1, -1, 0, 0, 0, 1, 0),
            };
            foreach (var f in faces)
            {
                int s = b.Count;
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                    {
                        float a = i == 0 ? -1f : 1f, c = j == 0 ? -1f : 1f;
                        b.Add(f.nx + f.ax * a + f.bx * c, f.ny + f.ay * a + f.by * c, f.nz + f.az * a + f.bz * c, f.nx, f.ny, f.nz);
                    }
                // Wind so the face shows from outside: check the cross product against the normal and flip if needed.
                var p0 = (b.P[s * 3], b.P[s * 3 + 1], b.P[s * 3 + 2]);
                var p1 = (b.P[(s + 1) * 3], b.P[(s + 1) * 3 + 1], b.P[(s + 1) * 3 + 2]);
                var p2 = (b.P[(s + 2) * 3], b.P[(s + 2) * 3 + 1], b.P[(s + 2) * 3 + 2]);
                float ux = p1.Item1 - p0.Item1, uy = p1.Item2 - p0.Item2, uz = p1.Item3 - p0.Item3;
                float vx = p2.Item1 - p0.Item1, vy = p2.Item2 - p0.Item2, vz = p2.Item3 - p0.Item3;
                float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
                // Keep the grid order when the cross product points along the outward normal.
                bool outward = cx * f.nx + cy * f.ny + cz * f.nz > 0f;
                if (outward) { b.Tri(s, s + 1, s + 2); b.Tri(s + 1, s + 3, s + 2); }
                else { b.Tri(s, s + 2, s + 1); b.Tri(s + 1, s + 2, s + 3); }
            }
            return b.ToData();
        }

        /// <summary>
        /// A torus of major radius <paramref name="major"/> and tube radius <paramref name="minor"/>. It lies in the XZ plane, axis y.
        /// The arc runs from <paramref name="startDeg"/> by <paramref name="arcDeg"/> degrees; angle 0 is +x and +90 is +z.
        /// </summary>
        public static SlimeMeshData Torus(float major, float minor, float arcDeg = 360f, int segs = 16, int tubeSegs = 6, float startDeg = 0f)
        {
            var b = new Builder();
            float arc = arcDeg * (float)Math.PI / 180f, start = startDeg * (float)Math.PI / 180f;
            for (int i = 0; i <= segs; i++)
            {
                float a = start + arc * i / segs;
                float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                for (int j = 0; j <= tubeSegs; j++)
                {
                    double t = 2.0 * Math.PI * j / tubeSegs;
                    float ct = (float)Math.Cos(t), st = (float)Math.Sin(t);
                    float r = major + minor * ct;
                    b.Add(r * ca, minor * st, r * sa, ct * ca, st, ct * sa);
                }
            }
            Grid(b, 0, segs + 1, tubeSegs + 1);
            if (arcDeg < 360f)
            {
                // The tube rim winds along the arc tangent (-sin a, 0, cos a).
                for (int end = 0; end < 2; end++)
                {
                    int row = end * segs;
                    float a = start + arc * row / segs;
                    float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                    float direction = end == 0 ? -1f : 1f;
                    Cap(b, row * (tubeSegs + 1), tubeSegs, major * ca, 0f, major * sa,
                        -direction * sa, 0f, direction * ca, reverse: end == 0);
                }
            }
            return b.ToData();
        }

        private const float WideRadius = 1f / 3f; // The body has unit radius.
        private const int WideSegments = 24;

        /// <summary>The unit mesh for a shape. Torus parts use <see cref="Torus"/> with their own radii.</summary>
        public static SlimeMeshData ForPart(DecorPart p)
        {
            switch (p.Shape)
            {
                case DecorShape.Sphere: return Sphere();
                case DecorShape.Cylinder:
                    return Cylinder(Math.Max(p.Scale.X, p.Scale.Z) > WideRadius ? WideSegments : 12);
                case DecorShape.Cube: return Cube();
                default:
                    int segments = 16;
                    if (p.Extent > WideRadius)
                        segments = Math.Max(segments, (int)Math.Ceiling(WideSegments * p.TorusArcDeg / 360f));
                    return Torus(p.TorusMajor, p.TorusMinor, p.TorusArcDeg, segments, startDeg: p.TorusStartDeg);
            }
        }

        /// <summary>Rotate like Unity's Quaternion.Euler: z first, then x, then y. Degrees.</summary>
        public static (float X, float Y, float Z) Rotate((float X, float Y, float Z) v, (float X, float Y, float Z) euler)
        {
            float x = v.X, y = v.Y, z = v.Z;
            double rz = euler.Z * Math.PI / 180.0, rx = euler.X * Math.PI / 180.0, ry = euler.Y * Math.PI / 180.0;
            float c = (float)Math.Cos(rz), s = (float)Math.Sin(rz);
            float x1 = x * c - y * s, y1 = x * s + y * c; x = x1; y = y1;
            c = (float)Math.Cos(rx); s = (float)Math.Sin(rx);
            float y2 = y * c - z * s, z2 = y * s + z * c; y = y2; z = z2;
            c = (float)Math.Cos(ry); s = (float)Math.Sin(ry);
            float x3 = x * c + z * s, z3 = -x * s + z * c; x = x3; z = z3;
            return (x, y, z);
        }

        /// <summary>Place parts in body space and join them into one mesh. Scale first, then rotate, then move.</summary>
        public static SlimeMeshData Bake(IEnumerable<DecorPart> parts)
        {
            var pos = new List<float>(); var nor = new List<float>(); var tri = new List<int>();
            foreach (var part in parts)
            {
                var m = ForPart(part);
                int baseIndex = pos.Count / 3;
                for (int i = 0; i < m.VertexCount; i++)
                {
                    var p = Rotate((m.Positions[i * 3] * part.Scale.X, m.Positions[i * 3 + 1] * part.Scale.Y, m.Positions[i * 3 + 2] * part.Scale.Z), part.Euler);
                    pos.Add(p.X + part.Pos.X); pos.Add(p.Y + part.Pos.Y); pos.Add(p.Z + part.Pos.Z);
                    // A normal scales by the inverse.
                    var n = Rotate((m.Normals[i * 3] / Math.Max(part.Scale.X, 1e-4f), m.Normals[i * 3 + 1] / Math.Max(part.Scale.Y, 1e-4f), m.Normals[i * 3 + 2] / Math.Max(part.Scale.Z, 1e-4f)), part.Euler);
                    float len = (float)Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
                    if (len < 1e-6f) len = 1f;
                    nor.Add(n.X / len); nor.Add(n.Y / len); nor.Add(n.Z / len);
                }
                foreach (var t in m.Triangles) tri.Add(t + baseIndex);
            }
            return new SlimeMeshData { Positions = pos.ToArray(), Normals = nor.ToArray(), Uvs = new float[pos.Count / 3 * 2], Triangles = tri.ToArray() };
        }

        /// <summary>Six times the signed volume of a mesh. Positive for the same winding as <see cref="SlimeMesh"/>.</summary>
        public static float SignedVolume6(SlimeMeshData m)
        {
            float v = 0f;
            for (int t = 0; t < m.Triangles.Length; t += 3)
            {
                int a = m.Triangles[t] * 3, b = m.Triangles[t + 1] * 3, c = m.Triangles[t + 2] * 3;
                float ax = m.Positions[a], ay = m.Positions[a + 1], az = m.Positions[a + 2];
                float bx = m.Positions[b], by = m.Positions[b + 1], bz = m.Positions[b + 2];
                float cx = m.Positions[c], cy = m.Positions[c + 1], cz = m.Positions[c + 2];
                v += ax * (by * cz - bz * cy) - ay * (bx * cz - bz * cx) + az * (bx * cy - by * cx);
            }
            return v;
        }
    }
}
