using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The visible squeeze of a too-big slime through the ship door, and the fade used when it cannot reach the door.
    /// Pure maths. Every peer plays the same curve from the same start, so the squeeze is the same on every screen.
    /// </summary>
    public static class DoorSqueeze
    {
        /// <summary>The slime waits this long to reach the door. After that it fades out and in at the door.</summary>
        public const float ReachTimeoutSeconds = 10f;
        /// <summary>How close (flat, metres) to the inside door point the slime must be to start the squeeze.</summary>
        public const float ReachMeters = 1.5f;
        public const float NarrowSeconds = 0.4f;
        public const float SlideSeconds = 1.2f;
        public const float PopSeconds = 0.4f;
        public const float TotalSeconds = NarrowSeconds + SlideSeconds + PopSeconds;
        public const float FadeOutSeconds = 0.4f;
        public const float FadeInSeconds = 0.4f;
        public const float FadeTotalSeconds = FadeOutSeconds + FadeInSeconds;
        /// <summary>Width of the body past the door frame, in metres. A little room so the sides do not touch the frame.</summary>
        public const float Margin = 0.1f;
        /// <summary>Lateral factor used when the door width is unknown.</summary>
        public const float UnknownLateral = 0.6f;
        /// <summary>The body never gets taller than this factor while squeezed.</summary>
        public const float MaxHeight = 2f;
        private const float FadeFloor = 0.02f;

        /// <summary>
        /// The squeezed scale (lateral, height, depth) for a body of <paramref name="bodyWidth"/> metres in a door of
        /// <paramref name="doorWidth"/> metres. The volume stays the same. A door width of 0 means unknown.
        /// </summary>
        public static (float lateral, float height, float depth) Scale(float bodyWidth, float doorWidth, float margin)
        {
            float lateral = doorWidth <= 0f || bodyWidth <= 0f ? UnknownLateral : Math.Min(1f, Math.Max(0.05f, (doorWidth - margin) / bodyWidth));
            float height = Math.Min(MaxHeight, 1f / (float)Math.Sqrt(lateral));
            float depth = 1f / (lateral * height);
            return (lateral, height, depth);
        }

        public const float MinDrawnWidthDefault = 0.65f, MinDrawnWidthMin = 0.3f, MinDrawnWidthMax = 1f;
        public const float MaxDrawnHeightDefault = 1.15f, MaxDrawnHeightMin = 1f, MaxDrawnHeightMax = 2f;

        /// <summary>
        /// The drawn squeeze scale (lateral, height, depth). Never narrower than <paramref name="minWidth"/>, never taller
        /// than <paramref name="maxHeight"/>. The volume stays the same; the rest goes along the direction of travel.
        /// Visual only: it does not change which openings a slime can pass.
        /// </summary>
        public static (float lateral, float height, float depth) DrawnScale(float bodyWidth, float openingWidth, float margin, float minWidth, float maxHeight)
        {
            minWidth = Math.Min(MinDrawnWidthMax, Math.Max(MinDrawnWidthMin, minWidth));
            maxHeight = Math.Min(MaxDrawnHeightMax, Math.Max(MaxDrawnHeightMin, maxHeight));
            float raw = openingWidth <= 0f || bodyWidth <= 0f ? UnknownLateral : Math.Min(1f, Math.Max(0.05f, (openingWidth - margin) / bodyWidth));
            float lateral = Math.Min(1f, Math.Max(minWidth, raw));
            float height = Math.Max(1f, Math.Min(maxHeight, 1f / (float)Math.Sqrt(lateral)));
            float depth = 1f / (lateral * height);
            return (lateral, height, depth);
        }

        /// <summary>The scale at squeeze weight w: 1 is the full squeeze, 0 is none, below 0 is the pop overshoot.</summary>
        public static (float lateral, float height, float depth) Blend((float lateral, float height, float depth) full, float w)
            => (1f + (full.lateral - 1f) * w, 1f + (full.height - 1f) * w, 1f + (full.depth - 1f) * w);

        /// <summary>
        /// Progress 0..1 along the path from the inside point to the deck, and the squeeze weight, at <paramref name="t"/>
        /// seconds after the start. Narrow at the start, slide through, then pop back to full size with a small overshoot.
        /// </summary>
        public static (float progress, float weight) Pose(float t)
        {
            if (t <= 0f) return (0f, 0f);
            if (t >= TotalSeconds) return (1f, 0f);
            if (t < NarrowSeconds)
            {
                float u = Smooth(t / NarrowSeconds);
                return (0f, u);
            }
            if (t < NarrowSeconds + SlideSeconds) return (Smooth((t - NarrowSeconds) / SlideSeconds), 1f);
            float p = (t - NarrowSeconds - SlideSeconds) / PopSeconds;
            if (p >= 1f) return (1f, 0f);
            return (1f, (1f - Smooth(p)) - 0.15f * (float)Math.Sin(Math.PI * p));
        }

        /// <summary>
        /// The size factor of a slime that fades out where it stands and fades in at the door. Second value true once the
        /// slime has moved to the door. The factor is small, never zero, at the middle.
        /// </summary>
        public static (float factor, bool atDoor) Fade(float t)
        {
            if (t <= 0f) return (1f, false);
            if (t < FadeOutSeconds) return (1f - (1f - FadeFloor) * Smooth(t / FadeOutSeconds), false);
            float p = (t - FadeOutSeconds) / FadeInSeconds;
            if (p >= 1f) return (1f, true);
            return (FadeFloor + (1f - FadeFloor) * Smooth(p) + 0.08f * (float)Math.Sin(Math.PI * p), true);
        }

        private static float Smooth(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }
    }
}
