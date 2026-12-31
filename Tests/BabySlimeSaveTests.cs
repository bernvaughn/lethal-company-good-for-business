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

        [Theory]
        [InlineData(SlimeType.Equipment, 0, false, 1f)]
        [InlineData(SlimeType.Medic, 80, true, 1f)]
        [InlineData(SlimeType.Forager, 1234, false, 1.2f)]
        public void ReadState_round_trips_live_kinds(SlimeType kind, int fed, bool grown, float size)
        {
            int data = BabySlimeSave.Pack(kind, fed, grown, size);
            BabySlimeSave.ReadState(data, out var k, out var f, out var g, out var s);
            Assert.Equal(kind, k);
            Assert.Equal(fed, f);
            Assert.Equal(grown, g);
            Assert.InRange(s, 0.5f, 2f);
        }

        [Fact]
        public void ReadState_old_value_without_size_bits_has_factor_one()
        {
            BabySlimeSave.ReadState((int)SlimeType.Medic | (7 << 5), out var k, out var f, out var g, out var s);
            Assert.Equal(SlimeType.Medic, k);
            Assert.Equal(7, f);
            Assert.False(g);
            Assert.Equal(1f, s);
        }

        [Theory]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        public void ReadState_retired_kind_gives_plain_equipment(int id)
        {
            int data = id | (1 << 4) | (500 << 5) | (1 << 24);
            BabySlimeSave.ReadState(data, out var k, out var f, out var g, out var s);
            Assert.Equal(SlimeType.Equipment, k);
            Assert.Equal(0, f);
            Assert.False(g);
            Assert.Equal(1f, s);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(16)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        [InlineData(unchecked((int)0xFFFFFFF0))]
        public void ReadState_garbage_never_throws_and_gives_a_real_kind(int data)
        {
            BabySlimeSave.ReadState(data, out var k, out var f, out _, out var s);
            Assert.NotEqual(SlimeType.None, k);
            Assert.InRange(f, 0, BabySlimeSave.MaxFed);
            Assert.InRange(s, 0.1f, 5f);
        }
    }
}
