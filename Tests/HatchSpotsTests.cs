using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HatchSpotsTests
    {
        [Fact]
        public void IndexZeroIsCentre()
        {
            Assert.Equal((0f, 0f), HatchSpots.Offset(0, 0.4f));
        }

        [Fact]
        public void FirstRingIsAtStepRadius()
        {
            for (int i = 1; i <= 6; i++)
            {
                var o = HatchSpots.Offset(i, 0.4f);
                Assert.Equal(0.4, Math.Sqrt(o.X * o.X + o.Z * o.Z), 3);
            }
            var s = HatchSpots.Offset(7, 0.4f);
            Assert.Equal(0.8, Math.Sqrt(s.X * s.X + s.Z * s.Z), 3);
        }

        [Fact]
        public void FirstManySpotsAreApart()
        {
            var spots = new List<(float, float)>();
            for (int i = 0; i < 19; i++)
            {
                var o = HatchSpots.Offset(i, 0.4f);
                Assert.True(HatchSpots.IsFarEnough(o, spots, 0.39f), $"index {i}");
                spots.Add(o);
            }
        }

        [Fact]
        public void IsFarEnoughEdges()
        {
            Assert.True(HatchSpots.IsFarEnough((0f, 0f), new List<(float, float)>(), 0.3f));
            Assert.False(HatchSpots.IsFarEnough((0f, 0f), new[] { (0.1f, 0f) }, 0.3f));
            Assert.True(HatchSpots.IsFarEnough((0f, 0f), new[] { (0.3f, 0f) }, 0.3f));
        }
    }
}
