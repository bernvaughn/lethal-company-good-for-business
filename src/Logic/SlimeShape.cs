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

        /// <summary>True when the pixel at (u, v) is part of the carved face. Face space is 0..1, v up.</summary>
        public static bool IsFaceFeature(float u, float v)
        {
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            // Eyes: triangles pointing up, centred at u 0.28 and 0.72, v 0.55..0.80.
            if (InUpTriangle(u, v, 0.28f, 0.55f, 0.80f, 0.12f)) return true;
            if (InUpTriangle(u, v, 0.72f, 0.55f, 0.80f, 0.12f)) return true;
            // Nose: small triangle.
            if (InUpTriangle(u, v, 0.5f, 0.40f, 0.52f, 0.06f)) return true;
            // Mouth: zig-zag band between v 0.12 and 0.30.
            if (u >= 0.15f && u <= 0.85f)
            {
                float t = (u - 0.15f) / 0.70f * 4f;
                float frac = t - (float)Math.Floor(t);
                float tri = frac < 0.5f ? frac * 2f : (1f - frac) * 2f;
                float centre = 0.16f + 0.10f * tri;
                if (Math.Abs(v - centre) <= 0.045f) return true;
            }
            return false;
        }

        private static bool InUpTriangle(float u, float v, float cx, float baseV, float topV, float halfBase)
        {
            if (v < baseV || v > topV) return false;
            float k = 1f - (v - baseV) / (topV - baseV);
            return Math.Abs(u - cx) <= halfBase * k;
        }

        /// <summary>Body colour as r, g, b for a kind at texture height v (0..1). Bee Lover has black stripes.</summary>
        public static (float R, float G, float B) BodyColor(SlimeType kind, float v)
        {
            switch (kind)
            {
                case SlimeType.BeeLover:
                    int band = (int)Math.Floor(v * 8f);
                    return band % 2 == 0 ? (1f, 0.85f, 0.1f) : (0.05f, 0.05f, 0.05f);
                default:
                    return (0.25f, 0.5f, 1f);
            }
        }

        /// <summary>An egg hatches when it is in the ship room. A held egg counts when its holder is in the ship room.</summary>
        public static bool ShouldHatch(bool isHeld, bool holderInShipRoom, bool isInShipRoom, SlimeType kind)
        {
            if (kind == SlimeType.None) return false;
            return isHeld ? holderInShipRoom : isInShipRoom;
        }
    }
}
