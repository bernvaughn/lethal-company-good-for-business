using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BatteryChargeTests
    {
        [Theory]
        [InlineData(100f, 1f)]
        [InlineData(250f, 2.5f)]
        [InlineData(150f, 1.5f)]
        public void Capacity_IsPercentOfOneItem(float pct, float expected) => Assert.Equal(expected, BatteryCharge.Capacity(pct), 3);

        [Fact]
        public void Transfer_FillsEmptyItemFromFullSlime()
        {
            var (slime, item, given) = BatteryCharge.Transfer(100f, 1f, 0f);
            Assert.Equal(0f, slime, 3);
            Assert.Equal(1f, item, 3);
            Assert.Equal(1f, given, 3);
        }

        [Fact]
        public void Transfer_BigSlimeKeepsTheRest()
        {
            var (slime, item, given) = BatteryCharge.Transfer(100f, 2.5f, 0.5f);
            Assert.Equal(1f, item, 3);
            Assert.Equal(0.5f, given, 3);
            Assert.Equal(80f, slime, 3); // 2.5 -> 2.0 item charges is 80 percent
        }

        [Fact]
        public void Transfer_SmallChargeGivesWhatItHas()
        {
            var (slime, item, given) = BatteryCharge.Transfer(20f, 1.5f, 0.1f);
            Assert.Equal(0f, slime, 3);
            Assert.Equal(0.4f, item, 3);
            Assert.Equal(0.3f, given, 3);
        }

        [Fact]
        public void Transfer_FullItemTakesNothing()
        {
            var (slime, item, given) = BatteryCharge.Transfer(60f, 1f, 1f);
            Assert.Equal(60f, slime);
            Assert.Equal(1f, item);
            Assert.Equal(0f, given);
        }

        [Fact]
        public void Transfer_ClampsBadInput()
        {
            var (slime, item, given) = BatteryCharge.Transfer(500f, 1f, -3f);
            Assert.Equal(0f, slime, 3);
            Assert.Equal(1f, item, 3);
            Assert.Equal(1f, given, 3);
            Assert.Equal(0f, BatteryCharge.Transfer(50f, 0f, 0f).Given);
        }

        [Fact]
        public void Recharge_RegainsPerDay()
        {
            Assert.Equal(50f, BatteryCharge.Recharge(0f, 1f, 0.5f), 3);
            Assert.Equal(100f, BatteryCharge.Recharge(90f, 1f, 0.5f), 3);
            Assert.Equal(20f, BatteryCharge.Recharge(20f, 0f, 0.5f), 3);
            Assert.Equal(20f, BatteryCharge.Recharge(20f, 1f, 0f), 3);
            Assert.Equal(100f, BatteryCharge.Recharge(0f, 10f, 1f), 3);
        }

        [Fact]
        public void Check_Verdicts()
        {
            var ok = BatteryCharge.Check(SlimeType.Battery, true, true, true, true, 0.2f, 50f);
            Assert.Equal(ChargeVerdict.Ok, ok);
            Assert.Equal(ChargeVerdict.NotBattery, BatteryCharge.Check(SlimeType.Medic, true, true, true, true, 0.2f, 50f));
            Assert.Equal(ChargeVerdict.NotGrown, BatteryCharge.Check(SlimeType.Battery, false, true, true, true, 0.2f, 50f));
            Assert.Equal(ChargeVerdict.NotGrown, BatteryCharge.Check(SlimeType.Battery, true, false, true, true, 0.2f, 50f));
            Assert.Equal(ChargeVerdict.NotBattery, BatteryCharge.Check(SlimeType.Battery, true, true, false, true, 0.2f, 50f));
            Assert.Equal(ChargeVerdict.NotBattery, BatteryCharge.Check(SlimeType.Battery, true, true, true, false, 0.2f, 50f));
            Assert.Equal(ChargeVerdict.ItemFull, BatteryCharge.Check(SlimeType.Battery, true, true, true, true, 1f, 50f));
            Assert.Equal(ChargeVerdict.SlimeEmpty, BatteryCharge.Check(SlimeType.Battery, true, true, true, true, 0.2f, 0f));
        }

        [Fact]
        public void Tips()
        {
            Assert.Equal("Charge: [E]", BatteryCharge.TipFor(ChargeVerdict.Ok));
            Assert.Equal("Item is full", BatteryCharge.TipFor(ChargeVerdict.ItemFull));
            Assert.Equal("Slime is out of charge", BatteryCharge.TipFor(ChargeVerdict.SlimeEmpty));
        }

        [Fact]
        public void Sanitize_MissingOrBadIsFull()
        {
            Assert.Equal(100f, BatteryCharge.Sanitize(null));
            Assert.Equal(100f, BatteryCharge.Sanitize(float.NaN));
            Assert.Equal(0f, BatteryCharge.Sanitize(-1f));
            Assert.Equal(40f, BatteryCharge.Sanitize(40f));
        }

        [Fact]
        public void Glow_DimsWithCharge()
        {
            Assert.Equal(1f, BatteryCharge.Glow(100f), 3);
            Assert.True(BatteryCharge.Glow(10f) < BatteryCharge.Glow(60f));
            Assert.True(BatteryCharge.Glow(0f) > 0f);
        }

        [Fact]
        public void BodyEmissive_DefaultStrength_EmptyAndFull()
        {
            Assert.Equal(0.075f, BatteryCharge.BodyEmissive(0f, BatteryCharge.DefaultGlowStrength).R, 3);
            var full = BatteryCharge.BodyEmissive(100f, BatteryCharge.DefaultGlowStrength);
            Assert.Equal(0.5f, full.R, 3);
            Assert.Equal(full.R, full.G, 5);
            Assert.Equal(full.R, full.B, 5);
        }

        [Fact]
        public void BodyEmissive_FullIsMuchBrighterThanEmpty()
            => Assert.True(BatteryCharge.BodyEmissive(100f, 0.5f).G / BatteryCharge.BodyEmissive(0f, 0.5f).G >= 5f);

        [Fact]
        public void BodyEmissive_ScalesLinearlyAndIsSafe()
        {
            Assert.Equal(2f * BatteryCharge.BodyEmissive(100f, 0.5f).R, BatteryCharge.BodyEmissive(100f, 1f).R, 4);
            Assert.Equal(0f, BatteryCharge.BodyEmissive(100f, 0f).R, 5);
            Assert.Equal(0f, BatteryCharge.BodyEmissive(100f, -3f).R, 5);
            Assert.Equal(0.5f, BatteryCharge.BodyEmissive(100f, float.NaN).R, 4);
            Assert.Equal(4f, BatteryCharge.BodyEmissive(100f, 99f).R, 4);
        }

        [Fact]
        public void CoreEmissive_FullBrighterThanEmptyAndBelowOldValue()
        {
            var full = BatteryCharge.CoreEmissive(100f, 0.5f);
            var empty = BatteryCharge.CoreEmissive(0f, 0.5f);
            Assert.True(full.G > empty.G * 10f);
            Assert.Equal(1.25f, full.G, 3);
            Assert.True(full.R < 4f && full.G < 5f && full.B < 0.8f);
        }

        [Fact]
        public void EmissiveFaceMask_FaceAndMarginAreDark_FarIsLit_AndWrapsInU()
        {
            const int w = 16, h = 8;
            var cov = new float[w * h];
            cov[4 * w + 0] = 1f; // face texel at U = 0
            var mask = BatteryCharge.EmissiveFaceMask(cov, w, h, 2);
            Assert.Equal(0f, mask[4 * w + 0]);
            Assert.Equal(0f, mask[4 * w + 2]);
            Assert.Equal(0f, mask[4 * w + (w - 2)]); // wraps over U
            Assert.Equal(0f, mask[2 * w + 0]);
            Assert.Equal(1f, mask[4 * w + 5]);
            Assert.Equal(1f, mask[7 * w + 0]);
        }
    }
}
