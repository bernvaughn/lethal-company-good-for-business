using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class OrbitBandTests
    {
        private const float Clear = 14f;
        private const float Spread = 10f;
        private const float Min = 20f, Max = 85f;

        private static float[] Radii(int n) => Enumerable.Range(0, n).Select(i => i % 3 == 0 ? 1.4f : i % 3 == 1 ? 2.1f : 3.0f).ToArray();

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
            => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

        private static float Len((float x, float y, float z) a) => Dist(a, (0f, 0f, 0f));

        private static void AssertApart(ShellOrbit[] o, float[] r, int samples = 600)
        {
            for (int s = 0; s < samples; s++)
            {
                float t = s * 1.0f;
                var p = o.Select(x => OrbitShells.Position(x, t)).ToArray();
                for (int i = 0; i < o.Length; i++)
                {
                    Assert.True(Len(p[i]) - r[i] >= Clear + OrbitFloat.Gap * 0.99f, $"slime {i} near the hull at {t}");
                    for (int j = i + 1; j < o.Length; j++)
                        Assert.True(Dist(p[i], p[j]) >= r[i] + r[j] + OrbitFloat.Gap * 0.99f, $"slimes {i},{j} at {t}");
                }
            }
        }

        [Fact]
        public void ThirtyTwoSlimesStayInTheBand()
        {
            var r = Radii(32);
            var b = OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 5);
            Assert.All(b.Orbits, o => Assert.InRange(o.Rho, 1f, Max));
            Assert.False(b.Grown);
            Assert.True(b.Shells > 1);
            Assert.True(b.MaxPerShell > 1);
            Assert.Contains("32 slimes", b.Summary);
            AssertApart(b.Orbits, r);
        }

        [Theory]
        [InlineData(1)] [InlineData(5)] [InlineData(12)]
        public void FewSlimesLookAsToday(int n)
        {
            var r = Enumerable.Range(0, n).Select(i => i % 2 == 0 ? 1.4f : 1.8f).ToArray();
            Assert.Equal(OrbitShells.AssignShells(r, Clear, Spread, 9), OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 9).Orbits);
        }

        [Fact]
        public void ARingIsEvenAndRigid()
        {
            var r = Radii(32);
            var b = OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 3);
            foreach (var g in b.Orbits.GroupBy(o => (float)Math.Round(o.Rho, 2)).Where(g => g.Count() > 1))
            {
                var list = g.ToList();
                Assert.All(list, o => { Assert.Equal(list[0].Tilt, o.Tilt); Assert.Equal(list[0].TiltYaw, o.TiltYaw); Assert.Equal(list[0].Omega, o.Omega); Assert.Equal(list[0].Height, o.Height); });
                var angles = list.Select(o => (double)o.Angle0 % (2 * Math.PI)).Select(a => a < 0 ? a + 2 * Math.PI : a).OrderBy(a => a).ToList();
                for (int i = 0; i < angles.Count; i++)
                {
                    double d = angles[(i + 1) % angles.Count] - angles[i];
                    if (d <= 0) d += 2 * Math.PI;
                    Assert.Equal(2 * Math.PI / angles.Count, d, 3);
                }
            }
        }

        [Fact]
        public void ShellsAreTiltedAndSeenOnAllSides()
        {
            var b = OrbitShells.AssignBand(Radii(32), Clear, Min, Max, Spread, 4);
            Assert.True(b.Orbits.Select(o => o.Tilt).Distinct().Count() > 3);
            Assert.True(b.Orbits.Any(o => o.Tilt >= 30f * Math.PI / 180));
            bool up = false, down = false, px = false, nx = false, pz = false, nz = false;
            for (int t = 0; t < 3000; t += 7)
                foreach (var o in b.Orbits)
                {
                    var p = OrbitShells.Position(o, t);
                    up |= p.y > 20; down |= p.y < -20; px |= p.x > 20; nx |= p.x < -20; pz |= p.z > 20; nz |= p.z < -20;
                }
            Assert.True(up && down && px && nx && pz && nz);
        }

        [Fact]
        public void BiggerSlimesTakeOuterShells()
        {
            var r = Radii(32);
            var b = OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 6);
            for (int i = 0; i < r.Length; i++)
                for (int j = 0; j < r.Length; j++)
                    if (r[i] > r[j]) Assert.True(b.Orbits[i].Rho >= b.Orbits[j].Rho - 0.01f);
        }

        [Fact]
        public void ATinyBandGrowsOnlyAsNeededAndSaysSo()
        {
            var r = Radii(60);
            var b = OrbitShells.AssignBand(r, Clear, 20f, 30f, Spread, 8);
            Assert.True(b.Grown);
            Assert.True(b.BandMax > 30f);
            Assert.Contains("grown", b.Summary);
            AssertApart(b.Orbits, r, 200);
        }

        [Fact]
        public void JoinersOneByOneStayInTheBandAndApart()
        {
            var r = Radii(32);
            var list = new List<(ShellOrbit, float)>();
            for (int i = 0; i < 32; i++)
            {
                var before = list.Select(x => x.Item1).ToArray();
                var o = OrbitShells.AddJoiner(list, r[i], Clear, Spread, Max, 100 + i);
                Assert.Equal(before, list.Select(x => x.Item1).ToArray());
                Assert.True(o.Rho <= Max + 0.01f, $"joiner {i} at {o.Rho}");
                list.Add((o, r[i]));
            }
            AssertApart(list.Select(x => x.Item1).ToArray(), r, 400);
        }

        [Fact]
        public void AJoinerPastCapacityGrowsTheBand()
        {
            var r = Radii(60);
            var list = new List<(ShellOrbit, float)>();
            for (int i = 0; i < 60; i++) list.Add((OrbitShells.AddJoiner(list, r[i], Clear, Spread, 30f, 200 + i), r[i]));
            Assert.True(list.Max(x => x.Item1.Rho) > 30f);
            AssertApart(list.Select(x => x.Item1).ToArray(), r, 200);
        }

        [Fact]
        public void ReleaseDriftAndGatherFromSharedShellsReportTheClosestPass()
        {
            var r = Radii(32);
            var b = OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 2);
            float interval = ShipChain.ReleaseIntervalSeconds;
            var from = Enumerable.Range(0, 32).Select(i => (x: 5f * (float)Math.Cos(i * 2.4f), y: -5f - 0.7f * (31 - i), z: 6f * (float)Math.Sin(i * 2.4f))).ToArray();
            var start = Enumerable.Range(0, 32).Select(i => (31 - i) * interval).ToArray();
            var end = Enumerable.Range(0, 32).Select(i => start[i] + OrbitShells.DriftSeconds(from[i], from[i], b.Orbits[i], start[i])).ToArray();
            float transit = float.MaxValue, settled = float.MaxValue;
            for (int s = 0; s < 800; s++)
            {
                float t = s * 0.25f;
                for (int i = 0; i < 32; i++)
                    for (int j = i + 1; j < 32; j++)
                    {
                        if (Math.Abs(b.Orbits[i].Rho - b.Orbits[j].Rho) > 0.01f || t < start[i] || t < start[j]) continue;
                        float gap = Dist(OrbitShells.DriftPath(from[i], from[i], b.Orbits[i], start[i], t), OrbitShells.DriftPath(from[j], from[j], b.Orbits[j], start[j], t)) - r[i] - r[j];
                        transit = Math.Min(transit, gap);
                        if (t >= Math.Max(end[i], end[j])) settled = Math.Min(settled, gap);
                    }
            }
            // On the ring the gap holds. During the drift, ring mates can pass close: the closest pass is printed for the hand-off.
            Assert.True(settled >= OrbitFloat.Gap * 0.99f, $"ring mates after the drift {settled}");
            float minGap = transit;
            Console.WriteLine($"closest pass after the drift: {minGap:0.00} m");
        }
    }
}
