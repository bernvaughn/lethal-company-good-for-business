using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class EggKindsTests
    {
        [Fact]
        public void BothEnabledUsesRoll()
        {
            Assert.Equal(SlimeType.Equipment, EggKinds.Pick(true, true, 0));
            Assert.Equal(SlimeType.BeeLover, EggKinds.Pick(true, true, 1));
        }

        [Fact]
        public void OneEnabled()
        {
            Assert.Equal(SlimeType.Equipment, EggKinds.Pick(true, false, 1));
            Assert.Equal(SlimeType.BeeLover, EggKinds.Pick(false, true, 0));
        }

        [Fact]
        public void NoneEnabledFallsBackToEquipment()
        {
            Assert.Equal(SlimeType.Equipment, EggKinds.Pick(false, false, 1));
        }

        [Theory]
        [InlineData(1, SlimeType.Equipment)]
        [InlineData(2, SlimeType.BeeLover)]
        [InlineData(0, SlimeType.None)]
        [InlineData(3, SlimeType.None)]
        [InlineData(-5, SlimeType.None)]
        public void FromSave(int data, SlimeType expected)
        {
            Assert.Equal(expected, EggKinds.FromSave(data));
        }

        [Theory]
        [InlineData(5, 13)]
        [InlineData(0, 3)]
        [InlineData(-4, 3)]
        [InlineData(40, 100)]
        public void RawScrapValue(int wanted, int expected)
        {
            Assert.Equal(expected, EggKinds.RawScrapValue(wanted));
        }
    }
}
