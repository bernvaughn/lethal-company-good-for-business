using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the baby slime look and for which eggs hatch. No game types.</summary>
    public static class SlimeShape
    {
        /// <summary>Clamp a vertex height so the bottom of the sphere is flat.</summary>
        public static float FlattenY(float y, float floorY)
        {
            return y < floorY ? floorY : y;
        }

        /// <summary>True when the pixel at (u, v) is part of the happy carved face. Face space is 0..1, v up.</summary>
        public static bool IsFaceFeature(float u, float v)
        {
            return IsFaceFeature(u, v, SlimeEmotion.Happy);
        }

        /// <summary>True when the pixel at (u, v) is part of the carved face for an emotion. Face space is 0..1, v up.</summary>
        public static bool IsFaceFeature(float u, float v, SlimeEmotion emotion, bool open = false)
        {
            // An open mouth keeps the Happy eyes.
            return IsEye(u, v, open ? SlimeEmotion.Happy : emotion) || IsMouth(u, v, emotion, open);
        }

        /// <summary>True inside the wide dark mouth of an eating slime. It sits below the eyes.</summary>
        public static bool IsOpenMouth(float u, float v)
        {
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            return InEllipse(u, v, 0.5f, 0.50f, 0.13f, 0.11f);
        }

        /// <summary>True when the pixel at (u, v) is part of an eye for an emotion.</summary>
        public static bool IsEye(float u, float v, SlimeEmotion emotion)
        {
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            switch (emotion)
            {
                case SlimeEmotion.Excited:
                    return InEllipse(u, v, 0.25f, 0.65f, 0.14f, 0.18f) || InEllipse(u, v, 0.75f, 0.65f, 0.14f, 0.18f);
                case SlimeEmotion.Sad:
                    return InEllipse(u, v, 0.26f, 0.60f, 0.11f, 0.14f) || InEllipse(u, v, 0.74f, 0.60f, 0.11f, 0.14f);
                case SlimeEmotion.Scared:
                    return InEllipse(u, v, 0.25f, 0.64f, 0.12f, 0.12f) || InEllipse(u, v, 0.75f, 0.64f, 0.12f, 0.12f);
                case SlimeEmotion.Watching:
                    return InEllipse(u, v, 0.25f, 0.65f, 0.15f, 0.2f) || InEllipse(u, v, 0.75f, 0.65f, 0.15f, 0.2f);
                case SlimeEmotion.Dead:
                    return InStroke(u, v, 0.15f, 0.37f, x => 0.62f, 0.02f)
                        || InStroke(u, v, 0.63f, 0.85f, x => 0.62f, 0.02f);
                case SlimeEmotion.Hurt:
                    return InStroke(u, v, 0.17f, 0.35f, x => HurtEyeV(x, 0.26f), 0.04f)
                        || InStroke(u, v, 0.65f, 0.83f, x => HurtEyeV(x, 0.74f), 0.04f);
                default:
                    return InEllipse(u, v, 0.26f, 0.64f, 0.13f, 0.17f) || InEllipse(u, v, 0.74f, 0.64f, 0.13f, 0.17f);
            }
        }

        /// <summary>True when the pixel at (u, v) is part of the mouth for an emotion.</summary>
        public static bool IsMouth(float u, float v, SlimeEmotion emotion, bool open = false)
        {
            if (open) return IsOpenMouth(u, v);
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            switch (emotion)
            {
                case SlimeEmotion.Excited:
                    return InDMouth(u, v, 0.08f, 0.62f, 0.11f);
                case SlimeEmotion.Sad:
                    return InStroke(u, v, 0.45f, 0.55f, FrownCentreV, 0.03f);
                case SlimeEmotion.Scared:
                    {
                        float dsq = DistSq(u, v, 0.5f, 0.58f);
                        return dsq <= 0.055f * 0.055f && dsq >= 0.03f * 0.03f;
                    }
                case SlimeEmotion.Watching:
                    return InStroke(u, v, 0.45f, 0.55f, x => 0.57f, 0.015f);
                case SlimeEmotion.Dead:
                    return InStroke(u, v, 0.45f, 0.55f, x => 0.55f, 0.015f);
                case SlimeEmotion.Hurt:
                    return InStroke(u, v, 0.44f, 0.56f, HurtMouthV, 0.03f);
                default:
                    return InDMouth(u, v, 0.055f, 0.61f, 0.07f);
            }
        }

        /// <summary>
        /// A small filled "D" lying on its side, centred on u 0.5: flat edge on top at topV,
        /// round half-ellipse below it that is depth deep and halfWidth wide on each side.
        /// </summary>
        private static bool InDMouth(float u, float v, float halfWidth, float topV, float depth)
        {
            if (v > topV) return false;
            float x = (u - 0.5f) / halfWidth, y = (topV - v) / depth;
            return x * x + y * y <= 1f;
        }

        /// <summary>
        /// Fraction (0..1) of the pixel centred at (u, v) that is face, for anti-aliasing. The pixel spans
        /// +-halfU and +-halfV. Pixels fully inside or outside are decided from five samples. Edge pixels use a grid.
        /// </summary>
        public static float FaceCoverage(float u, float v, float halfU, float halfV, SlimeEmotion emotion, bool open = false)
        {
            bool c = IsFaceFeature(u, v, emotion, open);
            if (IsFaceFeature(u - halfU, v - halfV, emotion, open) == c && IsFaceFeature(u + halfU, v - halfV, emotion, open) == c
                && IsFaceFeature(u - halfU, v + halfV, emotion, open) == c && IsFaceFeature(u + halfU, v + halfV, emotion, open) == c)
                return c ? 1f : 0f;
            const int n = 4;
            int hit = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    if (IsFaceFeature(u + (2f * (i + 0.5f) / n - 1f) * halfU, v + (2f * (j + 0.5f) / n - 1f) * halfV, emotion, open)) hit++;
            return hit / (float)(n * n);
        }

        /// <summary>Height of the sad mouth centre line at u. The smile flipped, highest at u 0.5.</summary>
        public static float FrownCentreV(float u)
        {
            float d = u - 0.5f;
            return 0.58f - 8f * d * d;
        }

        private static float HurtEyeV(float u, float cx)
        {
            float d = u - cx;
            return 0.66f - 6f * d * d; // upside-down U
        }

        private static float HurtMouthV(float u)
        {
            return 0.58f + 0.012f * (float)Math.Sin((u - 0.44f) / 0.12f * 3f * Math.PI);
        }

        /// <summary>A thick curved stroke along centreV between u0 and u1, with round ends.</summary>
        private static bool InStroke(float u, float v, float u0, float u1, Func<float, float> centreV, float half)
        {
            if (u >= u0 && u <= u1 && Math.Abs(v - centreV(u)) <= half) return true;
            if (DistSq(u, v, u0, centreV(u0)) <= half * half) return true;
            return DistSq(u, v, u1, centreV(u1)) <= half * half;
        }

        private static bool InEllipse(float u, float v, float cx, float cy, float ru, float rv)
        {
            float du = (u - cx) / ru, dv = (v - cy) / rv;
            return du * du + dv * dv <= 1f;
        }

        private static float DistSq(float u, float v, float cx, float cy)
        {
            float du = u - cx, dv = v - cy;
            return du * du + dv * dv;
        }

        /// <summary>Body colour for an emotion. A Dead body is about half grey and a quarter darker.</summary>
        public static (float R, float G, float B) BodyColor(SlimeType kind, float v, float u, SlimeEmotion emotion)
        {
            var c = BodyColor(kind, v, u);
            if (emotion != SlimeEmotion.Dead) return c;
            float grey = (c.R + c.G + c.B) / 3f;
            const float k = 0.75f;
            return ((c.R + (grey - c.R) * 0.5f) * k, (c.G + (grey - c.G) * 0.5f) * k, (c.B + (grey - c.B) * 0.5f) * k);
        }

        /// <summary>Body colour as r, g, b for a kind at texture height v (0..1). Bee Lover has black stripes.</summary>
        public static (float R, float G, float B) BodyColor(SlimeType kind, float v, float u = 0f)
        {
            switch (kind)
            {
                case SlimeType.Medic:
                    // Cake: sponge below a wavy frosting edge, light frosting on top. Texture v is up.
                    return v >= FrostingEdge(u) ? (1f, 0.93f, 0.95f) : (0.85f, 0.6f, 0.35f);
                case SlimeType.Banana:
                    // Banana yellow, with a brown stem tip at the top of the texture.
                    return v >= 0.96f ? (0.4f, 0.27f, 0.1f) : (1f, 0.87f, 0.2f);
                case SlimeType.Porter:
                    // Tan, with a dark-brown strap band that runs diagonally round the body.
                    return IsStrap(u, v) ? (0.36f, 0.22f, 0.1f) : (0.8f, 0.64f, 0.42f);
                case SlimeType.Prospector:
                    // Gold-brown, with a sparse sparkle of near-white gold texels.
                    return Sparkle(u, v) ? (1f, 0.95f, 0.7f) : (0.78f, 0.58f, 0.25f);
                case SlimeType.Casino:
                    // A poker chip: deep red with white bands that run round the body.
                    return IsChipBand(v) ? (0.96f, 0.95f, 0.92f) : (0.62f, 0.06f, 0.1f);
                case SlimeType.Scavenger:
                    return (0.78f, 0.82f, 0.72f); // dull bone-white with a grey-green tint
                case SlimeType.Battery:
                    return (0.62f, 0.95f, 0.15f); // yellow-green, bright
                case SlimeType.Rescue:
                    // Pale silver-white, with a darker diagonal stripe like silk thread.
                    return SilkStripe(u, v) ? (0.55f, 0.57f, 0.62f) : (0.9f, 0.9f, 0.93f);
                case SlimeType.Distraction:
                    // Hazard orange with one bright cyan band below the face rows.
                    return v >= 0.28f && v < 0.38f ? (0.2f, 0.95f, 1f) : (1f, 0.45f, 0.05f);
                case SlimeType.Cooking:
                    // Purple enamel pot with a cream rim band. Red is the Casino and orange the Distraction, so the pot is purple.
                    return v >= 0.78f && v <= 0.84f ? (0.97f, 0.95f, 0.85f) : (0.6f, 0.3f, 0.75f);
                case SlimeType.Scout:
                    return (0.3f, 0.95f, 0.55f); // mint green, no other kind is green
                case SlimeType.Lantern:
                    return (1f, 0.93f, 0.55f); // pale warm light, apart from the Bee Lover yellow
                case SlimeType.BeeLover:
                    int band = (int)Math.Floor(v * 8f);
                    return band % 2 == 0 ? (1f, 0.85f, 0.1f) : (0.05f, 0.05f, 0.05f);
                default:
                    return (0.25f, 0.5f, 1f);
            }
        }

        /// <summary>True on a diagonal band about a tenth of the texture wide.</summary>
        public static bool SilkStripe(float u, float v)
        {
            float t = (u + v * 0.5f) * 4f;
            float f = t - (float)Math.Floor(t);
            return f < 0.16f;
        }

        /// <summary>True on a Casino Slime white band: four stripes across the height of the body, each about 6 percent tall.</summary>
        public static bool IsChipBand(float v)
        {
            float f = (v * 4f) - (float)Math.Floor(v * 4f);
            return f < 0.12f || f > 0.88f;
        }

        /// <summary>True on the Porter strap: a diagonal band about 7 percent wide. It wraps round the body without a seam.</summary>
        public static bool IsStrap(float u, float v)
        {
            float w = u - 0.5f * v;
            w -= (float)Math.Floor(w);
            return w < 0.07f;
        }

        public const float PorterBodyAlpha = 0.6f;

        /// <summary>Texel opacity. A Porter body is see-through, so the carried items show. The strap and the face stay solid. Other kinds are solid.</summary>
        public static float Opacity(SlimeType kind, float u, float v, float faceCoverage)
            => kind == SlimeType.Scavenger ? (faceCoverage > 0f ? 1f : PorterBodyAlpha) : kind != SlimeType.Porter || faceCoverage > 0f || IsStrap(u, v) ? 1f : PorterBodyAlpha;

        /// <summary>True for about 2 percent of texels. A fixed hash of the 128 x 128 texel, so the result never changes.</summary>
        public static bool Sparkle(float u, float v)
        {
            int x = (int)Math.Floor(u * 128f), y = (int)Math.Floor(v * 128f);
            unchecked
            {
                uint h = (uint)x * 73856093u ^ (uint)y * 19349663u;
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                return h % 100u < 2u;
            }
        }

        /// <summary>Height (texture v) where the frosting starts at texture column u. A small wave, above the face.</summary>
        public static float FrostingEdge(float u)
        {
            return 0.9f + 0.03f * (float)Math.Sin(u * 6f * 2f * Math.PI);
        }

        /// <summary>An egg hatches when it is in the ship room. A held egg counts when its holder is in the ship room.</summary>
        public static bool ShouldHatch(bool isHeld, bool holderInShipRoom, bool isInShipRoom, SlimeType kind)
        {
            if (kind == SlimeType.None) return false;
            return isHeld ? holderInShipRoom : isInShipRoom;
        }
    }
}
