using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for the baby slime look and for which eggs hatch. No game types.</summary>
    public static class SlimeShape
    {
        /// <summary>True when the pixel at (u, v) is part of the happy carved face. Face space is 0..1, v up.</summary>
        public static bool IsFaceFeature(float u, float v)
        {
            return IsFaceFeature(u, v, SlimeEmotion.Happy);
        }

        /// <summary>True when the pixel at (u, v) is part of the carved face for an emotion. Face space is 0..1, v up.</summary>
        public static bool IsFaceFeature(float u, float v, SlimeEmotion emotion, bool open = false, bool highlight = true)
        {
            // An open mouth keeps the Happy eyes.
            return IsEye(u, v, open ? SlimeEmotion.Happy : emotion, highlight) || IsMouth(u, v, emotion, open);
        }

        /// <summary>True inside the wide dark mouth of an eating slime. It sits below the eyes.</summary>
        public static bool IsOpenMouth(float u, float v)
        {
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            return InEllipse(u, v, 0.5f, 0.50f, 0.13f, 0.11f);
        }

        /// <summary>True when the pixel at (u, v) is part of an eye for an emotion. highlight false fills the Watching highlight hole.</summary>
        public static bool IsEye(float u, float v, SlimeEmotion emotion, bool highlight = true)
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
                    // Wide eyes with a small highlight left uncovered in the upper part: they look alive and follow the play.
                    return (InEllipse(u, v, 0.25f, 0.65f, 0.15f, 0.2f) && (!highlight || !InEllipse(u, v, 0.27f, 0.72f, 0.035f, 0.045f)))
                        || (InEllipse(u, v, 0.75f, 0.65f, 0.15f, 0.2f) && (!highlight || !InEllipse(u, v, 0.77f, 0.72f, 0.035f, 0.045f)));
                case SlimeEmotion.Dead:
                    return InStroke(u, v, 0.15f, 0.37f, x => 0.62f, 0.02f)
                        || InStroke(u, v, 0.63f, 0.85f, x => 0.62f, 0.02f);
                case SlimeEmotion.Yawn:
                case SlimeEmotion.Asleep:
                    // Soft downward arcs, like a content sleeper. Thicker than the Dead flat line, so it never reads as dead.
                    return InStroke(u, v, 0.14f, 0.38f, x => AsleepEyeV(x, 0.26f), 0.028f)
                        || InStroke(u, v, 0.62f, 0.86f, x => AsleepEyeV(x, 0.74f), 0.028f);
                case SlimeEmotion.Hurt:
                    return InStroke(u, v, 0.17f, 0.35f, x => HurtEyeV(x, 0.26f), 0.04f)
                        || InStroke(u, v, 0.65f, 0.83f, x => HurtEyeV(x, 0.74f), 0.04f);
                default:
                    return InEllipse(u, v, 0.26f, 0.64f, 0.13f, 0.17f) || InEllipse(u, v, 0.74f, 0.64f, 0.13f, 0.17f);
            }
        }

        /// <summary>The sleeper's mouth dot: about two thirds across, just under the closed eyes.</summary>
        public const float AsleepMouthU = 0.62f, AsleepMouthV = 0.50f, AsleepMouthR = 0.04f;

        /// <summary>The yawn mouth: a filled circle centred on u 0.5.</summary>
        public const float YawnMouthV = 0.52f, YawnMouthR = 0.075f;

        private static float AsleepEyeV(float x, float centre)
        {
            float t = (x - centre) / 0.12f;
            return 0.64f - 0.06f * (1f - Math.Min(1f, t * t));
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
                    // a filled round "o", same size and place as the old ring
                    return DistSq(u, v, 0.5f, 0.58f) <= 0.055f * 0.055f;
                case SlimeEmotion.Watching:
                    return InEllipse(u, v, 0.5f, 0.54f, 0.035f, 0.05f); // a small open "ooh"
                case SlimeEmotion.Dead:
                    return InStroke(u, v, 0.45f, 0.55f, x => 0.55f, 0.015f);
                case SlimeEmotion.Yawn:
                    return DistSq(u, v, 0.5f, YawnMouthV) <= YawnMouthR * YawnMouthR; // a round open yawn, centred
                case SlimeEmotion.Asleep:
                    return DistSq(u, v, AsleepMouthU, AsleepMouthV) <= AsleepMouthR * AsleepMouthR; // a small round dot, low and to one side, like a sleeper's breath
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
        public static float FaceCoverage(float u, float v, float halfU, float halfV, SlimeEmotion emotion, bool open = false, bool highlight = true)
        {
            bool c = IsFaceFeature(u, v, emotion, open, highlight);
            if (IsFaceFeature(u - halfU, v - halfV, emotion, open, highlight) == c && IsFaceFeature(u + halfU, v - halfV, emotion, open, highlight) == c
                && IsFaceFeature(u - halfU, v + halfV, emotion, open, highlight) == c && IsFaceFeature(u + halfU, v + halfV, emotion, open, highlight) == c)
                return c ? 1f : 0f;
            const int n = 4;
            int hit = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    if (IsFaceFeature(u + (2f * (i + 0.5f) / n - 1f) * halfU, v + (2f * (j + 0.5f) / n - 1f) * halfV, emotion, open, highlight)) hit++;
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

        // The face covers 0.3 of the texture width, centred on the forward vertex, between these texture rows.
        public const float FaceWidth = 0.3f, FaceV0 = 0.25f, FaceV1 = 0.85f;

        /// <summary>Texture rows the eyes use (face rows 0.47..0.85 of the face height). Bands that keep clear of the eyes stay outside them.</summary>
        public const float EyeV0 = 0.52f, EyeV1 = 0.77f;
        /// <summary>Half the texture width of the face. Texture u within this of the front (u 0) is in the face columns.</summary>
        public const float EyeHalfU = 0.16f;
        /// <summary>The flat bottom cuts the body below this texture row, so a low band lives between this and the mouth.</summary>
        public const float LowV0 = 0.40f, LowV1 = 0.46f;

        /// <summary>The Dead tint: about half grey and a quarter darker.</summary>
        public static (float R, float G, float B) DeadTint((float R, float G, float B) c)
        {
            float grey = (c.R + c.G + c.B) / 3f;
            const float k = 0.75f;
            return ((c.R + (grey - c.R) * 0.5f) * k, (c.G + (grey - c.G) * 0.5f) * k, (c.B + (grey - c.B) * 0.5f) * k);
        }

        /// <summary>The colour change of an emotion. Only Dead changes it.</summary>
        public static (float R, float G, float B) EmotionTint((float R, float G, float B) c, SlimeEmotion emotion)
            => emotion == SlimeEmotion.Dead ? DeadTint(c) : c;

        /// <summary>Body colour for an emotion. A Dead body is about half grey and a quarter darker.</summary>
        public static (float R, float G, float B) BodyColor(SlimeType kind, float v, float u, SlimeEmotion emotion, bool classic = false)
        {
            var c = BodyColor(kind, v, u, classic);
            return emotion != SlimeEmotion.Dead ? c : DeadTint(c);
        }

        private const float PI2 = (float)(2.0 * Math.PI);

        private static float Frac(float x) => x - (float)Math.Floor(x);

        /// <summary>Distance from u to the front column (u 0, which wraps to 1), in texture width.</summary>
        public static float FrontDistance(float u) { float f = Frac(u); return Math.Min(f, 1f - f); }

        /// <summary>Body colour as r, g, b for a kind at texture height v (0..1). The owner's looks, or the old looks when <paramref name="classic"/>.</summary>
        public static (float R, float G, float B) BodyColor(SlimeType kind, float v, float u = 0f, bool classic = false)
        {
            if (classic) return ClassicBodyColor(kind, v, u);
            switch (kind)
            {
                case SlimeType.Equipment:
                    return v >= 0.42f && v < 0.44f ? (0.96f, 0.97f, 1f) : (0.25f, 0.5f, 1f);
                case SlimeType.BeeLover:
                    return BeeStripe(v) ? (0.05f, 0.05f, 0.05f) : (1f, 0.85f, 0.1f);
                case SlimeType.Medic:
                    {
                        if (v >= 0.42f && v < 0.44f) return (1f, 0.96f, 0.82f); // thin cream line
                        if (v < DrippyFrostingEdge(u)) return (0.85f, 0.6f, 0.35f);
                        int s = Sprinkle(u, v);
                        return s >= 0 ? SprinkleColor(s) : (1f, 0.93f, 0.95f);
                    }
                case SlimeType.Porter:
                    return ShoulderStrap(u, v) ? (0.29f, 0.33f, 0.19f) : PorterCanvas;
                case SlimeType.Scavenger:
                    if (ZipperLine(u, v)) return ((int)Math.Floor(v * 70f)) % 2 == 0 ? (0.93f, 0.92f, 0.85f) : (0.62f, 0.62f, 0.56f);
                    return ScavengerBand(v) ? (0.3f, 0.36f, 0.3f) : (0.5f, 0.57f, 0.46f);
                case SlimeType.Casino:
                    return CasinoColor(u, v);
                case SlimeType.Distraction:
                    return HazardBand(v) ? (HazardBlack(u, v) ? (0.07f, 0.07f, 0.07f) : (1f, 0.85f, 0.1f)) : (1f, 0.45f, 0.05f);
                case SlimeType.Forager:
                    if (BasketRim(v)) return (0.4f, 0.26f, 0.1f);
                    return Weave(u, v) != WeaveKind.None ? (0.5f, 0.34f, 0.14f) : (0.7f, 0.52f, 0.28f);
                default:
                    return ClassicBodyColor(kind, v, u); // Scout, Lantern, Rescue and Cooking keep their look
            }
        }

        /// <summary>The looks before the owner's picks. Kept as it was.</summary>
        public static (float R, float G, float B) ClassicBodyColor(SlimeType kind, float v, float u = 0f)
        {
            switch (kind)
            {
                case SlimeType.Medic:
                    // Cake: sponge below a wavy frosting edge, light frosting on top. Texture v is up.
                    return v >= FrostingEdge(u) ? (1f, 0.93f, 0.95f) : (0.85f, 0.6f, 0.35f);
                case SlimeType.Porter:
                    // Tan, with a dark-brown strap band that runs diagonally round the body.
                    return IsStrap(u, v) ? (0.36f, 0.22f, 0.1f) : (0.8f, 0.64f, 0.42f);
                case SlimeType.Casino:
                    // A poker chip: deep red with white bands that run round the body.
                    return IsChipBand(v) ? (0.96f, 0.95f, 0.92f) : (0.62f, 0.06f, 0.1f);
                case SlimeType.Scavenger:
                    return (0.78f, 0.82f, 0.72f); // dull bone-white with a grey-green tint
                case SlimeType.Rescue:
                    // Pale silver-white, with a darker diagonal stripe like silk thread.
                    return SilkStripe(u, v) ? (0.55f, 0.57f, 0.62f) : (0.9f, 0.9f, 0.93f);
                case SlimeType.Distraction:
                    // Hazard orange with one bright cyan band below the face rows.
                    return v >= 0.28f && v < 0.38f ? (0.2f, 0.95f, 1f) : (1f, 0.45f, 0.05f);
                case SlimeType.Cooking:
                    // Purple enamel pot with a cream rim band. Red is the Casino and orange the Distraction, so the pot is purple.
                    return v >= 0.78f && v <= 0.84f ? (0.97f, 0.95f, 0.85f) : (0.6f, 0.3f, 0.75f);
                case SlimeType.Forager:
                    return (0.36f, 0.48f, 0.2f); // moss green: darker and duller than the mint Scout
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

        // ---- Pattern functions for the owner's looks. v is texture height (0 bottom, 1 top), u wraps with the front at 0. ----

        /// <summary>Bee Lover black stripes: two on the brow and one low. None across the eyes.</summary>
        public static bool BeeStripe(float v) => v >= 0.80f && v < 0.855f || v >= 0.90f && v < 0.955f || v >= 0.40f && v < 0.45f;

        /// <summary>Medic frosting edge: lower and uneven, with drips. It stays above the eye rows.</summary>
        public static float DrippyFrostingEdge(float u)
        {
            float wave = 0.02f * (float)Math.Sin(u * 5f * PI2 + 0.7f);
            float d = (float)Math.Sin(u * 7f * PI2 + 1.9f);
            float drip = d > 0f ? (float)Math.Pow(d, 6) * 0.07f : 0f;
            return 0.88f + wave - drip;
        }

        public const int SprinkleCount = 6;
        private static readonly float[] SprinkleU = { 0.04f, 0.19f, 0.36f, 0.52f, 0.71f, 0.87f };
        private static readonly (float R, float G, float B)[] SprinkleColors =
        {
            (0.95f, 0.2f, 0.3f), (0.2f, 0.6f, 0.95f), (0.3f, 0.8f, 0.35f), (0.98f, 0.8f, 0.15f), (0.7f, 0.35f, 0.9f), (1f, 0.5f, 0.15f),
        };

        /// <summary>The sprinkle at (u, v), 0..5, or -1. They lie on the frosting above its highest edge.</summary>
        public static int Sprinkle(float u, float v)
        {
            for (int i = 0; i < SprinkleCount; i++)
            {
                float du = u - SprinkleU[i];
                du -= (float)Math.Round(du);
                float dv = v - (i % 2 == 0 ? 0.935f : 0.945f);
                if ((du / 0.03f) * (du / 0.03f) + (dv / 0.014f) * (dv / 0.014f) <= 1f) return i;
            }
            return -1;
        }

        public static (float R, float G, float B) SprinkleColor(int index) => SprinkleColors[((index % SprinkleCount) + SprinkleCount) % SprinkleCount];

        internal static readonly (float R, float G, float B) PorterCanvas = (0.54f, 0.60f, 0.36f);

        /// <summary>Two straps bow out beside the face. Widen them in UV space as the dome narrows.</summary>
        public static bool ShoulderStrap(float u, float v)
        {
            if (v < 0.35f) return false;
            float latitude = (v - 0.5f) * (float)Math.PI;
            float ring = (float)Math.Cos(latitude);
            float centre = 0.126f + 0.031f * ring * ring;
            return Math.Abs(FrontDistance(u) - centre) * Math.Max(0.55f, ring) < 0.017f;
        }

        /// <summary>Scavenger darker band low on the body bag.</summary>
        public static bool ScavengerBand(float v) => v >= 0.41f && v < 0.46f;

        /// <summary>The pale zipper: a thin line at the front, from the top of the head down to the brow.</summary>
        public static bool ZipperLine(float u, float v) => FrontDistance(u) < 0.006f && v >= 0.79f;

        public const float TuxTopV = 0.47f, ShirtPointV = 0.395f, ShirtHalfU = 0.02f;
        public const float PipRowV = 0.51f;
        public enum TuxPart { None, Jacket, Lapel, Shirt, BowTie, BowEdge, Stud }

        private static (float R, float G, float B) CasinoColor(float u, float v)
        {
            var white = (0.96f, 0.95f, 0.92f);
            if (DiamondPip(u, v)) return white;
            switch (TuxAt(u, v))
            {
                case TuxPart.Jacket:
                case TuxPart.BowTie: return SlimeDecor.Rgb(DecorColor.Black);
                case TuxPart.Lapel: return (0.17f, 0.17f, 0.19f);
                case TuxPart.Shirt: return white;
                case TuxPart.BowEdge:
                case TuxPart.Stud: return SlimeDecor.Rgb(DecorColor.Gold);
                default: return (0.62f, 0.06f, 0.1f);
            }
        }

        /// <summary>The shirt and bow straddle the front seam. The jacket wraps all the way round.</summary>
        public static TuxPart TuxAt(float u, float v)
        {
            if (v >= TuxTopV) return TuxPart.None;
            float du = FrontDistance(u);
            if (v < ShirtPointV || du > 0.031f) return TuxPart.Jacket;

            // The wings flare out from a small central knot.
            float dv = Math.Abs(v - 0.45f);
            float bowHeight = 0.004f + 0.011f * du / 0.028f;
            if (du < 0.005f) bowHeight = 0.007f;
            if (du <= 0.028f && dv <= bowHeight) return TuxPart.BowTie;
            if (dv <= bowHeight + 0.004f) return TuxPart.BowEdge;

            float shirt = ShirtHalfU * (v - ShirtPointV) / (TuxTopV - ShirtPointV);
            if (du >= shirt + 0.007f) return TuxPart.Jacket;
            if (du >= shirt) return TuxPart.Lapel;
            if (InEllipse(du, v, 0f, 0.425f, 0.0035f, 0.006f)
                || InEllipse(du, v, 0f, 0.412f, 0.0035f, 0.006f)) return TuxPart.Stud;
            return TuxPart.Shirt;
        }

        /// <summary>Leave out whole diamonds where the row above the jacket meets the face.</summary>
        public static bool DiamondPip(float u, float v)
        {
            const float spacing = 0.105f;
            const float halfU = 0.024f, halfV = 0.033f;
            float dv = Math.Abs(v - PipRowV);
            if (dv > halfV) return false;
            // Space three on either side of the back diamond, up to the edge of the face.
            float offset = 0.5f - FrontDistance(u);
            float centre = (float)Math.Round(offset / spacing) * spacing;
            return 0.5f - centre - halfU >= EyeHalfU
                && Math.Abs(offset - centre) / halfU + dv / halfV <= 1f;
        }

        /// <summary>The Distraction low band, where yellow and black stripes run.</summary>
        public static bool HazardBand(float v) => v >= 0.40f && v < 0.46f;

        /// <summary>True on a black diagonal stripe of the hazard band. Yellow and black take half each.</summary>
        public static bool HazardBlack(float u, float v) => Frac(u * 16f + v * 6f) < 0.5f;

        public enum WeaveKind { None, Level, Upright }

        public const float WeaveRows = 20f, WeaveColumns = 24f;

        /// <summary>Basket weave: level lines, and short uprights that sit staggered between them row by row.</summary>
        public static WeaveKind Weave(float u, float v)
        {
            float row = v * WeaveRows;
            float rowFrac = Frac(row);
            if (rowFrac < 0.14f) return WeaveKind.Level;
            float offset = ((int)Math.Floor(row)) % 2 == 0 ? 0f : 0.5f;
            return Frac(u * WeaveColumns + offset) < 0.14f ? WeaveKind.Upright : WeaveKind.None;
        }

        /// <summary>The darker basket rim on the brow, above the eyes.</summary>
        public static bool BasketRim(float v) => v >= 0.80f && v < 0.86f;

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

        /// <summary>True when a kind has texels below full opacity. Only those bodies need the see-through material.</summary>
        public static bool IsSeeThrough(SlimeType kind, bool classic = false)
            => classic && (kind == SlimeType.Porter || kind == SlimeType.Scavenger || kind == SlimeType.Forager);

        /// <summary>Only classic bodies can show their contents.</summary>
        public static float Opacity(SlimeType kind, float u, float v, float faceCoverage, bool classic = false)
            => classic ? ClassicOpacity(kind, u, v, faceCoverage) : 1f;

        /// <summary>The opacity before the owner's picks.</summary>
        public static float ClassicOpacity(SlimeType kind, float u, float v, float faceCoverage)
            => kind == SlimeType.Scavenger || kind == SlimeType.Forager ? (faceCoverage > 0f ? 1f : PorterBodyAlpha) : kind != SlimeType.Porter || faceCoverage > 0f || IsStrap(u, v) ? 1f : PorterBodyAlpha;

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
