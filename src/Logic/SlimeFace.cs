using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>How the slime eyes and mouth look. Recess paints a hole pressed into the body. Flat is the old near-black shape.</summary>
    public enum EyeStyle { Recess, Flat }

    /// <summary>
    /// Pure rules for the painted face: eye colour from the body, the recess shading and the tangent-space normal map.
    /// Texture rows run bottom to top (y up). No game types.
    /// </summary>
    public static class SlimeFace
    {
        public const float EyeBrightnessDefault = 0.45f, EyeBrightnessMin = 0.1f, EyeBrightnessMax = 0.8f;
        public const float EyeDepthDefault = 1f, EyeDepthMin = 0f, EyeDepthMax = 2f;
        private const float MouthShare = 0.32f / EyeBrightnessDefault;
        private const float MinEyeValue = 0.25f;
        private const float ShadowDarken = 0.30f, RimDarken = 0.45f, LipBlend = 0.85f;
        public const float DepthDeep = 1.4f;
        public const int BlurRadius = 3;
        public const float NormalStrength = 9f;

        /// <summary>The kind's main body colour: the colour of most of the face area. A stripe or band is not it.</summary>
        public static (float R, float G, float B) MainBodyColor(SlimeType kind, bool classic = false)
        {
            if (!classic)
            {
                if (kind == SlimeType.Porter) return SlimeShape.PorterCanvas;
                if (kind == SlimeType.Scavenger) return (0.5f, 0.57f, 0.46f);
                if (kind == SlimeType.Forager) return (0.7f, 0.52f, 0.28f);
            }
            switch (kind)
            {
                case SlimeType.Medic: return (0.85f, 0.6f, 0.35f);
                case SlimeType.Porter: return (0.8f, 0.64f, 0.42f);
                case SlimeType.Casino: return (0.62f, 0.06f, 0.1f);
                case SlimeType.Scavenger: return (0.78f, 0.82f, 0.72f);
                case SlimeType.Rescue: return (0.9f, 0.9f, 0.93f);
                case SlimeType.Distraction: return (1f, 0.45f, 0.05f);
                case SlimeType.Cooking: return (0.6f, 0.3f, 0.75f);
                case SlimeType.Forager: return (0.36f, 0.48f, 0.2f);
                case SlimeType.Scout: return (0.3f, 0.95f, 0.55f);
                case SlimeType.Lantern: return (1f, 0.93f, 0.55f);
                case SlimeType.BeeLover: return (1f, 0.85f, 0.1f);
                default: return (0.25f, 0.5f, 1f);
            }
        }

        public static float ClampBrightness(float value)
            => float.IsFinite(value) ? Math.Clamp(value, EyeBrightnessMin, EyeBrightnessMax) : EyeBrightnessDefault;

        public static float ClampDepth(float value)
            => float.IsFinite(value) ? Math.Clamp(value, EyeDepthMin, EyeDepthMax) : EyeDepthDefault;

        // Use these accents for both looks, even where the face sits on a coloured layer such as Medic sponge.
        public static (float R, float G, float B)? EyeAccent(SlimeType kind) => kind switch
        {
            SlimeType.Rescue => (0.27f, 0.51f, 0.71f),    // steel blue
            SlimeType.Lantern => (1f, 0.6f, 0.15f),      // amber
            SlimeType.Medic => (0.85f, 0.2f, 0.45f),     // raspberry
            SlimeType.Scavenger => (0.33f, 0.45f, 0.18f), // moss
            _ => null
        };

        public static (float R, float G, float B) EyeBase(SlimeType kind, SlimeEmotion emotion, bool deep,
            bool classic = false, float brightness = EyeBrightnessDefault)
        {
            var body = MainBodyColor(kind, classic);
            if (EyeAccent(kind) is { } accent)
            {
                ToHsv(accent, out float hue, out float saturation, out _);
                body = FromHsv(hue, saturation, Value(body));
            }
            return Shade(SlimeShape.EmotionTint(body, emotion), deep ? brightness * MouthShare : brightness);
        }

        /// <summary>Scale the floor with the setting so low brightness values still have an effect.</summary>
        public static (float R, float G, float B) Shade((float R, float G, float B) c, float factor)
        {
            ToHsv(c, out float h, out float s, out float v);
            float floor = MinEyeValue * factor / EyeBrightnessDefault;
            float nv = Math.Max(0.02f, Math.Min(Math.Max(v * factor, floor), v - 0.08f));
            return FromHsv(h, Math.Min(1f, s * 1.6f + 0.2f), nv);
        }

        /// <summary>A lighter shade for the lower lip of a hole.</summary>
        public static (float R, float G, float B) Lighten((float R, float G, float B) c)
        {
            ToHsv(c, out float h, out float s, out float v);
            return FromHsv(h, s * 0.8f, Math.Min(1f, v * 1.3f + 0.12f));
        }

        public static float Value((float R, float G, float B) c) => Math.Max(c.R, Math.Max(c.G, c.B));

        public static void ToHsv((float R, float G, float B) c, out float h, out float s, out float v)
        {
            float max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B)), d = max - min;
            v = max;
            s = max <= 0f ? 0f : d / max;
            if (d <= 1e-6f) { h = 0f; return; }
            if (max == c.R) h = ((c.G - c.B) / d) % 6f;
            else if (max == c.G) h = (c.B - c.R) / d + 2f;
            else h = (c.R - c.G) / d + 4f;
            h *= 60f;
            if (h < 0f) h += 360f;
        }

        public static (float R, float G, float B) FromHsv(float h, float s, float v)
        {
            float c = v * s, hp = h / 60f, x = c * (1f - Math.Abs(hp % 2f - 1f)), m = v - c;
            float r, g, b;
            if (hp < 1f) { r = c; g = x; b = 0f; }
            else if (hp < 2f) { r = x; g = c; b = 0f; }
            else if (hp < 3f) { r = 0f; g = c; b = x; }
            else if (hp < 4f) { r = 0f; g = x; b = c; }
            else if (hp < 5f) { r = x; g = 0f; b = c; }
            else { r = c; g = 0f; b = x; }
            return (r + m, g + m, b + m);
        }

        /// <summary>The old flat texel: body colour pulled toward near-black (15, 10, 10) by coverage a. Same bytes as before.</summary>
        public static (byte R, byte G, byte B) FlatTexel((float R, float G, float B) body, float a)
            => ((byte)(body.R * 255 + (15 - body.R * 255) * a),
                (byte)(body.G * 255 + (10 - body.G * 255) * a),
                (byte)(body.B * 255 + (10 - body.B * 255) * a));

        /// <summary>
        /// Recess texel colour (0..1). Inside: the eye base, darker toward the top (shadow). Outside: the body,
        /// darker on the upper rim and lighter on the lower lip. Coverage blends the two. No highlight dot.
        /// </summary>
        public static (float R, float G, float B) RecessTexel((float R, float G, float B) body, (float R, float G, float B) eyeBase,
            float coverage, float shadow, float rim, float lip, float depth = EyeDepthDefault)
        {
            var inside = Scale(eyeBase, 1f - ShadowDarken * depth * shadow);
            var outside = Scale(body, 1f - RimDarken * depth * rim);
            if (lip > 0f) outside = Lerp(outside, Lighten(body), Math.Min(1f, LipBlend * depth) * lip);
            return Lerp(outside, inside, coverage);
        }

        public static (byte R, byte G, byte B) ToBytes((float R, float G, float B) c)
            => (ToByte(c.R), ToByte(c.G), ToByte(c.B));

        private static byte ToByte(float f) => (byte)(Math.Max(0f, Math.Min(1f, f)) * 255f + 0.5f);

        private static (float R, float G, float B) Scale((float R, float G, float B) c, float k) => (c.R * k, c.G * k, c.B * k);

        private static (float R, float G, float B) Lerp((float R, float G, float B) a, (float R, float G, float B) b, float t)
            => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

        /// <summary>True when the open-mouth shade applies at face-space (fu, fv).</summary>
        public static bool IsDeepTexel(float fu, float fv, bool open) => open && SlimeShape.IsOpenMouth(fu, fv);

        /// <summary>Per-texel shading data for a face coverage map.</summary>
        public sealed class Relief
        {
            public int Width, Height;
            /// <summary>0..1 inside a feature: 1 at the top, fading to 0 halfway down.</summary>
            public float[] Shadow = Array.Empty<float>();
            /// <summary>1 on a texel just above a feature (its upper edge).</summary>
            public float[] Rim = Array.Empty<float>();
            /// <summary>1 on a texel just below a feature (its lower edge).</summary>
            public float[] Lip = Array.Empty<float>();
            /// <summary>Height of the surface: 0 on the body, negative inside a feature. Blurred.</summary>
            public float[] HeightMap = Array.Empty<float>();

            private const int ScanCap = 128, EdgeTexels = 3;

            public static Relief Build(float[] coverage, int w, int h, bool[]? deep = null)
            {
                var r = new Relief { Width = w, Height = h, Shadow = new float[w * h], Rim = new float[w * h], Lip = new float[w * h] };
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (coverage[i] >= 0.5f)
                        {
                            int up = 0, down = 0;
                            while (up < ScanCap && y + 1 + up < h && coverage[(y + 1 + up) * w + x] >= 0.5f) up++;
                            while (down < ScanCap && y - 1 - down >= 0 && coverage[(y - 1 - down) * w + x] >= 0.5f) down++;
                            float t = up / (float)Math.Max(1, up + down);
                            r.Shadow[i] = 1f - SmoothStep(2f * t);
                        }
                        else
                        {
                            for (int k = 1; k <= EdgeTexels; k++)
                            {
                                float weight = 1f - 0.65f * (k - 1) / (EdgeTexels - 1);
                                if (y - k >= 0 && coverage[(y - k) * w + x] >= 0.5f) r.Rim[i] = Math.Max(r.Rim[i], weight);
                                if (y + k < h && coverage[(y + k) * w + x] >= 0.5f) r.Lip[i] = Math.Max(r.Lip[i], weight);
                            }
                        }
                    }
                var weighted = new float[w * h];
                for (int i = 0; i < weighted.Length; i++) weighted[i] = coverage[i] * (deep != null && deep[i] ? DepthDeep : 1f);
                var blur = BoxBlur(weighted, w, h, BlurRadius);
                for (int i = 0; i < blur.Length; i++) blur[i] = -blur[i];
                r.HeightMap = blur;
                return r;
            }

            private static float SmoothStep(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }

            /// <summary>Separable box blur. x wraps (the texture repeats round the body), y clamps.</summary>
            private static float[] BoxBlur(float[] src, int w, int h, int rad)
            {
                var tmp = new float[src.Length];
                var dst = new float[src.Length];
                float inv = 1f / (2 * rad + 1);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float sum = 0f;
                        for (int k = -rad; k <= rad; k++) sum += src[y * w + ((x + k) % w + w) % w];
                        tmp[y * w + x] = sum * inv;
                    }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float sum = 0f;
                        for (int k = -rad; k <= rad; k++) sum += tmp[Math.Max(0, Math.Min(h - 1, y + k)) * w + x];
                        dst[y * w + x] = sum * inv;
                    }
                return dst;
            }
        }

        /// <summary>Tangent-space normal from a height map by central differences. A flat area gives (0, 0, 1). x wraps, y clamps.</summary>
        public static (float X, float Y, float Z) NormalAt(float[] height, int x, int y, int w, int h, float strength)
        {
            float dx = (height[y * w + (x + 1) % w] - height[y * w + (x - 1 + w) % w]) * 0.5f;
            float dy = (height[Math.Min(h - 1, y + 1) * w + x] - height[Math.Max(0, y - 1) * w + x]) * 0.5f;
            float nx = -dx * strength, ny = -dy * strength;
            float len = (float)Math.Sqrt(nx * nx + ny * ny + 1f);
            return (nx / len, ny / len, 1f / len);
        }

        /// <summary>Encodes a normal as RGBA bytes: x, y, z mapped from -1..1 to 0..255, alpha 255.</summary>
        public static (byte R, byte G, byte B, byte A) EncodeNormal((float X, float Y, float Z) n)
            => (Enc(n.X), Enc(n.Y), Enc(n.Z), 255);

        private static byte Enc(float f) => (byte)((Math.Max(-1f, Math.Min(1f, f)) * 0.5f + 0.5f) * 255f + 0.5f);
    }
}
