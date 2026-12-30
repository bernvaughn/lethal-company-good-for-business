using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure curves for the pose of a slime that watches a game: a lean, a forward tilt and a tense bob that speeds up.</summary>
    public static class CasinoAnticipation
    {
        public const float LeanMeters = 0.2f;
        public const float TiltDegrees = 10f;
        public const float BobAmplitude = 0.05f;
        public const float BaseHz = 0.9f;
        public const float HzPerStep = 0.15f;
        public const float MaxHz = 2.2f;
        public const float GlanceAmplitude = 6f;

        /// <summary>Bob speed in Hz after this many steps (Mines: safe tiles). Slow at first, capped.</summary>
        public static float BobHz(int step)
        {
            if (step < 0) step = 0;
            return Math.Min(MaxHz, BaseHz + HzPerStep * step);
        }

        /// <summary>A small squash and stretch, -amplitude..+amplitude, around 0.</summary>
        public static float Bob(float t, int step) => BobAmplitude * (float)Math.Sin(2.0 * Math.PI * BobHz(step) * t);

        /// <summary>A small slow yaw sway in degrees, so the face seems to follow the play.</summary>
        public static float GlanceDegrees(float t) => GlanceAmplitude * (float)Math.Sin(2.0 * Math.PI * 0.35 * t);
    }
}
