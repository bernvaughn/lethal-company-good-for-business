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

        private static bool[] Grid(SlimeEmotion e)
        {
            var g = new bool[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    g[y * 64 + x] = SlimeShape.IsFaceFeature((x + 0.5f) / 64f, (y + 0.5f) / 64f, e);
            return g;
        }

        [Fact]
        public void TwoArgumentFaceIsHappy()
        {
            Assert.Equal(Grid(SlimeEmotion.Happy), Grid2());
        }

        private static bool[] Grid2()
        {
            var g = new bool[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    g[y * 64 + x] = SlimeShape.IsFaceFeature((x + 0.5f) / 64f, (y + 0.5f) / 64f);
            return g;
        }

        [Fact]
        public void EveryEmotionHasADistinctFace()
        {
            var all = (SlimeEmotion[])System.Enum.GetValues(typeof(SlimeEmotion));
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                    Assert.NotEqual(Grid(all[i]), Grid(all[j]));
        }

        [Fact]
        public void EveryFaceKeepsForeheadAndEdgesBlank()
        {
            foreach (SlimeEmotion e in System.Enum.GetValues(typeof(SlimeEmotion)))
            {
                var g = Grid(e);
                Assert.Contains(true, g);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
                        if (v > 0.9f || u < 0.05f || u > 0.95f) Assert.False(g[y * 64 + x]);
                    }
            }
        }

        [Fact]
        public void SadMouthCentreIsAboveItsEnds()
        {
            Assert.True(SlimeShape.FrownCentreV(0.5f) > SlimeShape.FrownCentreV(0.25f));
            Assert.True(SlimeShape.IsFaceFeature(0.5f, SlimeShape.FrownCentreV(0.5f), SlimeEmotion.Sad));
        }

        [Fact]
        public void ExcitedMouthIsBiggerThanHappy()
        {
            int Count(SlimeEmotion e)
            {
                int n = 0;
                var g = Grid(e);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        if (y / 64f < 0.4f && g[y * 64 + x]) n++;
                return n;
            }
            Assert.True(Count(SlimeEmotion.Excited) > Count(SlimeEmotion.Happy));
        }
    }
}
