using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HopLengthTests
    {
        public static readonly float[] Scales = { 1f, 2f, 3f, 4.5f, 6f };

        [Theory]
        [InlineData(0.5f)]
        [InlineData(1f)]
        [InlineData(2f)]
        [InlineData(4f)]
        public void RangeScalesWithSizeAndMultiplier(float m)
        {
            foreach (var s in Scales)
            {
                var (min, max) = HopLength.Range(s, m);
                Assert.Equal(0.5f * s * m, min, 3);
                Assert.Equal(0.9f * s * m, max, 3);
            }
        }

        [Fact]
        public void DefaultDoublesEveryHop()
        {
            foreach (var s in Scales)
            {
                var plain = HopLength.Range(s, 1f);
                var def = HopLength.Range(s, ConfigRules.HopLengthMultiplierDefault);
                Assert.Equal(plain.max * 2f, def.max, 3);
            }
        }

        [Fact]
        public void MultiplierIsClamped()
        {
            Assert.Equal(HopLength.Range(2f, 4f), HopLength.Range(2f, 99f));
            Assert.Equal(HopLength.Range(2f, 0.5f), HopLength.Range(2f, 0f));
        }

        [Fact]
        public void LongerHopsBounceHigherAndStayAirborneLonger()
        {
            foreach (var s in Scales)
            {
                var a1 = HopLength.Arc(s, 1f);
                var a2 = HopLength.Arc(s, 2f);
                Assert.Equal(0.25f * s, a1.peak, 3);
                Assert.Equal(0.45f * (float)Math.Sqrt(s), a1.duration, 3);
                Assert.True(a2.peak > a1.peak * 1.5f);
                Assert.True(a2.duration > a1.duration);
                Assert.True(a2.peak / a1.peak > a2.duration / a1.duration); // a bounce, not a slide
            }
        }

        [Fact]
        public void NearGoalCapsTheLength()
        {
            var far = HopLength.CandidateRange(1f, 1.8f, 10f);
            Assert.Equal((1f, 1.8f), far);
            var near = HopLength.CandidateRange(3f, 5.4f, 2f);
            Assert.Equal(2f, near.max, 3);
            Assert.True(near.min <= 1.6f + 1e-3f);
        }

        [Fact]
        public void SmallRoomShortensTheHop()
        {
            var range = HopLength.Range(3f, 2f); // 3 to 5.4 m
            // Only spots within 2 m of the start are clear.
            bool Ok((float x, float z) p) => Math.Sqrt(p.x * p.x + p.z * p.z) <= 2f;
            Assert.True(HopLength.Pick((0f, 0f), 0f, range, 2f, new Random(1), Ok, out var spot, out float k));
            Assert.True(k < 2f);
            Assert.True(Math.Sqrt(spot.x * spot.x + spot.z * spot.z) <= 2f);
        }

        [Fact]
        public void FullRoomKeepsTheFullLength()
        {
            var range = HopLength.Range(3f, 2f);
            Assert.True(HopLength.Pick((0f, 0f), 0f, range, 2f, new Random(1), _ => true, out _, out float k));
            Assert.Equal(2f, k, 3);
        }

        [Fact]
        public void NoRoomRefusesAfterAllTiers()
        {
            int calls = 0;
            bool refused = !HopLength.Pick((0f, 0f), 0f, HopLength.Range(2f, 2f), 2f, new Random(1), _ => { calls++; return false; }, out _, out _);
            Assert.True(refused);
            Assert.Equal(HopTargets.CandidateCount + 2 * HopLength.ShortCandidateCount, calls);
        }

        [Fact]
        public void TravelSpeedIsAtLeastDoubleBuild6473572()
        {
            foreach (var s in new[] { 2f, 3f, 4.5f, 6f })
            {
                float old = HopLength.TravelSpeed(s, 1f, HopSchedule.PauseBetweenHops);
                float now = HopLength.TravelSpeed(s, ConfigRules.HopLengthMultiplierDefault,
                    HopSchedule.PauseBetweenHops * ConfigRules.TravelPauseMultiplierDefault);
                Assert.True(now >= 2f * old, $"scale {s}: {old:0.00} -> {now:0.00} m/s");
            }
        }

        [Fact]
        public void IdlePauseIsUnchanged()
        {
            Assert.Equal(0.3f, HopSchedule.PauseBetweenHops);
            Assert.Equal(1f, TravelPace.PauseScale(false, 0.4f));
            Assert.Equal(0.4f, TravelPace.PauseScale(true, 0.4f), 3);
            Assert.Equal(0.1f, TravelPace.PauseScale(true, 0f), 3);
        }

        [Fact]
        public void TravelPlanPausesLessWhenTravelling()
        {
            foreach (var (scale, expect) in new[] { (1f, 0.3f), (0.4f, 0.12f) })
            {
                var plan = new TravelPlan { PauseScale = scale };
                plan.SetGoal((10f, 0f), false);
                plan.HopStarted();
                plan.HopLanded((0f, 0f), 5f);
                Assert.Equal(TravelEvent.None, plan.Tick(expect - 0.02f));
                Assert.Equal(TravelEvent.NeedHop, plan.Tick(0.03f));
            }
        }

        [Fact]
        public void LongHopStopsAtASharpTurn()
        {
            var corners = new[] { (1.5f, 0f, 0f), (1.5f, 0f, 5f) };
            Assert.True(SlimeTravel.NextHopPoint3((0f, 0f, 0f), corners, 7.2f, out var p));
            Assert.Equal(1.5f, p.x, 2);
            Assert.Equal(0f, p.z, 2);
        }

        [Fact]
        public void LegStepLimitNeverCrossesADeck()
        {
            Assert.True(HopLanding.LegStepLimit(7.2f) < 5f);
        }

        [Fact]
        public void ConfigRangesAreSet()
        {
            Assert.Equal(0.5f, ConfigRules.HopLengthMultiplierMin);
            Assert.Equal(4f, ConfigRules.HopLengthMultiplierMax);
            Assert.Equal(2f, ConfigRules.HopLengthMultiplierDefault);
            Assert.Equal(0.4f, ConfigRules.TravelPauseMultiplierDefault);
        }
    }
}
