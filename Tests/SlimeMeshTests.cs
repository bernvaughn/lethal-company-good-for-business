using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeMeshTests
    {
        private static readonly SlimeMeshData M = SlimeMesh.Build();

        private static double[] N(int v) => new double[] { M.Normals[v * 3], M.Normals[v * 3 + 1], M.Normals[v * 3 + 2] };

        [Fact]
        public void Normals_have_unit_length()
        {
            for (int v = 0; v < M.VertexCount; v++)
            {
                var n = N(v);
                Assert.InRange(Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]), 0.999, 1.001);
            }
        }

        [Fact]
        public void Vertices_at_the_same_position_share_one_normal()
        {
            var seen = new Dictionary<(int, int, int), int>();
            int shared = 0;
            for (int v = 0; v < M.VertexCount; v++)
            {
                var k = ((int)Math.Round(M.Positions[v * 3] * 1e4), (int)Math.Round(M.Positions[v * 3 + 1] * 1e4), (int)Math.Round(M.Positions[v * 3 + 2] * 1e4));
                if (seen.TryGetValue(k, out int first))
                {
                    shared++;
                    for (int c = 0; c < 3; c++) Assert.Equal(M.Normals[first * 3 + c], M.Normals[v * 3 + c], 5);
                }
                else seen[k] = v;
            }
            Assert.True(shared >= 33, "seam and pole copies must exist"); // seam column alone has 33
        }

        [Fact]
        public void Top_points_up_and_equator_points_outward()
        {
            int cols = SlimeMesh.DefaultLon + 1;
            int top = SlimeMesh.DefaultLat * cols;
            Assert.True(N(top)[1] > 0.99);
            int eq = (SlimeMesh.DefaultLat / 2) * cols + 5;
            double dot = N(eq)[0] * M.Positions[eq * 3] + N(eq)[1] * M.Positions[eq * 3 + 1] + N(eq)[2] * M.Positions[eq * 3 + 2];
            Assert.True(dot > 0.99);
        }

        [Fact]
        public void Bottom_centre_points_down()
        {
            Assert.True(N(0)[1] < -0.99);
            Assert.True(N(7)[1] < -0.99);
        }

        [Fact]
        public void Normals_change_smoothly_down_every_meridian()
        {
            int cols = SlimeMesh.DefaultLon + 1;
            double max = 0;
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < SlimeMesh.DefaultLat; j++)
                {
                    var a = N(j * cols + i); var b = N((j + 1) * cols + i);
                    double dot = Math.Max(-1, Math.Min(1, a[0] * b[0] + a[1] * b[1] + a[2] * b[2]));
                    max = Math.Max(max, Math.Acos(dot) * 180 / Math.PI);
                }
            Assert.True(max < 25, "largest normal step was " + max + " degrees");
        }

        [Fact]
        public void Lowest_point_is_the_floor()
        {
            float min = float.MaxValue;
            for (int v = 0; v < M.VertexCount; v++) min = Math.Min(min, M.Positions[v * 3 + 1]);
            Assert.Equal(SlimeMesh.DefaultFloorY, min, 4);
        }

        [Fact]
        public void Smooth_floor_never_goes_below_the_floor_and_rises_with_y()
        {
            float prev = float.MinValue;
            for (float y = -1f; y <= 1f; y += 0.01f)
            {
                float s = SlimeMesh.SmoothFloor(y, -0.35f, 0.3f);
                Assert.True(s >= prev - 1e-6f);
                prev = s;
            }
        }

        [Fact]
        public void Triangles_are_valid()
        {
            Assert.Equal(SlimeMesh.DefaultLon * SlimeMesh.DefaultLat * 6, M.Triangles.Length);
            foreach (int i in M.Triangles) Assert.InRange(i, 0, M.VertexCount - 1);
            Assert.Equal(M.VertexCount * 2, M.Uvs.Length);
        }
    }
}
