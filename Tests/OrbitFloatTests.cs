using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class OrbitFloatTests
    {
        private const float Clear = 12f;

        private static float[] Radii(int n)
        {
            var r = new float[n];
            for (int i = 0; i < n; i++) r[i] = i % 3 == 0 ? 1.4f : i % 3 == 1 ? 2.1f : 3.0f;
            return r;
        }

        private static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
            => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

        [Theory]
        [InlineData(1)] [InlineData(5)] [InlineData(20)]
        public void SlimesKeepApartAndOutOfTheShip(int n)
        {
            var radii = Radii(n);
            var slots = OrbitFloat.Layout(radii, Clear, OrbitFloat.Gap, 100f);
            for (float t = 100f; t < 100f + 400f; t += 5f)
            {
                var pos = new List<(float x, float y, float z)>();
                foreach (var s in slots) pos.Add(OrbitFloat.Position(s, t));
                for (int i = 0; i < n; i++)
                {
                    Assert.True(Dist(pos[i], (0, 0, 0)) >= Clear + radii[i] - 0.001f, $"slime {i} inside the ship clear radius at {t}");
                    for (int j = i + 1; j < n; j++)
                        Assert.True(Dist(pos[i], pos[j]) >= radii[i] + radii[j] + OrbitFloat.Gap - 0.01f, $"slimes {i} and {j} touch at {t}");
                }
            }
        }

        [Fact]
        public void BiggerSlimesNeverFloatNearer()
        {
            var radii = Radii(20);
            var slots = OrbitFloat.Layout(radii, Clear, OrbitFloat.Gap, 0f);
            for (int i = 0; i < radii.Length; i++)
                for (int j = 0; j < radii.Length; j++)
                    if (radii[i] < radii[j]) Assert.True(slots[i].Distance <= slots[j].Distance);
            float min = float.MaxValue, max = 0f;
            foreach (var sl in slots) { min = Math.Min(min, sl.Distance); max = Math.Max(max, sl.Distance); }
            Assert.True(min < max); // 20 slimes need more than one ring
        }

        [Fact]
        public void LayoutIsTheSameForTheSameInput()
        {
            var a = OrbitFloat.Layout(Radii(12), Clear, OrbitFloat.Gap, 50f);
            var b = OrbitFloat.Layout(Radii(12), Clear, OrbitFloat.Gap, 50f);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.Equal(a[i].Angle0, b[i].Angle0);
                Assert.Equal(a[i].Distance, b[i].Distance);
                Assert.Equal(a[i].Phase, b[i].Phase);
            }
        }

        [Fact]
        public void AFarSlimeDriftsAtTheSetSpeed()
        {
            var s = OrbitFloat.Layout(new[] { 2.0f }, Clear, OrbitFloat.Gap, 0f)[0];
            var p0 = OrbitFloat.Position(s, 0f);
            var p1 = OrbitFloat.Position(s, 1f);
            float flat = (float)Math.Sqrt((p1.x - p0.x) * (p1.x - p0.x) + (p1.z - p0.z) * (p1.z - p0.z));
            Assert.InRange(flat, 0.35f, 0.45f);
        }

        [Fact]
        public void GlideStartsAtFromAndEndsAtTo()
        {
            var from = (1f, 2f, 3f);
            var to = (11f, 12f, 13f);
            Assert.Equal(from, OrbitFloat.Glide(from, to, 0f, 4f));
            Assert.Equal(to, OrbitFloat.Glide(from, to, 9f, 4f));
        }

        [Fact]
        public void ClearRadiusAddsTheMargin()
        {
            float r = OrbitFloat.ClearRadius(new[] { (3f, 0f, 4f), (1f, 0f, 0f) }, (0f, 0f, 0f), 3f);
            Assert.Equal(8f, r, 3);
        }

        [Fact]
        public void EmptyLayoutIsEmpty() => Assert.Empty(OrbitFloat.Layout(new float[0], Clear, OrbitFloat.Gap, 0f));

        [Fact]
        public void ALongFlightTakesLongerAndArcs()
        {
            Assert.Equal(OrbitFloat.LiftSeconds, OrbitFloat.LiftDuration(5f));
            Assert.True(OrbitFloat.LiftDuration(80f) > OrbitFloat.LiftSeconds);
            Assert.Equal(0f, OrbitFloat.ArcHeight(80f, 0f, 10f), 3);
            Assert.Equal(0f, OrbitFloat.ArcHeight(80f, 10f, 10f), 3);
            Assert.True(OrbitFloat.ArcHeight(80f, 5f, 10f) > 5f);
            Assert.Equal(0f, OrbitFloat.ArcHeight(5f, 2f, 4f));
        }

        [Fact]
        public void TheEndOfAFarFlightIsOutsideTheShipClearRadius()
        {
            // The slot, not the deck or the room, is where a flight ends: every slot is outside the clear radius.
            var radii = Radii(7);
            foreach (var s in OrbitFloat.Layout(radii, Clear, OrbitFloat.Gap, 0f)) Assert.True(s.Distance > Clear);
        }

        [Fact]
        public void SlotHeightsStayInsideTheSpreadAndDiffer()
        {
            const float spread = 6f;
            var radii = Radii(12);
            var slots = OrbitFloat.Layout(radii, Clear, OrbitFloat.Gap, 0f, spread);
            var heights = new HashSet<float>();
            foreach (var s in slots)
            {
                Assert.InRange(s.Height, -spread * OrbitFloat.MaxSizeSpread - 0.001f, spread * OrbitFloat.MaxSizeSpread + 0.001f);
                heights.Add(s.Height);
            }
            Assert.True(heights.Count >= 2);
            Assert.Contains(slots, s => s.Height > 0f);
            Assert.Contains(slots, s => s.Height < 0f);
        }

        [Fact]
        public void BiggerSlimesMayUseMoreOfTheSpread()
        {
            var small = OrbitFloat.Layout(new[] { 1.4f, 1.4f, 1.4f }, Clear, OrbitFloat.Gap, 0f, 6f);
            foreach (var s in small) Assert.InRange(s.Height, -6f - 0.001f, 6f + 0.001f);
        }

        [Fact]
        public void NoSpreadMeansOneHeight()
        {
            foreach (var s in OrbitFloat.Layout(Radii(6), Clear, OrbitFloat.Gap, 0f, 0f)) Assert.Equal(0f, s.Height);
        }

        [Fact]
        public void EverySlimeHasItsOwnBobPhaseAndSpeed()
        {
            var slots = OrbitFloat.Layout(Radii(20), Clear, OrbitFloat.Gap, 0f, 6f);
            var phases = new HashSet<float>();
            var speeds = new HashSet<float>();
            foreach (var s in slots)
            {
                phases.Add(s.Phase);
                speeds.Add(s.BobSpeed);
                Assert.InRange(s.BobSpeed, OrbitFloat.MinBobSpeed - 1e-4f, OrbitFloat.MaxBobSpeed + 1e-4f);
            }
            Assert.Equal(20, phases.Count);
            Assert.Equal(20, speeds.Count);
        }

        [Theory]
        [InlineData(2)] [InlineData(9)] [InlineData(20)]
        public void SpacingHoldsInThreeDimensionsWithHeights(int n)
        {
            var radii = Radii(n);
            var slots = OrbitFloat.Layout(radii, Clear, OrbitFloat.Gap, 10f, 6f);
            for (float t = 10f; t < 400f; t += 7f)
            {
                var pos = new List<(float x, float y, float z)>();
                foreach (var s in slots) pos.Add(OrbitFloat.Position(s, t));
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                        Assert.True(Dist(pos[i], pos[j]) >= radii[i] + radii[j] + OrbitFloat.Gap - 0.01f, $"slimes {i} and {j} touch at {t}");
            }
        }

        [Fact]
        public void HeightedLayoutIsTheSameForTheSameInput()
        {
            var a = OrbitFloat.Layout(Radii(12), Clear, OrbitFloat.Gap, 50f, 6f);
            var b = OrbitFloat.Layout(Radii(12), Clear, OrbitFloat.Gap, 50f, 6f);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.Equal(a[i].Height, b[i].Height);
                Assert.Equal(a[i].BobSpeed, b[i].BobSpeed);
            }
        }
    }
}
