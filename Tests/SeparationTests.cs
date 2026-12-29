using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SeparationTests
    {
        [Fact]
        public void EvenALowerIdMovesAsideForARescuer()
        {
            Assert.True(Separation.ShouldYield(2, 5, 0.1f, 0.2f, 0.2f, true));
            Assert.False(Separation.ShouldYield(5, 2, 0.1f, 0.2f, 0.2f, false, true));
            Assert.False(Separation.ShouldYield(2, 5, 1f, 0.2f, 0.2f, true));
        }

        [Fact]
        public void HigherIdYieldsOnOverlap() => Assert.True(Separation.ShouldYield(5, 2, 0.1f, 0.2f, 0.2f));

        [Fact]
        public void LowerIdStays() => Assert.False(Separation.ShouldYield(2, 5, 0.1f, 0.2f, 0.2f));

        [Fact]
        public void TouchingIsNotOverlap() => Assert.False(Separation.ShouldYield(5, 2, 0.38f, 0.2f, 0.2f));

        [Fact]
        public void FarApartStays() => Assert.False(Separation.ShouldYield(5, 2, 2f, 0.2f, 0.2f));

        [Fact]
        public void AwayHeadingPointsAwayFromTheOther()
        {
            float h = Separation.AwayHeading((0f, 0f), new[] { (0f, 1f) }, 3);
            Assert.True(Math.Cos(h) < -0.99); // +z is heading 0, so away is 180 degrees
        }

        [Fact]
        public void CoincidentCentresPartById()
        {
            float a = Separation.AwayHeading((1f, 1f), new[] { (1f, 1f) }, 3);
            float b = Separation.AwayHeading((1f, 1f), new[] { (1f, 1f) }, 4);
            Assert.NotEqual(a, b);
        }

        [Fact]
        public void SeparatingHopIsClearButAHopTowardIsNot()
        {
            var discs = new List<(float x, float z, float r)> { (0f, 0.5f, 1f) };
            Assert.True(HopTargets.IsClearOrSeparating((0f, 0f), (0f, -1f), 1f, discs)); // away
            Assert.False(HopTargets.IsClearOrSeparating((0f, 0f), (0f, 1f), 1f, discs)); // toward
            Assert.False(HopTargets.IsClear((0f, -1f), 1f, discs)); // the old rule refused both
        }

        [Fact]
        public void AHopOntoADiscItDoesNotOverlapIsStillRefused()
        {
            var discs = new List<(float x, float z, float r)> { (0f, 0.5f, 1f), (0f, -3f, 1f) };
            Assert.False(HopTargets.IsClearOrSeparating((0f, 0f), (0f, -2.5f), 1f, discs));
        }

        [Fact]
        public void FivePileOnOnePointDissolvesWithinTenSeconds()
        {
            const float r = 1.6f;
            var pos = new (float x, float z)[5];
            var hop = HopLength.Range(2f, 1f).max;
            for (int step = 0; step < 10; step++)
            {
                for (int i = 0; i < pos.Length; i++)
                {
                    var overlap = new List<(float x, float z)>();
                    for (int j = 0; j < pos.Length; j++)
                    {
                        if (i == j) continue;
                        float d = (float)Math.Sqrt((pos[i].x - pos[j].x) * (pos[i].x - pos[j].x) + (pos[i].z - pos[j].z) * (pos[i].z - pos[j].z));
                        if (Separation.ShouldYield((ulong)i, (ulong)j, d, r, r)) overlap.Add(pos[j]);
                    }
                    if (overlap.Count == 0) continue;
                    float head = Separation.AwayHeading(pos[i], overlap, (ulong)i);
                    var others = new List<(float x, float z, float r)>();
                    for (int j = 0; j < pos.Length; j++) if (j != i) others.Add((pos[j].x, pos[j].z, r));
                    foreach (float off in new[] { 0f, 0.785f, -0.785f, 1.571f, -1.571f })
                    {
                        var c = (pos[i].x + (float)Math.Sin(head + off) * hop, pos[i].z + (float)Math.Cos(head + off) * hop);
                        if (!HopTargets.IsClearOrSeparating(pos[i], c, r, others)) continue;
                        pos[i] = c;
                        break;
                    }
                }
            }
            for (int i = 0; i < pos.Length; i++)
                for (int j = i + 1; j < pos.Length; j++)
                {
                    float d = (float)Math.Sqrt((pos[i].x - pos[j].x) * (pos[i].x - pos[j].x) + (pos[i].z - pos[j].z) * (pos[i].z - pos[j].z));
                    Assert.True(d >= 2 * r - Separation.Tolerance, $"{i} and {j} still overlap ({d} m)");
                }
        }
    }
}
