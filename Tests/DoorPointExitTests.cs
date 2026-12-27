using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorPointExitTests
    {
        private sealed class Walls
        {
            public readonly List<(P3 lo, P3 hi)> Boxes = new List<(P3, P3)>();
            public void Add(float x0, float x1, float y0, float y1, float z0, float z1) => Boxes.Add((new P3(x0, y0, z0), new P3(x1, y1, z1)));

            public bool SolidAt(P3 p)
            {
                foreach (var (lo, hi) in Boxes)
                    if (p.X >= lo.X && p.X <= hi.X && p.Y >= lo.Y && p.Y <= hi.Y && p.Z >= lo.Z && p.Z <= hi.Z) return true;
                return false;
            }

            public float? Nearest(P3 o, float dx, float dz)
            {
                float? best = null;
                for (float t = 0.05f; t <= 8f; t += 0.02f)
                    if (SolidAt(new P3(o.X + dx * t, o.Y, o.Z + dz * t))) { best = t; break; }
                return best;
            }

            public DoorPointResult Find(P3 point, (float x, float z) axis, float max)
                => DoorPointExit.Find(point, axis, max, Nearest, SolidAt, p => -0.04f);
        }

        private static Walls TwoStory()
        {
            var w = new Walls();
            // West wall x -7.05..-6.95 with a 1.6 m doorway at z -7.45..-5.85 and a header.
            w.Add(-7.05f, -6.95f, -1f, 8f, -14f, -7.45f);
            w.Add(-7.05f, -6.95f, -1f, 8f, -5.85f, 0f);
            w.Add(-7.05f, -6.95f, 2.4f, 8f, -7.45f, -5.85f);
            return w;
        }

        [Theory]
        [InlineData(-1f, 2f, -6.5f)]
        [InlineData(0f, 0f, 0f)]
        public void TwoStoryShipFindsTheWestDoorway(float cx, float cy, float cz)
        {
            var point = new P3(-8.48f, 0f, -6.69f);
            var ext = cx == 0f ? new P3(10f, 4f, 10f) : new P3(6f, 4f, 7f);
            var axis = DoorPointExit.SnapAxis(point, new P3(cx, cy, cz), ext);
            Assert.Equal((-1f, 0f), axis);
            var r = TwoStory().Find(point, axis, DoorPointExit.MaxInward(point, axis, new P3(cx, cy, cz), ext));
            Assert.True(r.Found, r.Reason);
            Assert.InRange(r.Threshold.X, -8f, -6f);
            Assert.True(Math.Abs(r.Threshold.X + 7f) < 1f && Math.Abs(r.Threshold.Z + 6.65f) < 1f);
            Assert.InRange(r.Width, 1.5f, 1.7f);
        }

        [Fact]
        public void StandardShipWithTheDoorInAnotherWall()
        {
            var w = new Walls();
            w.Add(-3f, -1f, -1f, 8f, 6f, 6.1f);       // south... north wall z 6..6.1 with a gap x -1..1
            w.Add(1f, 3f, -1f, 8f, 6f, 6.1f);
            w.Add(-1f, 1f, 2.4f, 8f, 6f, 6.1f);
            var point = new P3(0f, 0f, 7.5f);
            var axis = DoorPointExit.SnapAxis(point, new P3(0f, 2f, 1f), new P3(3f, 3f, 5f));
            Assert.Equal((0f, 1f), axis);
            var r = w.Find(point, axis, 4f);
            Assert.True(r.Found, r.Reason);
            Assert.InRange(r.Threshold.Z, 5.8f, 6.3f);
            Assert.InRange(r.Threshold.X, -0.2f, 0.2f);
        }

        [Fact]
        public void OpenWallFindsNothingAndFallbackUsesTheDoorPoint()
        {
            var point = new P3(-8.48f, 0f, -6.69f);
            var r = new Walls().Find(point, (-1f, 0f), 4f);
            Assert.False(r.Found);
            var (thr, width) = DoorPointExit.Fallback(point, (-1f, 0f));
            Assert.Equal(-6.98f, thr.X, 2);
            Assert.Equal(-6.69f, thr.Z, 2);
            Assert.Equal(1.6f, width, 2);
        }

        [Theory]
        [InlineData(-8.5f, -6.7f, 0f, 0f)]
        [InlineData(3f, 9f, -1f, 2f)]
        [InlineData(5f, 5f, 0f, 0f)]
        public void SnapAxisIsNeverDiagonal(float px, float pz, float cx, float cz)
        {
            var (x, z) = DoorPointExit.SnapAxis(new P3(px, 0f, pz), new P3(cx, 0f, cz), new P3(6f, 4f, 7f));
            Assert.True((Math.Abs(x) == 1f && z == 0f) || (Math.Abs(z) == 1f && x == 0f));
        }
    }
}
