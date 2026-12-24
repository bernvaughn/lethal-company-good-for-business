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
        public void EyesAreRoundOvals()
        {
            foreach (float cx in new[] { 0.30f, 0.70f })
            {
                const float cy = 0.64f, ru = 0.09f, rv = 0.12f;
                Assert.True(SlimeShape.IsFaceFeature(cx, cy));
                Assert.True(SlimeShape.IsFaceFeature(cx, cy + 0.8f * rv));
                Assert.True(SlimeShape.IsFaceFeature(cx, cy - 0.8f * rv));
                Assert.True(SlimeShape.IsFaceFeature(cx - 0.8f * ru, cy));
                Assert.True(SlimeShape.IsFaceFeature(cx + 0.8f * ru, cy));
                Assert.False(SlimeShape.IsFaceFeature(cx + 0.9f * ru, cy + 0.9f * rv));
                Assert.False(SlimeShape.IsFaceFeature(cx - 0.9f * ru, cy - 0.9f * rv));
            }
        }

        [Fact]
        public void FaceHasNoNoseAndBlankForehead()
        {
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.42f));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.95f));
            Assert.False(SlimeShape.IsFaceFeature(0.30f, 0.95f));
        }

        [Fact]
        public void MouthIsOneSmoothSmile()
        {
            Assert.True(SlimeShape.IsFaceFeature(0.5f, 0.16f));
            Assert.True(SlimeShape.IsFaceFeature(0.25f, SlimeShape.SmileCentreV(0.25f)));
            Assert.True(SlimeShape.IsFaceFeature(0.75f, SlimeShape.SmileCentreV(0.75f)));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.25f));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.08f));
            for (int i = 0; i < 12; i++)
            {
                float u = 0.20f + 0.05f * i;
                Assert.Equal(SlimeShape.SmileCentreV(u), SlimeShape.SmileCentreV(1f - u), 4);
                if (u < 0.5f - 1e-4f)
                    Assert.True(SlimeShape.SmileCentreV(u + 0.05f) < SlimeShape.SmileCentreV(u));
                else if (u >= 0.5f - 1e-4f)
                    Assert.True(SlimeShape.SmileCentreV(u + 0.05f) > SlimeShape.SmileCentreV(u));
            }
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
