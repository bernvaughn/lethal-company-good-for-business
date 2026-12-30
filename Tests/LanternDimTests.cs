using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LanternDimTests
    {
        [Theory]
        [InlineData(1f)]
        [InlineData(0.5f)]
        [InlineData(0f)]
        public void FaceEmissive_KeepsEyeHueAtTenPercentOfCoveredBodyGlow(float coverage)
        {
            var eye = SlimeFace.EyeBase(Core.SlimeType.Lantern, SlimeEmotion.Happy, false);
            var glow = LanternDim.FaceEmissive(eye, 0.9f, coverage);
            Assert.Equal(0.09f * coverage, SlimeFace.Value(glow), 5);
            if (coverage == 0f) return;
            SlimeFace.ToHsv(eye, out float hue, out _, out _);
            SlimeFace.ToHsv(glow, out float glowHue, out _, out _);
            Assert.Equal(hue, glowHue, 3);
        }

        // 18 hours from 6:00. Hour h is (h - 6) / 18.
        private static float At(float hour) => (hour - 6f) / 18f;
        private static float Dark(float hour, SkyWeather w = SkyWeather.Clear, bool clock = true) => LanternDim.Darkness(At(hour), 18, clock, w);

        [Theory]
        [InlineData(12f)]
        [InlineData(23f)]
        public void Facility_IsAlwaysFull(float hour)
            => Assert.Equal(1f, LanternDim.Factor(LightPlace.Facility, Dark(hour), 0.1f, 0.1f));

        [Theory]
        [InlineData(12f)]
        [InlineData(22f)]
        public void ShipAndOrbit_UseShipFactor(float hour)
        {
            Assert.Equal(0.1f, LanternDim.Factor(LightPlace.Ship, Dark(hour), 0.1f, 0.3f), 3);
            Assert.Equal(0.1f, LanternDim.Factor(LightPlace.Orbit, Dark(hour), 0.1f, 0.3f), 3);
        }

        [Fact]
        public void Outside_DayNightAndDusk()
        {
            Assert.Equal(0.2f, LanternDim.Factor(LightPlace.Outside, Dark(12f), 0.1f, 0.2f), 3);
            Assert.Equal(1f, LanternDim.Factor(LightPlace.Outside, Dark(22f), 0.1f, 0.2f), 3);
            float dusk = LanternDim.Factor(LightPlace.Outside, Dark(18.5f), 0.1f, 0.2f);
            Assert.InRange(dusk, 0.21f, 0.99f);
            Assert.True(LanternDim.Factor(LightPlace.Outside, Dark(19f), 0.1f, 0.2f) > dusk);
        }

        [Fact]
        public void Darkness_WeatherAndClock()
        {
            Assert.Equal(1f, Dark(12f, SkyWeather.Eclipsed), 3);
            Assert.Equal(0.5f, Dark(12f, SkyWeather.Stormy), 3);
            Assert.Equal(0f, Dark(23f, SkyWeather.Clear, false), 3);
            Assert.InRange(LanternDim.Darkness(float.NaN, 18, true, SkyWeather.Clear), 0f, 1f);
            Assert.InRange(LanternDim.Darkness(0.5f, 0, true, SkyWeather.Clear), 0f, 1f);
        }

        [Fact]
        public void OutdoorFactor_RisesWithDarkness()
        {
            Assert.Equal(0.1f, LanternDim.OutdoorFactor(0f, 0.1f), 3);
            Assert.Equal(1f, LanternDim.OutdoorFactor(1f, 0.1f), 3);
            Assert.Equal(1f, LanternDim.OutdoorFactor(float.NaN, float.NaN), 3);
        }

        [Fact]
        public void Fade_FullSwingTakesAboutOnePointFiveSeconds()
        {
            float v = 0.1f;
            float t = 0f;
            while (v < 1f && t < 5f) { v = LanternDim.Fade(v, 1f, 0.1f); t += 0.1f; }
            Assert.Equal(1f, v, 3);
            Assert.InRange(t, 1.3f, 1.6f);
            Assert.Equal(0.5f, LanternDim.Fade(0.5f, 1f, 0f), 3);
            Assert.Equal(1f, LanternDim.Fade(0.99f, 1f, 10f), 3);
            Assert.Equal(0.1f, LanternDim.Fade(0.2f, 0.1f, 10f), 3);
        }

        [Fact]
        public void Quantise_RoundsToHundredths()
        {
            Assert.Equal(0.12f, LanternDim.Quantise(0.1234f), 4);
            Assert.Equal(1f, LanternDim.Quantise(5f), 4);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(0.5f)]
        [InlineData(1f)]
        [InlineData(4f)]
        [InlineData(1000f)]
        public void BodyEmissive_NeverExceedsOneAndStaysGrey(float strength)
        {
            var (r, g, b) = LanternDim.BodyEmissive(strength);
            Assert.InRange(r, 0f, LanternDim.MaxGlowStrength);
            Assert.Equal(r, g);
            Assert.Equal(r, b);
            // The amber body colour times the glow keeps blue below red, so it never goes white.
            Assert.True(0.45f * b < 0.95f * r || r == 0f);
        }

        [Fact]
        public void BodyEmissive_ZeroIsOffAndNaNIsDefault()
        {
            Assert.Equal(0f, LanternDim.BodyEmissive(0f).R);
            Assert.Equal(LanternDim.DefaultGlowStrength, LanternDim.BodyEmissive(float.NaN).R);
        }

        [Fact]
        public void EmissiveFaceMask_FaceAndMarginAreDark_FarIsLit_AndWrapsInU()
        {
            const int w = 16, h = 8;
            var cov = new float[w * h];
            cov[4 * w + 0] = 1f; // face texel at U = 0
            var mask = LanternDim.EmissiveFaceMask(cov, w, h, 2);
            Assert.Equal(0f, mask[4 * w + 0]);
            Assert.Equal(0f, mask[4 * w + 2]);
            Assert.Equal(0f, mask[4 * w + (w - 2)]); // wraps over U
            Assert.Equal(0f, mask[2 * w + 0]);
            Assert.Equal(1f, mask[4 * w + 5]);
            Assert.Equal(1f, mask[7 * w + 0]);
        }
    }
}
