using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Where a Lantern Slime is, for its light. Plain data, no game types.</summary>
    public enum LightPlace { Facility, Ship, Outside, Orbit }

    /// <summary>The weather that darkens the sky. Mapped from the game's level weather by the caller.</summary>
    public enum SkyWeather { Clear, Dust, Rainy, Stormy, Foggy, Flooded, Eclipsed }

    /// <summary>
    /// Pure rules for how bright a Lantern Slime shines by place and by how dark it is outside.
    /// The host works out the factor. Every peer fades toward it.
    /// </summary>
    public static class LanternDim
    {
        public const float FaceGlowShare = 0.1f;

        public static (float R, float G, float B) FaceEmissive((float R, float G, float B) eye, float bodyValue, float coverage)
        {
            float value = SlimeFace.Value(eye);
            if (value <= 0f) return (0f, 0f, 0f);
            float scale = FaceGlowShare * bodyValue * coverage / value;
            return (eye.R * scale, eye.G * scale, eye.B * scale);
        }

        public const float FadeSeconds = 1.5f;
        public const float DuskStartHour = 17f;
        public const float DuskEndHour = 20f;
        public const float DefaultGlowStrength = 0.5f;
        public const float MaxGlowStrength = 1f;

        private static float Clamp01(float v, float fallback)
            => float.IsNaN(v) || float.IsInfinity(v) ? fallback : Math.Max(0f, Math.Min(1f, v));

        /// <summary>Hour of the day, as the HUD clock shows it. The day starts at 6:00.</summary>
        public static float ClockHour(float normalizedTime, int numberOfHours)
        {
            int hours = numberOfHours <= 0 ? 18 : numberOfHours;
            float t = float.IsNaN(normalizedTime) || float.IsInfinity(normalizedTime) ? 0f : normalizedTime;
            return 6f + t * hours;
        }

        /// <summary>The least darkness the weather gives, 0 to 1.</summary>
        public static float WeatherFloor(SkyWeather w)
        {
            switch (w)
            {
                case SkyWeather.Eclipsed: return 1f;
                case SkyWeather.Stormy: return 0.5f;
                case SkyWeather.Foggy: return 0.5f;
                case SkyWeather.Flooded: return 0.3f;
                case SkyWeather.Rainy: return 0.3f;
                case SkyWeather.Dust: return 0.2f;
                default: return 0f;
            }
        }

        /// <summary>How dark it is outside, 0 (full day) to 1 (night). A clock that does not run gives no time darkness.</summary>
        public static float Darkness(float normalizedTime, int numberOfHours, bool clockRuns, SkyWeather weather)
        {
            float time = 0f;
            if (clockRuns)
            {
                float h = ClockHour(normalizedTime, numberOfHours);
                float x = Clamp01((h - DuskStartHour) / (DuskEndHour - DuskStartHour), 0f);
                time = x * x * (3f - 2f * x);
            }
            return Math.Max(time, WeatherFloor(weather));
        }

        /// <summary>Light factor outside by darkness: the daylight factor by day, 1 at night.</summary>
        public static float OutdoorFactor(float darkness, float daylightFactor)
        {
            float d = Clamp01(darkness, 0f);
            float day = Clamp01(daylightFactor, 1f);
            return day + (1f - day) * d;
        }

        /// <summary>Factor on the normal light of a Lantern Slime, 0 to 1.</summary>
        public static float Factor(LightPlace place, float darkness, float shipFactor, float daylightFactor)
        {
            switch (place)
            {
                case LightPlace.Facility: return 1f;
                case LightPlace.Ship:
                case LightPlace.Orbit: return Clamp01(shipFactor, 1f);
                default: return OutdoorFactor(darkness, daylightFactor);
            }
        }

        /// <summary>Move the shown factor toward the target. A full swing (0 to 1) takes <paramref name="seconds"/>.</summary>
        public static float Fade(float shown, float target, float dt, float seconds = FadeSeconds)
        {
            float s = Clamp01(shown, 1f);
            float t = Clamp01(target, 1f);
            if (float.IsNaN(dt) || dt <= 0f) return s;
            float step = dt / Math.Max(0.01f, seconds);
            if (s < t) return Math.Min(t, s + step);
            return Math.Max(t, s - step);
        }

        /// <summary>Round to 0.01, so the host writes only real changes.</summary>
        public static float Quantise(float f) => (float)Math.Round(Clamp01(f, 1f) * 100f) / 100f;

        /// <summary>Emissive tint of the body. Grey, so the emissive map keeps the colour and the face. Never above <see cref="MaxGlowStrength"/>.</summary>
        public static (float R, float G, float B) BodyEmissive(float strength)
        {
            float v = float.IsNaN(strength) ? DefaultGlowStrength : Math.Max(0f, Math.Min(MaxGlowStrength, strength));
            return (v, v, v);
        }

        /// <summary>
        /// Emissive face mask for a texture of w by h texels: 1 on the body, 0 on the face and within
        /// <paramref name="margin"/> texels of it, so far mip levels keep the face dark. U wraps, V clamps.
        /// </summary>
        public static float[] EmissiveFaceMask(float[] coverage, int w, int h, int margin)
        {
            var mask = new float[w * h];
            for (int i = 0; i < mask.Length; i++) mask[i] = 1f;
            margin = Math.Max(0, margin);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (coverage[y * w + x] <= 0.01f) continue;
                    for (int dy = -margin; dy <= margin; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h) continue;
                        for (int dx = -margin; dx <= margin; dx++)
                            mask[yy * w + ((x + dx) % w + w) % w] = 0f;
                    }
                }
            return mask;
        }
    }
}
