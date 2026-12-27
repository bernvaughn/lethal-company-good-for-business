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

        private static float RingMateGap(ShellOrbit[] o, float[] r, int i, int j, Func<int, float, (float x, float y, float z)> pos, float t)
            => Dist(pos(i, t), pos(j, t)) - r[i] - r[j];

        [Fact]
        public void RingMatesNeverPassEachOtherDuringTheReleaseDrift()
        {
            var r = Radii(32);
            var b = OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 2);
            var from = Enumerable.Range(0, 32).Select(i => (x: 5f * (float)Math.Cos(i * 2.4f), y: -5f - 0.7f * (31 - i), z: 6f * (float)Math.Sin(i * 2.4f))).ToArray();
            // Release order: link 31 first.
            var order = Enumerable.Range(0, 32).Reverse().ToArray();
            var sched = OrbitShells.ReleaseSchedule(order.Select(i => b.Orbits[i]).ToList(), order.Select(i => from[i]).ToList(), ShipChain.ReleaseIntervalSeconds);
            var start = new float[32];
            for (int k = 0; k < 32; k++) start[order[k]] = sched[k];
            float closest = float.MaxValue;
            for (float t = 0f; t < sched.Max() + 60f; t += 0.25f)
                for (int i = 0; i < 32; i++)
                    for (int j = i + 1; j < 32; j++)
                    {
                        if (Math.Abs(b.Orbits[i].Rho - b.Orbits[j].Rho) > 0.01f || t < Math.Min(start[i], start[j])) continue;
                        float gap = RingMateGap(b.Orbits, r, i, j, (k, tt) => OrbitShells.DriftPath(from[k], from[k], b.Orbits[k], start[k], tt), t);
                        closest = Math.Min(closest, gap);
                    }
            Console.WriteLine($"closest ring mate pass in the drift: {closest:0.00} m, last start {sched.Max():0.0} s");
            Assert.True(closest >= 0f, $"ring mates overlap in the drift by {-closest}");
            Assert.True(sched.Max() < 300f, "the release takes too long");
        }

        [Fact]
        public void RingMatesNeverPassEachOtherDuringTheGather()
        {
            var r = Radii(32);
            var b = OrbitShells.AssignBand(r, Clear, Min, Max, Spread, 2);
            // Links hang one under the other, a body width apart (several strands side by side).
            var depths = new float[32];
            for (int i = 1; i < 32; i++) depths[i] = depths[i - 1] + 7f;
            var anchor = Enumerable.Range(0, 32).Select(i => (x: ((i % 8) - 3.5f) * 8f, y: -5f - depths[i / 8 * 2], z: 0f)).ToArray();
            var start = OrbitShells.GatherSchedule(b.Orbits);
            float closest = float.MaxValue;
            for (float t = 0f; t < start.Max() + OrbitShells.GatherSeconds + 2f; t += 0.25f)
                for (int i = 0; i < 32; i++)
                    for (int j = i + 1; j < 32; j++)
                    {
                        if (Math.Abs(b.Orbits[i].Rho - b.Orbits[j].Rho) > 0.01f) continue;
                        // Only while both are out on their sphere: near the chain, anchors and links are the chain's own business.
                        var pi = OrbitShells.GatherPath(b.Orbits[i], anchor[i], start[i], t); var pj = OrbitShells.GatherPath(b.Orbits[j], anchor[j], start[j], t);
                        if (Len(pi) < b.Orbits[i].Rho * 0.8f || Len(pj) < b.Orbits[j].Rho * 0.8f) continue;
                        float gap = RingMateGap(b.Orbits, r, i, j, (k, tt) => OrbitShells.GatherPath(b.Orbits[k], anchor[k], start[k], tt), t);
                        if (gap < 0.5f) Console.WriteLine($"GATHER {i},{j} t={t} st {start[i]:0.0},{start[j]:0.0} gap {gap:0.00} pos {OrbitShells.GatherPath(b.Orbits[i], anchor[i], start[i], t)} {OrbitShells.GatherPath(b.Orbits[j], anchor[j], start[j], t)}");
                        closest = Math.Min(closest, gap);
                    }
            Console.WriteLine($"closest ring mate pass in the gather: {closest:0.00} m, last start {start.Max():0.0} s");
            Assert.True(closest >= 0f, $"ring mates overlap in the gather by {-closest}");
        }
    }
}
