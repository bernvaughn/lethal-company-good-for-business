using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FaceTextureBuildTests
    {
        private const int W = FaceTextureBuild.W, H = FaceTextureBuild.H;

        private static FaceTextureInput Flat(SlimeType kind, float faceU) =>
            new FaceTextureInput(kind, SlimeEmotion.Happy, false, false, false, 0f, 0f, faceU);

        // The old main-thread loops for the flat albedo and the mask, copied here as the reference.
        private static byte[] OldFlatAlbedo(in FaceTextureInput inp)
        {
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float du = u - inp.FaceU;
                    if (du > 0.5f) du -= 1f;
                    if (du < -0.5f) du += 1f;
                    float fu = du / SlimeShape.FaceWidth + 0.5f;
                    float fv = (v - SlimeShape.FaceV0) / (SlimeShape.FaceV1 - SlimeShape.FaceV0);
                    float a = SlimeShape.FaceCoverage(fu, fv, 0.5f / W / SlimeShape.FaceWidth, 0.5f / H / (SlimeShape.FaceV1 - SlimeShape.FaceV0), inp.Emotion, inp.Open, true);
                    var c = SlimeShape.BodyColor(inp.Kind, v, u, inp.Emotion, inp.Classic);
                    int o = (y * W + x) * 4;
                    px[o] = (byte)(c.R * 255 + (15 - c.R * 255) * a);
                    px[o + 1] = (byte)(c.G * 255 + (10 - c.G * 255) * a);
                    px[o + 2] = (byte)(c.B * 255 + (10 - c.B * 255) * a);
                    px[o + 3] = (byte)(SlimeShape.Opacity(inp.Kind, u, v, a, inp.Classic) * 255);
                }
            }
            return px;
        }

        [Theory]
        [InlineData(SlimeType.Equipment, 0.5f)]
        [InlineData(SlimeType.Porter, 0.37f)]
        public void FlatAlbedo_EqualsTheOldLoops(SlimeType kind, float faceU)
        {
            var inp = Flat(kind, faceU);
            Assert.Equal(OldFlatAlbedo(inp), FaceTextureBuild.Build(inp).Albedo);
        }

        [Fact]
        public void Mask_IsMatteOnTheFace_AndSizesAreRight()
        {
            var inp = Flat(SlimeType.Equipment, 0.5f);
            var d = FaceTextureBuild.Build(inp);
            Assert.Equal(W * H * 4, d.Mask.Length);
            Assert.Equal(W * H * 4, d.Albedo.Length);
            bool anyMatte = false;
            for (int i = 0; i < W * H; i++)
            {
                Assert.Equal(0, d.Mask[i * 4]);
                Assert.Equal(255, d.Mask[i * 4 + 1]);
                if (d.Mask[i * 4 + 3] < 255) anyMatte = true;
            }
            Assert.True(anyMatte);
            Assert.Null(d.Normal);
            Assert.Null(d.Emissive);
        }

        [Fact]
        public void Recess_MakesANormalMap_AndLanternMakesAnEmissiveMap()
        {
            var inp = new FaceTextureInput(SlimeType.Lantern, SlimeEmotion.Happy, true, false, true, 1f, 1f, 0.5f);
            var d = FaceTextureBuild.Build(inp);
            Assert.NotNull(d.Normal);
            Assert.NotNull(d.Emissive);
            Assert.Equal(W * H * 4, d.Normal!.Length);
            Assert.Equal(W * H * 4, d.Emissive!.Length);
        }

        [Fact]
        public void TheSameInput_GivesTheSameBytes()
        {
            var inp = new FaceTextureInput(SlimeType.Equipment, SlimeEmotion.Scared, false, false, true, 1f, 1f, 0.5f);
            var a = FaceTextureBuild.Build(inp);
            var b = FaceTextureBuild.Build(inp);
            Assert.Equal(a.Albedo, b.Albedo);
            Assert.Equal(a.Normal, b.Normal);
        }

        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(0.002f, 0.02584f)]
        [InlineData(0.5f, 0.7353569f)]
        [InlineData(1f, 1f)]
        public void LinearToGamma_IsTheSrgbCurve(float lin, float expected) =>
            Assert.Equal(expected, FaceTextureBuild.LinearToGamma(lin), 3);
    }
}
