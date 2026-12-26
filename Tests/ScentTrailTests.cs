using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ScentTrailTests
    {
        private static List<(float x, float y, float z)> L() =>
            new List<(float x, float y, float z)> { (0, 0, 0), (10, 0, 0), (10, 0, 10) };

        [Fact]
        public void Length_SumsSegments() => Assert.Equal(20f, ScentTrail.Length(L()), 3);

        [Fact]
        public void Spacing_GivesCountAndStarts()
        {
            var d = ScentTrail.SpawnDistances(20f, 4f);
            Assert.Equal(5, d.Count);
            Assert.Equal(0f, d[0]);
            Assert.Equal(16f, d[4], 3);
        }

        [Fact]
        public void Cap_WidensSpacing()
        {
            var d = ScentTrail.SpawnDistances(1000f, 1f);
            Assert.Equal(ScentTrail.MaxMotes, d.Count);
            Assert.True(d[d.Count - 1] < 1000f);
            Assert.Equal(5f, d[1], 3);
        }

        [Fact]
        public void EmptyAndShortRoutes()
        {
            Assert.Empty(ScentTrail.SpawnDistances(0f, 4f));
            Assert.Empty(ScentTrail.SpawnDistances(10f, 0f));
            Assert.Equal(0f, ScentTrail.Length(new List<(float x, float y, float z)>()));
            Assert.Equal(0f, ScentTrail.Length(new List<(float x, float y, float z)> { (1, 1, 1) }));
            var (p, _) = ScentTrail.PointAt(new List<(float x, float y, float z)> { (1, 2, 3) }, 5f);
            Assert.Equal((1f, 2f, 3f), p);
        }

        [Fact]
        public void PointAt_AroundCorner()
        {
            var (p, dir) = ScentTrail.PointAt(L(), 15f);
            Assert.Equal(10f, p.x, 3);
            Assert.Equal(5f, p.z, 3);
            Assert.Equal(1f, dir.z, 3);
            var (e, ed) = ScentTrail.PointAt(L(), 99f);
            Assert.Equal(10f, e.z, 3);
            Assert.Equal(1f, ed.z, 3);
        }

        [Fact]
        public void Mote_MovesTowardRouteEnd()
        {
            float last = -1f;
            for (float t = 0f; t < 19.9f; t += 0.5f)
            {
                var m = ScentTrail.Mote(2f, 0f, t, 20f, ScentTrail.MoteSpeed, 20f);
                Assert.True(m.distance >= last);
                last = m.distance;
            }
        }

        [Fact]
        public void Mote_FadesAtStartAndEnd()
        {
            Assert.Equal(0f, ScentTrail.Mote(0f, 0f, 0f, 20f, 1f, 50f).alpha);
            Assert.Equal(1f, ScentTrail.Mote(0f, 0f, 10f, 20f, 1f, 50f).alpha);
            Assert.True(ScentTrail.Mote(0f, 0f, 19.99f, 20f, 1f, 50f).alpha < 0.01f);
        }

        [Fact]
        public void Mote_ClampsToLengthAndRenews()
        {
            Assert.Equal(5f, ScentTrail.Mote(4f, 0f, 15f, 20f, 1.2f, 5f).distance);
            var a = ScentTrail.Mote(0f, 0f, 3f, 20f, 1f, 50f);
            var b = ScentTrail.Mote(0f, 0f, 23f, 20f, 1f, 50f);
            Assert.Equal(a.distance, b.distance, 3);
        }

        [Fact]
        public void Lifetime_DoublesAboveFirstTooBig()
        {
            Assert.Equal(20f, ScentTrail.Lifetime(20f, 2, 2));
            Assert.Equal(40f, ScentTrail.Lifetime(20f, 3, 2));
        }

        [Fact]
        public void Phase_IsDeterministicAndInside()
        {
            Assert.Equal(ScentTrail.Phase(7, 20f), ScentTrail.Phase(7, 20f));
            for (int i = 0; i < 200; i++) Assert.InRange(ScentTrail.Phase(i, 20f), 0f, 20f);
        }
    }
}
