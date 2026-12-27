using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class OrbitShellTests
    {
        private const float Clear = 14f;
        private const float Spread = 10f;

        private static float[] Radii(int n) => Enumerable.Range(0, n).Select(i => i % 3 == 0 ? 1.4f : i % 3 == 1 ? 2.1f : 3.0f).ToArray();

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
            => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

        private static float Len((float x, float y, float z) a) => Dist(a, (0f, 0f, 0f));

        [Theory]
        [InlineData(1)] [InlineData(5)] [InlineData(20)]
        public void SlimesKeepApartAndOutOfTheShip(int n)
        {
            var r = Radii(n);
            var orbits = OrbitShells.AssignShells(r, Clear, Spread, 42);
            for (float t = 0f; t < 600f; t += 3.3f)
            {
                var p = orbits.Select(o => OrbitShells.Position(o, t)).ToArray();
                for (int i = 0; i < n; i++)
                {
                    Assert.True(Len(p[i]) - r[i] >= Clear + OrbitFloat.Gap * 0.99f, $"slime {i} near the hull");
                    for (int j = i + 1; j < n; j++)
                        Assert.True(Dist(p[i], p[j]) >= r[i] + r[j] + OrbitFloat.Gap * 0.99f, $"slimes {i},{j} at t={t}");
                }
            }
        }

        [Theory]
        [InlineData(5)] [InlineData(12)]
        public void HeightsFillTheSpreadAndStayInsideIt(int n)
        {
            var orbits = OrbitShells.AssignShells(Radii(n), Clear, Spread, 7);
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var o in orbits)
                for (float t = 0f; t < 2000f; t += 7f)
                {
                    float y = OrbitShells.Position(o, t).y;
                    top = Math.Max(top, y); bottom = Math.Min(bottom, y);
                    Assert.InRange(y, -Spread - OrbitFloat.BobMeters - 0.01f, Spread + OrbitFloat.BobMeters + 0.01f);
                }
            Assert.True(top - bottom >= 0.6f * 2f * Spread, $"used {top - bottom} of {2 * Spread}");
        }

        [Fact]
        public void BothDirectionsAndLimits()
        {
            var orbits = OrbitShells.AssignShells(Radii(8), Clear, Spread, 3);
            Assert.Contains(orbits, o => o.Omega > 0f);
            Assert.Contains(orbits, o => o.Omega < 0f);
            foreach (var o in orbits)
            {
                Assert.InRange(o.Tilt, 0f, OrbitShells.MaxTiltDegrees * Math.PI / 180.0 + 1e-4);
                float linear = Math.Abs(o.Omega) * (float)Math.Sqrt(o.Rho * o.Rho - o.Height * o.Height);
                Assert.InRange(linear, OrbitShells.MinLinearSpeed - 0.01f, OrbitShells.MaxLinearSpeed + 0.01f);
            }
        }

        [Fact]
        public void TheSameSeedGivesTheSameOrbits()
        {
            var a = OrbitShells.AssignShells(Radii(6), Clear, Spread, 99);
            var b = OrbitShells.AssignShells(Radii(6), Clear, Spread, 99);
            Assert.Equal(a, b);
            Assert.NotEqual(a, OrbitShells.AssignShells(Radii(6), Clear, Spread, 100));
        }

        [Fact]
        public void AJoinerLeavesTheExistingOrbitsAndKeepsApart()
        {
            var r = Radii(4);
            var orbits = OrbitShells.AssignShells(r, Clear, Spread, 5);
            var copy = orbits.ToArray();
            var existing = orbits.Select((o, i) => (o, r[i])).ToList();
            var j = OrbitShells.AddJoiner(existing, 2.5f, Clear, Spread, 85f, 11);
            Assert.Equal(copy, orbits);
            for (float t = 0f; t < 500f; t += 4.1f)
            {
                var pj = OrbitShells.Position(j, t);
                Assert.True(Len(pj) - 2.5f >= Clear + OrbitFloat.Gap * 0.99f);
                for (int i = 0; i < 4; i++)
                    Assert.True(Dist(pj, OrbitShells.Position(orbits[i], t)) >= 2.5f + r[i] + OrbitFloat.Gap * 0.99f, $"joiner vs {i} at {t}");
            }
        }

        [Fact]
        public void AJoinerTakesAGapBetweenShellsWhenOneFits()
        {
            var existing = new List<(ShellOrbit, float)> { (new ShellOrbit(20f, 0f, 0f, 0f, 0.02f, 0f, 0f, 1f), 1.4f), (new ShellOrbit(60f, 0f, 0f, 0f, 0.02f, 0f, 0f, 1f), 1.4f) };
            var j = OrbitShells.AddJoiner(existing, 1.4f, Clear, Spread, 85f, 1);
            Assert.InRange(j.Rho, 20f, 60f);
        }

        [Fact]
        public void ReleaseDriftNeverEntersTheHullAndKeepsOrderedShells()
        {
            // A box hull around the centre; links hang under it and leave along the ray from the centre.
            var r = Radii(5);
            var depths = ShipChain.Depths(r);
            var pivot = (x: 0f, y: -4f, z: 0f); // hull bottom 4 m under the centre
            var orbits = OrbitShells.AssignShells(r, Clear, Spread, 21);
            for (int k = 0; k < 5; k++)
            {
                var pose = ShipChain.LinkPose(depths[k], 3f, (2f, 1f), 4f);
                var from = (x: pivot.x + pose.x, y: pivot.y + pose.y, z: pivot.z + pose.z);
                float start = 100f + (4 - k) * ShipChain.ReleaseIntervalSeconds;
                float dur = OrbitShells.DriftSeconds(from, from, orbits[k], start);
                float minAllowed = Math.Min(Len(from), orbits[k].Rho - OrbitFloat.BobMeters) - 0.01f;
                for (float t = start; t <= start + dur + 1f; t += 0.1f)
                {
                    var p = OrbitShells.DriftPath(from, from, orbits[k], start, t);
                    Assert.True(Len(p) >= minAllowed, $"link {k} closer to the centre at {t}");
                    Assert.False(Math.Abs(p.x) < 6f && Math.Abs(p.z) < 8f && Math.Abs(p.y) < 4f && k >= 0 && p.y > -4f, "inside the hull box");
                }
                var end = OrbitShells.DriftPath(from, from, orbits[k], start, start + dur + 1f);
                Assert.True(Dist(end, OrbitShells.Position(orbits[k], start + dur + 1f)) < 0.01f);
            }
        }

        [Fact]
        public void GatherKeepsTheLinksOrderedAndEndsAtTheAnchors()
        {
            var r = Radii(5);
            var depths = ShipChain.Depths(r);
            var orbits = OrbitShells.AssignShells(r, Clear, Spread, 8);
            float start = 50f;
            for (float t = start; t <= start + OrbitShells.GatherSeconds + 0.5f; t += 0.25f)
            {
                var p = new List<(float x, float y, float z)>();
                for (int k = 0; k < 5; k++)
                {
                    var pose = ShipChain.LinkPose(depths[k], t, (0f, 0f), 0f);
                    var anchor = (x: pose.x, y: -4f + pose.y, z: pose.z);
                    p.Add(OrbitShells.GatherPath(orbits[k], anchor, start, t));
                }
                for (int i = 0; i < 5; i++)
                    for (int j = i + 1; j < 5; j++)
                        Assert.True(Dist(p[i], p[j]) >= r[i] + r[j] + 0.4f, $"links {i},{j} at {t}");
            }
            for (int k = 0; k < 5; k++)
            {
                var pose = ShipChain.LinkPose(depths[k], start + 20f, (0f, 0f), 0f);
                var anchor = (x: pose.x, y: -4f + pose.y, z: pose.z);
                Assert.True(Dist(OrbitShells.GatherPath(orbits[k], anchor, start, start + 20f), anchor) < 0.01f);
            }
        }

        [Theory]
        [InlineData(4)] [InlineData(5)] [InlineData(13)] [InlineData(34)]
        public void ReleaseFromEveryStrandLinkStaysOutsideTheHullBox(int n)
        {
            var min = (x: -6f, z: -8f); var max = (x: 6f, z: 8f);
            const float bottom = -4f, top = 4f;
            float hingeY = bottom - ShipChain.PivotGap;
            var r = Radii(n);
            var slots = new ChainStrands.Layout(r, 0f, 4, 18f, min, max, (0f, 8f)).AddBatch(r, null);
            var order = Enumerable.Range(0, n).OrderBy(i => slots[i].Depth).ToArray();
            var orbits = OrbitShells.AssignShells(order.Select(i => r[i]).ToList(), Clear, Spread, 5);
            for (int k = 0; k < n; k++)
            {
                int i = order[k];
                foreach (float fold in new[] { 0.5f, 1f })
                foreach (float sway in new[] { 0f, 2f, 5f })
                {
                    var from = ChainStrands.Pose(slots[i].HingeX, slots[i].HingeZ, slots[i].Side, slots[i].Depth, r[i], fold, sway, (2f, 1f), 4f, hingeY);
                    float start = 100f + (n - 1 - k) * ShipChain.ReleaseIntervalSeconds;
                    float dur = OrbitShells.DriftSeconds(from, from, orbits[k], start);
                    for (float t = start; t <= start + dur + 1f; t += 0.25f)
                    {
                        var p = OrbitShells.DriftPath(from, from, orbits[k], start, t);
                        float dx = Math.Max(Math.Max(min.x - p.x, 0f), p.x - max.x);
                        float dy = Math.Max(Math.Max(bottom - p.y, 0f), p.y - top);
                        float dz = Math.Max(Math.Max(min.z - p.z, 0f), p.z - max.z);
                        float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        Assert.True(d >= r[i] * 0.98f, $"link {k} (slime {i}) {d:0.00} m from the hull at t={t}, fold {fold}");
                    }
                }
            }
        }
    }
}
