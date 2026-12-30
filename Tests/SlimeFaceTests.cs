using System;
using GoodForBusiness.Core;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeFaceTests
    {
        private static readonly SlimeType[] Kinds = Enum.GetValues<SlimeType>().Where(k => k != SlimeType.None).ToArray();
        private static readonly SlimeEmotion[] Emotions = Enum.GetValues<SlimeEmotion>();

        private static float Hue((float R, float G, float B) c) { SlimeFace.ToHsv(c, out float h, out _, out _); return h; }
        private static float Sat((float R, float G, float B) c) { SlimeFace.ToHsv(c, out _, out float s, out _); return s; }
        private static float Sum((byte R, byte G, byte B) c) => c.R + c.G + c.B;

        [Fact]
        public void EyeBase_IsDarkerThanBodyAndSameHue()
        {
            foreach (var kind in Kinds)
                foreach (var emotion in new[] { SlimeEmotion.Happy, SlimeEmotion.Dead })
                    foreach (var deep in new[] { false, true })
                    {
                        var body = SlimeFace.MainBodyColor(kind);
                        var eye = SlimeFace.EyeBase(kind, emotion, deep);
                        Assert.True(SlimeFace.Value(eye) < 0.5f * SlimeFace.Value(body), kind + " " + emotion);
                        if (Sat(body) >= 0.15f)
                        {
                            float d = Math.Abs(Hue(eye) - Hue(SlimeShape.EmotionTint(body, emotion)));
                            if (d > 180f) d = 360f - d;
                            Assert.True(d <= 20f, kind + " hue " + d);
                        }
                        else Assert.True(Sat(eye) <= 0.25f, kind + " sat");
                    }
        }

        [Fact]
        public void EyeBase_CasinoIsWineRedAndScoutIsDarkGreen()
        {
            var c = SlimeFace.EyeBase(SlimeType.Casino, SlimeEmotion.Happy, false);
            Assert.True(c.R > c.G && c.R > c.B);
            var s = SlimeFace.EyeBase(SlimeType.Scout, SlimeEmotion.Happy, false);
            Assert.True(s.G > s.R && s.G > s.B);
        }

        [Fact]
        public void Shade_VeryDarkBodyStillGetsAStepDarker()
        {
            var eye = SlimeFace.Shade((0.1f, 0.1f, 0.1f), SlimeFace.EyeFactor);
            Assert.True(SlimeFace.Value(eye) <= 0.1f - 0.07f);
        }

        [Fact]
        public void MainBodyColor_IsTheMostCommonFaceAreaColour()
        {
            foreach (var kind in Kinds)
            {
                var counts = new System.Collections.Generic.Dictionary<(float, float, float), int>();
                for (int iv = 0; iv < 60; iv++)
                    for (int iu = 0; iu < 100; iu++)
                    {
                        var c = SlimeShape.BodyColor(kind, 0.25f + 0.6f * (iv + 0.5f) / 60f, (iu + 0.5f) / 100f);
                        counts[c] = counts.GetValueOrDefault(c) + 1;
                    }
                var top = counts.OrderByDescending(p => p.Value).First().Key;
                Assert.Equal(top, SlimeFace.MainBodyColor(kind));
            }
        }

        [Fact]
        public void OpenMouth_IsDarkerThanEye()
        {
            foreach (var kind in Kinds)
                Assert.True(SlimeFace.Value(SlimeFace.EyeBase(kind, SlimeEmotion.Happy, true)) < SlimeFace.Value(SlimeFace.EyeBase(kind, SlimeEmotion.Happy, false)));
        }

        // A disc of radius r at (cx, cy) in a w x h map, y up.
        private static float[] Disc(int w, int h, int cx, int cy, int rx, int ry)
        {
            var c = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / (float)rx, dy = (y - cy) / (float)ry;
                    c[y * w + x] = dx * dx + dy * dy <= 1f ? 1f : 0f;
                }
            return c;
        }

        [Theory]
        [InlineData(20, 20)]
        [InlineData(30, 16)]
        public void Relief_ShadowIsDarkerAtTheTop_AndPaintedTexelsFollow(int rx, int ry)
        {
            const int w = 100, h = 80;
            var cov = Disc(w, h, 50, 40, rx, ry);
            var r = SlimeFace.Relief.Build(cov, w, h);
            int topY = 40 + ry - 2, bottomY = 40 - ry + 2;
            Assert.True(r.Shadow[topY * w + 50] > r.Shadow[bottomY * w + 50]);
            var body = (0.62f, 0.06f, 0.1f);
            var eye = SlimeFace.EyeBase(SlimeType.Casino, SlimeEmotion.Happy, false);
            var top = SlimeFace.RecessTexel(body, eye, 1f, r.Shadow[topY * w + 50], 0, 0);
            var bottom = SlimeFace.RecessTexel(body, eye, 1f, r.Shadow[bottomY * w + 50], 0, 0);
            Assert.True(top.R + top.G + top.B < bottom.R + bottom.G + bottom.B);
        }

        [Fact]
        public void Relief_RimAboveAndLipBelow_AreDarkerAndLighterThanBody()
        {
            const int w = 100, h = 80;
            var r = SlimeFace.Relief.Build(Disc(w, h, 50, 40, 20, 20), w, h);
            int above = (40 + 20 + 1) * w + 50, below = (40 - 20 - 1) * w + 50;
            Assert.Equal(1f, r.Rim[above]);
            Assert.Equal(1f, r.Lip[below]);
            Assert.Equal(0f, r.Rim[below]);
            var body = (0.5f, 0.5f, 0.5f);
            var eye = SlimeFace.EyeBase(SlimeType.Scout, SlimeEmotion.Happy, false);
            var rim = SlimeFace.RecessTexel(body, eye, 0f, 0, r.Rim[above], r.Lip[above]);
            var lip = SlimeFace.RecessTexel(body, eye, 0f, 0, r.Rim[below], r.Lip[below]);
            Assert.True(rim.R < 0.5f);
            Assert.True(lip.R > 0.5f);
        }

        [Fact]
        public void Normal_PointsInwardOnTheRim_AndStraightOutElsewhere()
        {
            const int w = 100, h = 80;
            var r = SlimeFace.Relief.Build(Disc(w, h, 50, 40, 20, 20), w, h);
            var far = SlimeFace.NormalAt(r.HeightMap, 5, 5, w, h, SlimeFace.NormalStrength);
            Assert.Equal((0f, 0f, 1f), far);
            Assert.True(SlimeFace.NormalAt(r.HeightMap, 50, 40 + 19, w, h, SlimeFace.NormalStrength).Y < 0f);
            Assert.True(SlimeFace.NormalAt(r.HeightMap, 50, 40 - 19, w, h, SlimeFace.NormalStrength).Y > 0f);
            Assert.True(SlimeFace.NormalAt(r.HeightMap, 50 - 19, 40, w, h, SlimeFace.NormalStrength).X > 0f);
            Assert.True(SlimeFace.NormalAt(r.HeightMap, 50 + 19, 40, w, h, SlimeFace.NormalStrength).X < 0f);
            var e = SlimeFace.EncodeNormal(far);
            Assert.Equal((128, 128, 255, 255), ((int)e.R, (int)e.G, (int)e.B, (int)e.A));
        }

        [Fact]
        public void FlatTexel_IsTodaysFormula()
        {
            var red = (0.62f, 0.06f, 0.1f);
            Assert.Equal(((byte)158, (byte)15, (byte)25), SlimeFace.FlatTexel(red, 0f));
            Assert.Equal(((byte)86, (byte)12, (byte)17), SlimeFace.FlatTexel(red, 0.5f));
            Assert.Equal(((byte)15, (byte)10, (byte)10), SlimeFace.FlatTexel(red, 1f));
        }

        [Fact]
        public void Watching_HighlightFlagControlsTheHole()
        {
            Assert.False(SlimeShape.IsEye(0.27f, 0.72f, SlimeEmotion.Watching));
            Assert.True(SlimeShape.IsEye(0.27f, 0.72f, SlimeEmotion.Watching, highlight: false));
            Assert.Equal(SlimeShape.FaceCoverage(0.4f, 0.6f, 0.01f, 0.01f, SlimeEmotion.Happy), SlimeShape.FaceCoverage(0.4f, 0.6f, 0.01f, 0.01f, SlimeEmotion.Happy, false, false));
        }

        [Fact]
        public void EveryEmotion_HasAFaceThatPaintsDarkerThanTheBody()
        {
            foreach (var emotion in Emotions)
                foreach (var open in new[] { false, true })
                {
                    int n = 0;
                    var eye = SlimeFace.EyeBase(SlimeType.Casino, emotion, false);
                    var body = SlimeShape.BodyColor(SlimeType.Casino, 0.55f, 0.5f, emotion);
                    for (int j = 0; j < 100; j++)
                        for (int i = 0; i < 100; i++)
                            if (SlimeShape.FaceCoverage((i + 0.5f) / 100f, (j + 0.5f) / 100f, 0.005f, 0.005f, emotion, open, false) >= 1f)
                            {
                                n++;
                                var t = SlimeFace.RecessTexel(body, eye, 1f, 0.5f, 0, 0);
                                Assert.True(t.R + t.G + t.B < body.R + body.G + body.B);
                            }
                    Assert.True(n > 0, emotion + " " + open);
                }
        }
    }
}
