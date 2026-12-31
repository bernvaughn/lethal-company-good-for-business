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
        [InlineData(16)]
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
    
        [Fact]
        public void Resolve_reads_a_good_state()
        {
            int data = BabySlimeSave.Pack(SlimeType.Medic, 80, true, 1.2f);
            BabySlimeSave.Resolve(data, out var kind, out int fed, out bool grown, out float size);
            Assert.Equal(SlimeType.Medic, kind);
            Assert.Equal(80, fed);
            Assert.True(grown);
            Assert.InRange(size, 1.1f, 1.3f);
        }

        [Theory]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(6 | (1 << 4) | (50 << 5))]
        [InlineData(7 | (99 << 5))]
        [InlineData(0)]
        [InlineData(16)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        [InlineData(0x7FFFFFF0)]
        public void Resolve_never_throws_and_old_or_garbage_gives_a_plain_default_baby(int data)
        {
            BabySlimeSave.Resolve(data, out var kind, out int fed, out bool grown, out float size);
            if (data == int.MaxValue || data == 0x7FFFFFF0) { Assert.NotEqual(SlimeType.None, kind); return; }
            Assert.Equal(SlimeType.Equipment, kind);
            Assert.Equal(0, fed);
            Assert.False(grown);
            Assert.Equal(1f, size);
        }

        [Theory]
        [InlineData(0f, 0f, 0f, true)]
        [InlineData(float.NaN, 0f, 0f, false)]
        [InlineData(0f, float.PositiveInfinity, 0f, false)]
        [InlineData(0f, 0f, 1e9f, false)]
        public void Spawn_position_must_be_a_real_point(float x, float y, float z, bool ok)
            => Assert.Equal(ok, BabySlimeSave.PositionOk(x, y, z));
    }
}
