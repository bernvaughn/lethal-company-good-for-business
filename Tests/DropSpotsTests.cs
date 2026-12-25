using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DropSpotsTests
    {
        private static double Len((float x, float z) c) => Math.Sqrt(c.x * c.x + c.z * c.z);

        [Fact] public void DefaultCount() => Assert.Equal(24, DropSpots.Candidates(0f).Count);
        [Fact] public void NearestRingFirst()
        {
            var c = DropSpots.Candidates(37f);
            for (int i = 0; i < 8; i++) Assert.Equal(0.9, Len(c[i]), 3);
            for (int i = 8; i < 16; i++) Assert.Equal(1.3, Len(c[i]), 3);
            for (int i = 16; i < 24; i++) Assert.Equal(1.8, Len(c[i]), 3);
        }
        [Fact] public void StartAngleZeroIsForward()
        {
            var c = DropSpots.Candidates(0f)[0];
            Assert.Equal(0.9, c.z, 3);
            Assert.Equal(0.0, c.x, 3);
        }
        [Fact] public void RadiiClearTheBody()
        {
            var r = DropSpots.RadiiFor(1.2f);
            Assert.True(r[0] >= 1.2f + DropSpots.Margin);
            Assert.True(r[0] < r[1] && r[1] < r[2]);
            Assert.True(DropSpots.RadiiFor(-1f)[0] >= DropSpots.Margin);
        }
        [Fact] public void EmptyWhenNoRing() => Assert.Empty(DropSpots.Candidates(0f, perRing: 0));
        [Fact] public void SameLevel()
        {
            Assert.True(DropSpots.IsSameLevel(10.2f, 10f));
            Assert.True(DropSpots.IsSameLevel(9.5f, 10f));
            Assert.False(DropSpots.IsSameLevel(11f, 10f));
            Assert.False(DropSpots.IsSameLevel(3f, 10f));
        }
    }
}
