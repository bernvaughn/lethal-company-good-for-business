using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The drift from the door to a ring slot stays outside the ship. Ship-local space, ring centre at the origin.</summary>
    public class OrbitPathTests
    {
        // A two-story cabin: x -5..5, y -4..4, z -7..7. The door is in the +x wall. The deck is a slab outside it.
        private const float CabinX = 5f, CabinY = 4f, CabinZ = 7f;
        private const float DeckInner = 5f, DeckOuter = 8f, DeckHalfZ = 2f, DeckTopY = -3f;
        private const float BodyRadius = 1.4f;
        private const float Clear = 14f; // flat distance from the centre to the farthest hull point (8, 2) plus a margin

        private static (float x, float y, float z) DeckStart => (7f, DeckTopY + BodyRadius, 0f);

        private static bool TouchesCabin((float x, float y, float z) p, float r)
        {
            float cx = Math.Max(-CabinX, Math.Min(CabinX, p.x));
            float cy = Math.Max(-CabinY, Math.Min(CabinY, p.y));
            float cz = Math.Max(-CabinZ, Math.Min(CabinZ, p.z));
            float dx = p.x - cx, dy = p.y - cy, dz = p.z - cz;
            return dx * dx + dy * dy + dz * dz < r * r;
        }

        private static bool BelowDeckTop((float x, float y, float z) p, float r)
        {
            bool over = p.x + r > DeckInner && p.x - r < DeckOuter && Math.Abs(p.z) - r < DeckHalfZ;
            return over && p.y - r < DeckTopY - 1e-3f;
        }

        [Theory]
        [InlineData(1)] [InlineData(5)] [InlineData(12)] [InlineData(20)]
        public void ThePathFromTheDeckNeverTouchesTheHull(int n)
        {
            var radii = new float[n];
            for (int i = 0; i < n; i++) radii[i] = BodyRadius;
            var slots = OrbitFloat.Layout(radii, Clear, OrbitFloat.Gap, 40f, 6f);
            var outward = (1f, 0f);
            foreach (var slot in slots)
            {
                float start = 40f;
                float seconds = OrbitFloat.DriftSeconds(DeckStart, outward, slot, start);
                Assert.True(seconds > 0f);
                var last = DeckStart;
                for (float t = 0f; t <= seconds + 1f; t += 0.05f)
                {
                    var p = OrbitFloat.DriftPath(DeckStart, outward, slot, start, start + t);
                    Assert.False(TouchesCabin(p, BodyRadius), $"slot {slot.Angle0} touches the cabin at {t}");
                    Assert.False(BelowDeckTop(p, BodyRadius), $"slot {slot.Angle0} sinks into the deck at {t}");
                    float step = (float)Math.Sqrt((p.x - last.x) * (p.x - last.x) + (p.y - last.y) * (p.y - last.y) + (p.z - last.z) * (p.z - last.z));
                    Assert.True(step < 0.5f, $"jump of {step} m at {t}");
                    last = p;
                }
                var end = OrbitFloat.DriftPath(DeckStart, outward, slot, start, start + seconds);
                var pos = OrbitFloat.Position(slot, start + seconds);
                Assert.InRange(Math.Abs(end.x - pos.x) + Math.Abs(end.y - pos.y) + Math.Abs(end.z - pos.z), 0f, 0.01f);
            }
        }

        [Fact]
        public void AFarSlimeFliesInAlongTheRadiusAndStaysOutside()
        {
            var slot = OrbitFloat.Layout(new[] { BodyRadius }, Clear, OrbitFloat.Gap, 0f, 6f)[0];
            var from = (60f, 12f, -40f);
            float seconds = OrbitFloat.DriftSeconds(from, (1f, 0f), slot, 0f);
            for (float t = 0f; t <= seconds; t += 0.05f)
            {
                var p = OrbitFloat.DriftPath(from, (1f, 0f), slot, 0f, t);
                Assert.True(Math.Sqrt(p.x * p.x + p.z * p.z) >= slot.Distance - 0.01f);
            }
        }

        [Fact]
        public void ARingSlimeThatIsRelaidMovesAlongTheRingOnly()
        {
            var a = OrbitFloat.Layout(new[] { BodyRadius, BodyRadius }, Clear, OrbitFloat.Gap, 0f, 6f);
            var from = OrbitFloat.Position(a[0], 0f);
            var slot = a[1];
            float seconds = OrbitFloat.DriftSeconds(from, (from.x, from.z), slot, 0f);
            for (float t = 0f; t <= seconds; t += 0.1f)
            {
                var p = OrbitFloat.DriftPath(from, (from.x, from.z), slot, 0f, t);
                Assert.True(Math.Sqrt(p.x * p.x + p.z * p.z) >= Math.Min(slot.Distance, Math.Sqrt(from.x * from.x + from.z * from.z)) - 0.01f);
            }
        }
    }
}
