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
            foreach (float cx in new[] { 0.26f, 0.74f })
            {
                const float cy = 0.64f, ru = 0.13f, rv = 0.17f;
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
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.80f));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.95f));
            Assert.False(SlimeShape.IsFaceFeature(0.30f, 0.95f));
            foreach (SlimeEmotion e in System.Enum.GetValues(typeof(SlimeEmotion)))
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        if ((y + 0.5f) / 64f < 0.40f) Assert.False(SlimeShape.IsFaceFeature((x + 0.5f) / 64f, (y + 0.5f) / 64f, e));
        }

        [Fact]
        public void HappyMouthIsASmallFilledDBetweenTheEyes()
        {
            // Flat edge on top, round edge below, filled.
            Assert.True(SlimeShape.IsMouth(0.5f, 0.60f, SlimeEmotion.Happy));
            Assert.True(SlimeShape.IsMouth(0.5f, 0.55f, SlimeEmotion.Happy));
            Assert.True(SlimeShape.IsMouth(0.47f, 0.60f, SlimeEmotion.Happy));
            Assert.False(SlimeShape.IsMouth(0.5f, 0.62f, SlimeEmotion.Happy)); // flat top
            Assert.False(SlimeShape.IsMouth(0.5f, 0.50f, SlimeEmotion.Happy));
            Assert.False(SlimeShape.IsMouth(0.55f, 0.55f, SlimeEmotion.Happy)); // round bottom corner is cut away
            int count = 0;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
                    if (!SlimeShape.IsMouth(u, v, SlimeEmotion.Happy)) continue;
                    count++;
                    Assert.InRange(u, 0.39f, 0.61f); // between the inner eye edges
                    Assert.InRange(v, 0.47f, 0.81f); // at eye height
                    Assert.True(SlimeShape.IsMouth(1f - u, v, SlimeEmotion.Happy)); // symmetric
                }
            Assert.True(count > 20, "mouth is a filled shape, not a thin stroke");
        }

        [Fact]
        public void FaceCoverageSoftensEdgesAndKeepsInsideSolid()
        {
            const float h = 0.5f / 256f;
            Assert.Equal(1f, SlimeShape.FaceCoverage(0.26f, 0.64f, h, h, SlimeEmotion.Happy));
            Assert.Equal(0f, SlimeShape.FaceCoverage(0.5f, 0.85f, h, h, SlimeEmotion.Happy));
            // Walk across the left eye's edge: some pixel is partly covered.
            bool partial = false;
            for (int i = 0; i < 100; i++)
            {
                float c = SlimeShape.FaceCoverage(0.13f + i * 0.0003f, 0.64f, h, h, SlimeEmotion.Happy);
                if (c > 0f && c < 1f) partial = true;
            }
            Assert.True(partial);
        }

        [Fact]
        public void EyesAndMouthNeverTouch()
        {
            foreach (SlimeEmotion e in System.Enum.GetValues(typeof(SlimeEmotion)))
            {
                var eye = new bool[64 * 64];
                var mouth = new bool[64 * 64];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
                        eye[y * 64 + x] = SlimeShape.IsEye(u, v, e);
                        mouth[y * 64 + x] = SlimeShape.IsMouth(u, v, e);
                        Assert.Equal(SlimeShape.IsEye(u, v, e) || SlimeShape.IsMouth(u, v, e), SlimeShape.IsFaceFeature(u, v, e));
                    }
                Assert.Contains(true, eye);
                Assert.Contains(true, mouth);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        if (!mouth[y * 64 + x]) continue;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= 64 || ny >= 64) continue;
                                Assert.False(eye[ny * 64 + nx], $"{e}: mouth touches eye at {x},{y}");
                            }
                    }
            }
        }

        [Fact]
        public void FaceIgnoresOutsideRange()
        {
            Assert.False(SlimeShape.IsFaceFeature(-0.1f, 0.5f));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 1.2f));
        }

        [Fact]
        public void ScoutColourDiffersFromEveryOtherKind()
        {
            var scout = SlimeShape.BodyColor(SlimeType.Scout, 0.3f);
            foreach (var k in new[] { SlimeType.Equipment, SlimeType.BeeLover, SlimeType.Medic, SlimeType.Lantern })
                Assert.NotEqual(scout, SlimeShape.BodyColor(k, 0.3f));
        }

        [Fact]
        public void ProspectorIsGoldBrownWithASparseSparkle()
        {
            int sparkles = 0, total = 0;
            for (int x = 0; x < 128; x++)
                for (int y = 0; y < 128; y++)
                {
                    total++;
                    var c = SlimeShape.BodyColor(SlimeType.Prospector, (y + 0.5f) / 128f, (x + 0.5f) / 128f);
                    if (SlimeShape.Sparkle((x + 0.5f) / 128f, (y + 0.5f) / 128f)) { sparkles++; Assert.True(c.B > 0.6f); }
                    else Assert.Equal((0.78f, 0.58f, 0.25f), c);
                }
            double share = sparkles / (double)total;
            Assert.InRange(share, 0.01, 0.035);
            foreach (var k in new[] { SlimeType.Equipment, SlimeType.BeeLover, SlimeType.Lantern, SlimeType.Scout })
                Assert.NotEqual(SlimeShape.BodyColor(SlimeType.Prospector, 0.3f, 0.01f), SlimeShape.BodyColor(k, 0.3f, 0.01f));
        }

        [Fact]
        public void RescueIsSilverWhiteWithADarkerSilkStripe()
        {
            int stripe = 0, total = 0;
            for (int x = 0; x < 128; x++)
                for (int y = 0; y < 128; y++)
                {
                    total++;
                    float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
                    var c = SlimeShape.BodyColor(SlimeType.Rescue, v, u);
                    if (SlimeShape.SilkStripe(u, v)) { stripe++; Assert.Equal((0.55f, 0.57f, 0.62f), c); }
                    else Assert.Equal((0.9f, 0.9f, 0.93f), c);
                }
            Assert.InRange(stripe / (double)total, 0.1, 0.22);
            foreach (var k in new[] { SlimeType.Equipment, SlimeType.BeeLover, SlimeType.Lantern, SlimeType.Scout, SlimeType.Prospector, SlimeType.Medic })
                Assert.NotEqual(SlimeShape.BodyColor(SlimeType.Rescue, 0.3f, 0.5f), SlimeShape.BodyColor(k, 0.3f, 0.5f));
        }

        [Fact]
        public void PorterIsTanWithADiagonalStrapAndASeeThroughBody()
        {
            int strap = 0, total = 0;
            for (int x = 0; x < 128; x++)
                for (int y = 0; y < 128; y++)
                {
                    total++;
                    float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
                    var c = SlimeShape.BodyColor(SlimeType.Porter, v, u);
                    if (SlimeShape.IsStrap(u, v)) { strap++; Assert.Equal((0.36f, 0.22f, 0.1f), c); Assert.Equal(1f, SlimeShape.Opacity(SlimeType.Porter, u, v, 0f)); }
                    else
                    {
                        Assert.Equal((0.8f, 0.64f, 0.42f), c);
                        Assert.Equal(SlimeShape.PorterBodyAlpha, SlimeShape.Opacity(SlimeType.Porter, u, v, 0f));
                        Assert.Equal(1f, SlimeShape.Opacity(SlimeType.Porter, u, v, 0.5f));
                        Assert.Equal(1f, SlimeShape.Opacity(SlimeType.Equipment, u, v, 0f));
                    }
                }
            Assert.InRange(strap / (double)total, 0.05, 0.09);
            foreach (var k in new[] { SlimeType.Equipment, SlimeType.BeeLover, SlimeType.Lantern, SlimeType.Scout, SlimeType.Prospector })
                Assert.NotEqual(SlimeShape.BodyColor(SlimeType.Porter, 0.3f, 0.5f), SlimeShape.BodyColor(k, 0.3f, 0.5f));
        }

        [Fact]
        public void DistractionIsOrangeWithACyanBandBelowTheFace()
        {
            Assert.Equal((1f, 0.45f, 0.05f), SlimeShape.BodyColor(SlimeType.Distraction, 0.7f, 0.3f));
            Assert.Equal((0.2f, 0.95f, 1f), SlimeShape.BodyColor(SlimeType.Distraction, 0.33f, 0.3f));
            // the face rows (eyes about 0.66 to 0.7, mouth about 0.58) stay orange
            foreach (var v in new[] { 0.5f, 0.58f, 0.66f, 0.7f })
                Assert.Equal((1f, 0.45f, 0.05f), SlimeShape.BodyColor(SlimeType.Distraction, v, 0.5f));
            foreach (var k in new[] { SlimeType.Equipment, SlimeType.BeeLover, SlimeType.Lantern, SlimeType.Scout, SlimeType.Prospector })
                Assert.NotEqual(SlimeShape.BodyColor(SlimeType.Distraction, 0.7f, 0.3f), SlimeShape.BodyColor(k, 0.7f, 0.3f));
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

        [Fact]
        public void MedicHasLighterFrostingOnTop()
        {
            for (float u = 0f; u < 1f; u += 0.05f)
            {
                var top = SlimeShape.BodyColor(SlimeType.Medic, 0.98f, u);
                var low = SlimeShape.BodyColor(SlimeType.Medic, 0.3f, u);
                Assert.True(top.R + top.G + top.B > low.R + low.G + low.B);
                // The frosting edge stays above the face band.
                Assert.InRange(SlimeShape.FrostingEdge(u), 0.86f, 0.94f);
            }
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
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        if (SlimeShape.IsMouth((x + 0.5f) / 64f, (y + 0.5f) / 64f, e)) n++;
                return n;
            }
            Assert.True(Count(SlimeEmotion.Excited) > Count(SlimeEmotion.Happy));
        }

        [Fact]
        public void DeadFaceHasEyesAndMouthAndDiffersFromHappy()
        {
            bool eye = false, mouth = false, differ = false;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
                    eye |= SlimeShape.IsEye(u, v, SlimeEmotion.Dead);
                    mouth |= SlimeShape.IsMouth(u, v, SlimeEmotion.Dead);
                    differ |= SlimeShape.IsEye(u, v, SlimeEmotion.Dead) != SlimeShape.IsEye(u, v, SlimeEmotion.Happy);
                }
            Assert.True(eye);
            Assert.True(mouth);
            Assert.True(differ);
        }

        [Fact]
        public void DeadBodyIsDullerAndDarkerThanHappy()
        {
            foreach (SlimeType k in System.Enum.GetValues(typeof(SlimeType)))
            {
                if (k == SlimeType.None) continue;
                var h = SlimeShape.BodyColor(k, 0.5f, 0.3f, SlimeEmotion.Happy);
                var d = SlimeShape.BodyColor(k, 0.5f, 0.3f, SlimeEmotion.Dead);
                Assert.True(Sat(d) <= Sat(h) + 1e-6f);
                Assert.True(d.R + d.G + d.B < h.R + h.G + h.B);
            }
        }

        private static float Sat((float R, float G, float B) c)
        {
            float max = System.Math.Max(c.R, System.Math.Max(c.G, c.B));
            float min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
            return max <= 0f ? 0f : (max - min) / max;
        }

        [Fact]
        public void CookingIsPurpleWithCreamRimAndDiffersFromEveryOtherKind()
        {
            var pot = SlimeShape.BodyColor(SlimeType.Cooking, 0.3f, 0.5f);
            Assert.True(pot.R > 0.5f && pot.G < 0.4f && pot.B > 0.7f);
            var rim = SlimeShape.BodyColor(SlimeType.Cooking, 0.8f, 0.5f);
            Assert.True(rim.R > 0.9f && rim.G > 0.9f && rim.B > 0.8f);
            foreach (SlimeType k in System.Enum.GetValues(typeof(SlimeType)))
                if (k != SlimeType.None && k != SlimeType.Cooking)
                    Assert.NotEqual(pot, SlimeShape.BodyColor(k, 0.3f, 0.5f));
        }
    
        [Fact]
        public void ForagerIsMossGreenAndFarFromScoutAndBattery()
        {
            var f = SlimeShape.BodyColor(SlimeType.Forager, 0.5f, 0.5f);
            Assert.Equal((0.36f, 0.48f, 0.2f), f);
            foreach (var k in new[] { SlimeType.Scout, SlimeType.Battery })
            {
                var o = SlimeShape.BodyColor(k, 0.5f, 0.5f);
                float d = System.MathF.Sqrt((f.R - o.R) * (f.R - o.R) + (f.G - o.G) * (f.G - o.G) + (f.B - o.B) * (f.B - o.B));
                Assert.True(d > 0.45f, k + " " + d);
            }
            foreach (SlimeType k in System.Enum.GetValues(typeof(SlimeType)))
                if (k != SlimeType.None && k != SlimeType.Forager)
                    Assert.NotEqual(f, SlimeShape.BodyColor(k, 0.5f, 0.5f));
        }

        [Fact]
        public void ForagerBodyIsSeeThroughButItsFaceIsSolid()
        {
            Assert.Equal(SlimeShape.PorterBodyAlpha, SlimeShape.Opacity(SlimeType.Forager, 0.3f, 0.5f, 0f));
            Assert.Equal(1f, SlimeShape.Opacity(SlimeType.Forager, 0.3f, 0.5f, 0.5f));
        }

        [Fact]
        public void OpenMouthIsWideAndBelowTheEyes()
        {
            Assert.True(SlimeShape.IsOpenMouth(0.5f, 0.5f));
            Assert.True(SlimeShape.IsOpenMouth(0.4f, 0.5f));
            Assert.False(SlimeShape.IsOpenMouth(0.5f, 0.7f));
            Assert.False(SlimeShape.IsOpenMouth(0.8f, 0.5f));
            // Bigger than the happy mouth.
            Assert.True(SlimeShape.IsMouth(0.5f, 0.45f, SlimeEmotion.Happy, true));
            Assert.False(SlimeShape.IsMouth(0.5f, 0.45f, SlimeEmotion.Happy));
        }

        [Fact]
        public void OpenFaceKeepsHappyEyesAndLeavesDefaultsAlone()
        {
            Assert.True(SlimeShape.IsFaceFeature(0.26f, 0.64f, SlimeEmotion.Sad, true));
            Assert.False(SlimeShape.IsFaceFeature(0.5f, 0.45f, SlimeEmotion.Happy));
            Assert.True(SlimeShape.IsFaceFeature(0.5f, 0.45f, SlimeEmotion.Happy, true));
            Assert.Equal(1f, SlimeShape.FaceCoverage(0.5f, 0.5f, 0.001f, 0.001f, SlimeEmotion.Happy, true));
            Assert.Equal(0f, SlimeShape.FaceCoverage(0.5f, 0.5f, 0.001f, 0.001f, SlimeEmotion.Happy));
        }
    }
}
