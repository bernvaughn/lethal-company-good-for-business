using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class RoofRingTests
    {
        private const float Roof = 4f, Half = 16f, Gap = 1f;

        private static (float x, float y, float z) At(ShellOrbit o, float t) => OrbitShells.Position(o, t);

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(14)]
        [InlineData(40)]
        public void NoTwoSlotsOverlapAtAnyTime(int n)
        {
            var radii = Enumerable.Range(0, n).Select(i => 1.2f + (i % 4) * 0.4f).ToArray();
            var orbits = RoofRing.Layout(radii, Roof, Half, Gap);
            foreach (float t in new[] { 0f, 3f, 17.5f, 100f, 1234.5f })
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        var a = At(orbits[i], t); var b = At(orbits[j], t);
                        float d = (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));
                        Assert.True(d >= radii[i] + radii[j] + Gap - 2f * OrbitFloat.BobMeters - 0.05f, $"{i},{j} at {t}: {d}");
                    }
        }

        [Fact]
        public void EverySlotIsAboveTheRoofByItsRadius()
        {
            var radii = Enumerable.Repeat(2f, 30).ToArray();
            var orbits = RoofRing.Layout(radii, Roof, Half, Gap);
            for (int i = 0; i < orbits.Length; i++)
                foreach (float t in new[] { 0f, 7f, 90f })
                    Assert.True(At(orbits[i], t).y >= Roof + radii[i], $"{i}: {At(orbits[i], t).y}");
        }

        [Fact]
        public void RingsAreFlatAndSlow()
        {
            var orbits = RoofRing.Layout(new[] { 1.5f, 2f, 1.5f, 1.5f, 1.5f, 1.5f, 1.5f, 1.5f }, Roof, Half, Gap);
            foreach (var o in orbits)
            {
                Assert.Equal(0f, o.Tilt);
                float rc = (float)Math.Sqrt(o.Rho * o.Rho - o.Height * o.Height);
                Assert.True(Math.Abs(o.Omega) * rc <= RoofRing.LinearSpeed + 1e-3f);
                Assert.NotEqual(0f, o.Omega);
            }
        }

        [Fact]
        public void ABigPileStacksALayerHigher()
        {
            var orbits = RoofRing.Layout(Enumerable.Repeat(2f, 100).ToArray(), Roof, Half, Gap);
            Assert.True(orbits.Select(o => (int)Math.Round(o.Height)).Distinct().Count() > 1);
        }

        [Fact]
        public void NoSlimesNoOrbits() => Assert.Empty(RoofRing.Layout(new float[0], Roof, Half, Gap));
    }
}
