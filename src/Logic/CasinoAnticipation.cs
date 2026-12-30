using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure curves for the pose of a slime that watches a game: a lean, a forward tilt and a tense bob that speeds up.</summary>
    public static class CasinoAnticipation
    {
        public const float LeanMeters = 0.2f;
        public const float TiltDegrees = 10f;
        public const float GlanceAmplitude = 6f;
        public const float StartHz = 1f;
        public const float MaxHz = 2f;
        public const float HzPerStep = 0.15f;
        public const float HzPerSecond = 0.02f;
        public const float ShallowDepth = 0.15f;
        public const float DeepDepth = 0.22f;
        public const float BlendSeconds = 0.2f;
        public const float BabyScale = 0.5f;
        private const float DownPart = 0.35f;

        /// <summary>Nods per second. One at the start, quicker with each step (Mines safe tile) and with time, at most two.</summary>
        public static float NodHz(int step, float seconds)
        {
            if (step < 0) step = 0;
            if (seconds < 0f || float.IsNaN(seconds)) seconds = 0f;
            return Math.Min(MaxHz, StartHz + HzPerStep * step + HzPerSecond * seconds);
        }

        /// <summary>How deep the squash goes (0.15 shorter at first, 0.22 at full speed).</summary>
        public static float Depth(float hz)
        {
            float k = (Math.Min(MaxHz, Math.Max(StartHz, hz)) - StartHz) / (MaxHz - StartHz);
            return ShallowDepth + (DeepDepth - ShallowDepth) * k;
        }

        private static float Smooth(float x) => x * x * (3f - 2f * x);

        /// <summary>One nod, 0..1 by phase (any real number, only the fraction counts): eased down, then spring back up.</summary>
        public static float Nod(float phase)
        {
            float p = phase - (float)Math.Floor(phase);
            if (p < DownPart) return Smooth(p / DownPart);
            return 1f - Smooth((p - DownPart) / (1f - DownPart));
        }

        /// <summary>Body height scale at a nod amount (0..1): shorter by the depth. Width follows as 1 / sqrt, so the volume stays.</summary>
        public static float HeightScale(float nod, float depth) => 1f - depth * nod;

        /// <summary>The forward tilt in degrees for a nod amount: 10 at the shallow depth, 15 at the deep one.</summary>
        public static float Tilt(float nod, float depth)
            => nod * (TiltDegrees + 5f * (depth - ShallowDepth) / (DeepDepth - ShallowDepth));

        /// <summary>A small slow yaw sway in degrees, so the face seems to follow the play.</summary>
        public static float GlanceDegrees(float t) => GlanceAmplitude * (float)Math.Sin(2.0 * Math.PI * 0.35 * t);
    }
}
