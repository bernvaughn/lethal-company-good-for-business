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
            // Eyes: two slightly tall ovals.
            if (InEllipse(u, v, 0.30f, 0.64f, 0.09f, 0.12f)) return true;
            if (InEllipse(u, v, 0.70f, 0.64f, 0.09f, 0.12f)) return true;
            // Mouth: one smooth smile with round ends.
            if (u >= SmileU0 && u <= SmileU1 && Math.Abs(v - SmileCentreV(u)) <= SmileHalf) return true;
            if (DistSq(u, v, SmileU0, SmileCentreV(SmileU0)) <= SmileHalf * SmileHalf) return true;
            if (DistSq(u, v, SmileU1, SmileCentreV(SmileU1)) <= SmileHalf * SmileHalf) return true;
            return false;
        }

        private const float SmileU0 = 0.20f, SmileU1 = 0.80f, SmileHalf = 0.045f;

        /// <summary>Height of the smile centre line at u. A smooth parabola, lowest at u 0.5.</summary>
        public static float SmileCentreV(float u)
        {
            float d = u - 0.5f;
            return 0.16f + d * d;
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
