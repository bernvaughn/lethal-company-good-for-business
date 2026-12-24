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
        public static bool IsFaceFeature(float u, float v, SlimeEmotion emotion)
        {
            return IsEye(u, v, emotion) || IsMouth(u, v, emotion);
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
                case SlimeEmotion.Hurt:
                    return InStroke(u, v, 0.17f, 0.35f, x => HurtEyeV(x, 0.26f), 0.04f)
                        || InStroke(u, v, 0.65f, 0.83f, x => HurtEyeV(x, 0.74f), 0.04f);
                default:
                    return InEllipse(u, v, 0.26f, 0.64f, 0.13f, 0.17f) || InEllipse(u, v, 0.74f, 0.64f, 0.13f, 0.17f);
            }
        }

        /// <summary>True when the pixel at (u, v) is part of the mouth for an emotion.</summary>
        public static bool IsMouth(float u, float v, SlimeEmotion emotion)
        {
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            switch (emotion)
            {
                case SlimeEmotion.Excited:
                    {
                        // Open "D" mouth: between a small curve below and a flat line above.
                        float d = u - 0.5f;
                        return Math.Abs(d) <= 0.07f && v <= 0.61f && v >= 0.51f + 8f * d * d;
                    }
                case SlimeEmotion.Sad:
                    return InStroke(u, v, 0.45f, 0.55f, FrownCentreV, 0.03f);
                case SlimeEmotion.Scared:
                    {
                        float dsq = DistSq(u, v, 0.5f, 0.58f);
                        return dsq <= 0.055f * 0.055f && dsq >= 0.03f * 0.03f;
                    }
                case SlimeEmotion.Hurt:
                    return InStroke(u, v, 0.44f, 0.56f, HurtMouthV, 0.03f);
                default:
                    return InStroke(u, v, SmileU0, SmileU1, SmileCentreV, SmileHalf);
            }
        }

        private const float SmileU0 = 0.45f, SmileU1 = 0.55f, SmileHalf = 0.03f;

        /// <summary>Height of the smile centre line at u. A smooth parabola, lowest at u 0.5.</summary>
        public static float SmileCentreV(float u)
        {
            float d = u - 0.5f;
            return 0.57f + 8f * d * d;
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

        /// <summary>Body colour as r, g, b for a kind at texture height v (0..1). Bee Lover has black stripes.</summary>
        public static (float R, float G, float B) BodyColor(SlimeType kind, float v, float u = 0f)
        {
            switch (kind)
            {
                case SlimeType.Medic:
                    // Cake: sponge below a wavy frosting edge, light frosting on top. Texture v is up.
                    return v >= FrostingEdge(u) ? (1f, 0.93f, 0.95f) : (0.85f, 0.6f, 0.35f);
                case SlimeType.BeeLover:
                    int band = (int)Math.Floor(v * 8f);
                    return band % 2 == 0 ? (1f, 0.85f, 0.1f) : (0.05f, 0.05f, 0.05f);
                default:
                    return (0.25f, 0.5f, 1f);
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
