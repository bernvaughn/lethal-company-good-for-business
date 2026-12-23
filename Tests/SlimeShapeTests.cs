using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeShapeTests
    {
        [Fact]
        public void FlattenClampsLowVertices()
        {
            Assert.Equal(-0.3f, SlimeShape.FlattenY(-0.5f, -0.3f));
            Assert.Equal(0.1f, SlimeShape.FlattenY(0.1f, -0.3f));
        }

        [Fact]
        public void FaceHasEyesNoseMouthAndBlankForehead()
        {
            Assert.True(SlimeShape.IsFaceFeature(0.28f, 0.58f)); // left eye
            Assert.True(SlimeShape.IsFaceFeature(0.72f, 0.58f)); // right eye
            Assert.True(SlimeShape.IsFaceFeature(0.5f, 0.42f)); // nose
            Assert.True(SlimeShape.IsFaceFeature(0.15f, 0.16f)); // mouth
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.95f));
            Assert.False(SlimeShape.IsFaceFeature(0.28f, 0.95f));
        }

        [Fact]
        public void FaceIgnoresOutsideRange()
        {
            Assert.False(SlimeShape.IsFaceFeature(-0.1f, 0.5f));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 1.2f));
        }

        [Fact]
        public void EquipmentIsBlueAndBeeLoverStripes()
        {
            var blue = SlimeShape.BodyColor(SlimeType.Equipment, 0.3f);
            Assert.True(blue.B > blue.R);
            Assert.Equal(SlimeShape.BodyColor(SlimeType.Equipment, 0.9f), blue);
            var a = SlimeShape.BodyColor(SlimeType.BeeLover, 0.05f);
            var b = SlimeShape.BodyColor(SlimeType.BeeLover, 0.2f);
            Assert.NotEqual(a, b);
            Assert.True(a.R > 0.5f);
            Assert.True(b.R < 0.1f);
        }

        [Theory]
        [InlineData(false, false, true, SlimeType.Equipment, true)]
        [InlineData(false, false, false, SlimeType.Equipment, false)]
        [InlineData(true, true, false, SlimeType.BeeLover, true)]
        [InlineData(true, false, true, SlimeType.BeeLover, false)]
        [InlineData(false, false, true, SlimeType.None, false)]
        public void ShouldHatch(bool held, bool holderInShip, bool inShip, SlimeType kind, bool expected)
        {
            Assert.Equal(expected, SlimeShape.ShouldHatch(held, holderInShip, inShip, kind));
        }
    }
}
