using System;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>The rules for a player who falls onto a slime and bounces. Pure: no Unity types, so a test can check every rule.</summary>
    public static class SlimeBounce
    {
        /// <summary>Slower falls than this (m/s) never bounce. Walking into a slime or standing on one does nothing.</summary>
        public const float MinFallSpeed = 5f;
        /// <summary>The top half of the body counts as the landing surface.</summary>
        public const float UpperShare = 0.5f;
        /// <summary>Feet this far above the drawn top still count (metres).</summary>
        public const float TopMargin = 0.15f;
        public const float GraceSeconds = 3f;
        public const float GroundedEndSeconds = 0.3f;
        public const float StrengthFullSpeed = 30f;
        public const float SizeFactorMin = 0.9f;
        public const float SizeFactorMax = 1.1f;
        public const float RepeatSeconds = 0.25f;

        public const float FactorDefault = 0.6f, FactorMin = 0f, FactorMax = 1f;
        public const float MinSpeedDefault = 8f, MinSpeedLow = 0f, MinSpeedHigh = 20f;
        public const float MaxSpeedDefault = 24f, MaxSpeedLow = 5f, MaxSpeedHigh = 40f;
        public const float JumpBoostDefault = 1.25f, JumpBoostMin = 1f, JumpBoostMax = 2f;
        public const float VolumeDefault = 0.8f, VolumeMin = 0f, VolumeMax = 1f;

        public static bool IsFalling(float fallSpeed) => fallSpeed >= MinFallSpeed;

        /// <summary>A bigger stage gives a slightly bigger bounce: 0.9 at stage 0 up to 1.1 at the largest stage.</summary>
        public static float SizeFactor(int stage, int maxStage)
        {
            if (maxStage <= 0) return 1f;
            float t = Math.Max(0, Math.Min(stage, maxStage)) / (float)maxStage;
            return SizeFactorMin + (SizeFactorMax - SizeFactorMin) * t;
        }

        /// <summary>
        /// The upward speed (m/s) after a landing at fallSpeed (m/s, positive). Grows with the fall speed and the slime size,
        /// then is held between min and max. The max caps the final value, jump boost included.
        /// </summary>
        public static float BounceSpeed(float fallSpeed, float factor, float min, float max, bool jumpHeld, float jumpBoost, int stage, int maxStage)
        {
            if (max < min) max = min;
            float v = Math.Max(0f, fallSpeed) * factor * SizeFactor(stage, maxStage) * (jumpHeld ? Math.Max(1f, jumpBoost) : 1f);
            return Math.Max(min, Math.Min(max, v));
        }

        /// <summary>
        /// Did the feet land on the upper part of the body? The feet moved from prevFootY to footY this frame.
        /// horizDist is the sideways distance to the body axis. baseY and height give the body span.
        /// A same-frame pass through the body down to the floor still counts. Feet already at floor level never count.
        /// </summary>
        public static bool Touches(float prevFootY, float footY, float horizDist, float baseY, float height, float radius, float playerRadius)
        {
            if (horizDist > radius + playerRadius * 0.5f) return false;
            float lower = baseY + UpperShare * height;
            float upper = baseY + height + TopMargin;
            if (prevFootY < lower) return false;
            float lo = Math.Min(footY, prevFootY), hi = Math.Max(footY, prevFootY);
            return hi >= lower && lo <= upper;
        }

        /// <summary>0..1 for the squash depth and the volume.</summary>
        public static float Strength(float fallSpeed)
            => Math.Max(0f, Math.Min(1f, fallSpeed / StrengthFullSpeed));

        public static string LogLine(string name, string kind, int stage, float fall, float bounce)
            => string.Format(CultureInfo.InvariantCulture,
                "Player {0} bounced on {1} Slime (stage {2}): fall speed {3:0.0} m/s, bounce speed {4:0.0} m/s, fall damage cancelled",
                name, kind, stage, fall, bounce);
    }

    /// <summary>
    /// The fall damage grace after a bounce. It lasts until GraceSeconds pass, or until the player has stood on the ground
    /// for GroundedEndSeconds without a break. So the landing after a bounce is also free.
    /// </summary>
    public sealed class BounceGrace
    {
        private float _start = float.NegativeInfinity;
        private float _groundedSince = -1f;

        public void Start(float now) { _start = now; _groundedSince = -1f; }

        public bool Active(float now, bool grounded)
        {
            if (now < _start || now - _start >= SlimeBounce.GraceSeconds) return false;
            if (!grounded) { _groundedSince = -1f; return true; }
            if (_groundedSince < 0f) _groundedSince = now;
            if (now - _groundedSince >= SlimeBounce.GroundedEndSeconds) { _start = float.NegativeInfinity; return false; }
            return true;
        }

        public void Clear() { _start = float.NegativeInfinity; _groundedSince = -1f; }
    }
}
