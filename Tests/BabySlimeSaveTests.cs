using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BabySlimeSaveTests
    {
        [Theory]
        [InlineData(SlimeType.Equipment, 0, false)]
        [InlineData(SlimeType.BeeLover, 0, false)]
        [InlineData(SlimeType.Equipment, 37, false)]
        [InlineData(SlimeType.BeeLover, 120, true)]
        [InlineData(SlimeType.Medic, 80, true)]
        [InlineData(SlimeType.Cooking, 60, true)]
        public void RoundTrip(SlimeType kind, int fed, bool grown)
        {
            int data = BabySlimeSave.Pack(kind, fed, grown);
            Assert.True(BabySlimeSave.TryUnpack(data, out var k, out var f, out var g));
            Assert.Equal(kind, k);
            Assert.Equal(fed, f);
            Assert.Equal(grown, g);
        }

        [Fact]
        public void LargeFedIsClamped()
        {
            int data = BabySlimeSave.Pack(SlimeType.Equipment, int.MaxValue, true);
            Assert.True(data >= 0);
            Assert.True(BabySlimeSave.TryUnpack(data, out _, out var fed, out _));
            Assert.Equal(BabySlimeSave.MaxFed, fed);
        }

        [Fact]
        public void NegativeFedBecomesZero()
        {
            int data = BabySlimeSave.Pack(SlimeType.BeeLover, -5, false);
            Assert.True(BabySlimeSave.TryUnpack(data, out _, out var fed, out _));
            Assert.Equal(0, fed);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(15)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public void BadDataFallsBackToEquipment(int data)
        {
            Assert.False(BabySlimeSave.TryUnpack(data, out var kind, out var fed, out _));
            Assert.Equal(SlimeType.Equipment, kind);
            Assert.True(fed >= 0);
        }

        [Fact]
        public void SizeFactorRoundTrips()
        {
            int data = BabySlimeSave.Pack(SlimeType.BeeLover, 120, true, 0.83f);
            Assert.True(data >= 0);
            Assert.True(BabySlimeSave.TryUnpack(data, out var k, out var fed, out var g, out var size));
            Assert.Equal(SlimeType.BeeLover, k);
            Assert.Equal(120, fed);
            Assert.True(g);
            Assert.Equal(0.83f, size, 3);
        }

        [Fact]
        public void OldSaveReadsFactorOne()
        {
            int old = (int)SlimeType.Equipment | (120 << 5);
            Assert.True(BabySlimeSave.TryUnpack(old, out _, out var fed, out _, out var size));
            Assert.Equal(120, fed);
            Assert.Equal(1f, size);
        }
    }
}
