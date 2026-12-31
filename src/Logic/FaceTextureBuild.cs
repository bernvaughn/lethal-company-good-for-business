using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>What decides the pixels of one slime face. Read on the main thread, then handed to a worker.</summary>
    public readonly struct FaceTextureInput
    {
        public readonly SlimeType Kind;
        public readonly SlimeEmotion Emotion;
        public readonly bool Open, Classic, Recess;
        public readonly float Brightness, Depth, FaceU;

        public FaceTextureInput(SlimeType kind, SlimeEmotion emotion, bool open, bool classic, bool recess, float brightness, float depth, float faceU)
        {
            Kind = kind; Emotion = emotion; Open = open; Classic = classic; Recess = recess;
            Brightness = brightness; Depth = depth; FaceU = faceU;
        }
    }

    /// <summary>The finished pixels, RGBA bytes, row 0 first. Normal and Emissive are null when the material has none.</summary>
    public sealed class FaceTextureData
    {
        public byte[] Albedo = Array.Empty<byte>();
        public byte[] Mask = Array.Empty<byte>();
        public byte[]? Normal;
        public byte[]? Emissive;
    }

    /// <summary>
    /// The pixel maths of a slime face, with no game types, so it can run on a worker thread.
    /// The main thread only makes the textures from the bytes. This took 107 to 154 ms per material when it ran on the main thread.
    /// </summary>
    public static class FaceTextureBuild
    {
        public const int W = 1024, H = 512;
        private const float FaceWidth = SlimeShape.FaceWidth, FaceV0 = SlimeShape.FaceV0, FaceV1 = SlimeShape.FaceV1;

        public static FaceTextureData Build(in FaceTextureInput inp)
        {
            var cov = MakeCoverage(inp);
            var data = new FaceTextureData();
            byte[]? glow = null;
            if (inp.Recess)
            {
                if (inp.Kind == SlimeType.Lantern) glow = new byte[W * H * 4];
                data.Albedo = MakeRecess(inp, cov, glow, out var relief);
                if (inp.Depth > 0f) data.Normal = MakeNormal(relief, inp.Depth);
            }
            else data.Albedo = MakeFlat(inp, cov);
            data.Mask = MakeMask(cov);
            if (inp.Kind == SlimeType.Lantern) data.Emissive = MakeEmissive(inp, cov, glow);
            return data;
        }

        /// <summary>Linear to sRGB, the same curve as Unity's Mathf.LinearToGammaSpace.</summary>
        public static float LinearToGamma(float value)
        {
            if (value <= 0f) return 0f;
            if (value <= 0.0031308f) return 12.92f * value;
            if (value < 1f) return 1.055f * (float)Math.Pow(value, 0.4166667f) - 0.055f;
            return (float)Math.Pow(value, 0.45454544f);
        }

        private static byte Byte01(float v) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);

        private static float FaceU(int x, float faceU)
        {
            float du = (x + 0.5f) / W - faceU;
            if (du > 0.5f) du -= 1f;
            if (du < -0.5f) du += 1f;
            return du / FaceWidth + 0.5f;
        }

        private static float FaceV(int y) => ((y + 0.5f) / H - FaceV0) / (FaceV1 - FaceV0);

        private static float Coverage(int x, int y, in FaceTextureInput inp, bool highlight)
        {
            float fu = FaceU(x, inp.FaceU), fv = FaceV(y);
            return SlimeShape.FaceCoverage(fu, fv, 0.5f / W / FaceWidth, 0.5f / H / (FaceV1 - FaceV0), inp.Emotion, inp.Open, highlight);
        }

        public static float[] MakeCoverage(in FaceTextureInput inp)
        {
            var cov = new float[W * H];
            bool highlight = !inp.Recess;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    cov[y * W + x] = Coverage(x, y, inp, highlight);
            return cov;
        }

        private static void Put(byte[] px, int i, byte r, byte g, byte b, byte a)
        {
            int o = i * 4;
            px[o] = r; px[o + 1] = g; px[o + 2] = b; px[o + 3] = a;
        }

        private static byte[] MakeFlat(in FaceTextureInput inp, float[] cov)
        {
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    var c = SlimeShape.BodyColor(inp.Kind, v, u, inp.Emotion, inp.Classic);
                    float a = cov[y * W + x];
                    Put(px, y * W + x,
                        (byte)(c.R * 255 + (15 - c.R * 255) * a),
                        (byte)(c.G * 255 + (10 - c.G * 255) * a),
                        (byte)(c.B * 255 + (10 - c.B * 255) * a),
                        (byte)(SlimeShape.Opacity(inp.Kind, u, v, a, inp.Classic) * 255));
                }
            }
            return px;
        }

        private static byte[] MakeRecess(in FaceTextureInput inp, float[] cov, byte[]? faceGlow, out SlimeFace.Relief relief)
        {
            var deep = new bool[W * H];
            if (inp.Open)
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if (cov[y * W + x] > 0f) deep[y * W + x] = SlimeFace.IsDeepTexel(FaceU(x, inp.FaceU), FaceV(y), true);
            relief = SlimeFace.Relief.Build(cov, W, H, deep);
            var eye = SlimeFace.EyeBase(inp.Kind, inp.Emotion, false, inp.Classic, inp.Brightness);
            var mouth = SlimeFace.EyeBase(inp.Kind, inp.Emotion, true, inp.Classic, inp.Brightness);
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float u = (x + 0.5f) / W;
                    var body = SlimeShape.BodyColor(inp.Kind, v, u, inp.Emotion, inp.Classic);
                    float a = cov[i];
                    var feature = deep[i] ? mouth : eye;
                    var rgb = SlimeFace.ToBytes(SlimeFace.RecessTexel(body, feature, a, relief.Shadow[i], relief.Rim[i], relief.Lip[i], depth: inp.Depth));
                    if (faceGlow != null && a > 0f)
                    {
                        var glow = LanternDim.FaceEmissive(feature, SlimeFace.Value(body), a);
                        // The emissive texture stores sRGB. Encode the linear glow before Unity samples it.
                        Put(faceGlow, i, Byte01(LinearToGamma(glow.R)), Byte01(LinearToGamma(glow.G)), Byte01(LinearToGamma(glow.B)), 255);
                    }
                    Put(px, i, rgb.R, rgb.G, rgb.B, (byte)(SlimeShape.Opacity(inp.Kind, u, v, a, inp.Classic) * 255));
                }
            }
            return px;
        }

        private static byte[] MakeNormal(SlimeFace.Relief relief, float depth)
        {
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var e = SlimeFace.EncodeNormal(SlimeFace.NormalAt(relief.HeightMap, x, y, W, H, SlimeFace.NormalStrength * depth));
                    Put(px, y * W + x, e.R, e.G, e.B, e.A);
                }
            return px;
        }

        private static byte[] MakeEmissive(in FaceTextureInput inp, float[] cov, byte[]? faceGlow)
        {
            var mask = LanternDim.EmissiveFaceMask(cov, W, H, 6);
            var px = faceGlow ?? new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (faceGlow != null && cov[i] > 0f) continue;
                    var c = SlimeShape.BodyColor(inp.Kind, v, (x + 0.5f) / W, inp.Emotion, inp.Classic);
                    float m = mask[i];
                    Put(px, i, (byte)(c.R * 255 * m), (byte)(c.G * 255 * m), (byte)(c.B * 255 * m), 255);
                }
            }
            return px;
        }

        private static byte[] MakeMask(float[] cov)
        {
            var px = new byte[W * H * 4];
            for (int i = 0; i < W * H; i++) Put(px, i, 0, 255, 0, (byte)(255 * (1f - cov[i])));
            return px;
        }
    }
}
