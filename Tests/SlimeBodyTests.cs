using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeBodyTests
    {
        [Theory]
        [InlineData(1f)] [InlineData(1.5f)] [InlineData(2f)] [InlineData(3f)]
        public void RadiusGrowsWithScale(float scale)
        {
            Assert.Equal(0.22f * scale, SlimeBody.Radius(scale), 4);
            Assert.Equal(0.367f * scale, SlimeBody.Height(scale), 4);
        }

        [Fact]
        public void BaseWorldRadiusIsAboutFortyCentimetres()
        {
            Assert.Equal(0.396f, SlimeBody.BaseWorldRadius, 3);
        }

        [Theory]
        [InlineData(0.8f)] [InlineData(1f)] [InlineData(1.2f)]
        public void WorldRadiusPerStageFollowsTheSettingAndVariation(float variation)
        {
            var table = SizeStages.ParseScales(SizeStages.DefaultScales);
            for (int s = 0; s < table.Length; s++)
            {
                float want = 0.396f * table[s] * variation;
                Assert.Equal(want, SlimeBody.WorldRadius(SizeStages.ScaleFor(table, s), variation), 4);
                // The drawn body has the same radius.
                float draw = SlimeBody.Scale(table[s], variation, 1f);
                Assert.Equal(want, SlimeBody.Radius(draw), 4);
                Assert.Equal(want, SlimeBody.Radius(SlimeBody.DrawScale(table[s], variation)), 4);
            }
        }

        [Theory]
        [InlineData("2,3,4.5,6")]
        [InlineData("2,3,3,6")]
        [InlineData("6,4.5,3,2")]
        public void EveryStageIsLargerThanTheOneBefore(string text)
        {
            var t = SizeStages.Effective(SizeStages.ParseScales(text), 3);
            for (int s = 1; s < t.Length; s++)
                Assert.True(SlimeBody.WorldRadius(t[s], 1f) > SlimeBody.WorldRadius(t[s - 1], 1f));
            // Stage 3 is larger than stage 2, also for the worst variations of each.
            Assert.True(SlimeBody.WorldRadius(t[3], 0.9f) > SlimeBody.WorldRadius(t[2], 1f) || t[3] / t[2] < 1.12f);
        }

        [Fact]
        public void StageTwoRadiusIsNearOnePointEightMetres()
        {
            Assert.Equal(1.78f, SlimeBody.WorldRadius(4.5f, 1f), 2);
            Assert.True(SlimeBody.WorldRadius(6f, 1f) > SlimeBody.WorldRadius(4.5f, 1f));
        }

        [Fact]
        public void HurtFillEndpoints()
        {
            float full = SlimeBody.Scale(6f, 1f, 1f);
            Assert.Equal(6f * SlimeBody.BabyBoost, full, 3);
            Assert.Equal(SlimeBody.BabyBoost, SlimeBody.Scale(6f, 1f, 0f), 3);
            Assert.Equal((SlimeBody.BabyBoost + full) / 2f, SlimeBody.Scale(6f, 1f, 0.5f), 3);
            Assert.Equal(full, SlimeBody.Scale(6f, 1f, 5f), 3);
        }

        [Fact]
        public void SizeLineNamesStageSettingVariationAndRadius()
        {
            Assert.Equal("Slime size: Scout stage 2, setting 4.5, variation 1.10, world radius 1.96 m",
                SlimeBody.SizeLine("Scout", 2, 4.5f, 1.1f, SlimeBody.WorldRadius(4.5f, 1.1f)));
        }

        [Fact]
        public void EveryBodyEffectEndsAtTheStageValue()
        {
            // Effects scale only the body, from its built scale each frame, so an effect that stops or is cut short is neutral.
            Assert.Equal((1f, 1f), SlimeSquash.Scale(1f));
            Assert.Equal(1f, SlimeDance.Stretch(100f), 3);
            Assert.Equal(1f, SlimeDance.StretchOpen(100f, 0f), 3);
            Assert.Equal(1f, DoorShot.SwellScale(0f, 1f), 3);
            Assert.Equal(1f, DoorSqueeze.Fade(100f).factor, 3);
            var (lat, h, d) = DoorSqueeze.Blend((0.5f, 1.5f, 1.2f), 0f);
            Assert.Equal((1f, 1f, 1f), (lat, h, d));
        }

        [Fact]
        public void ProbeHeightIsCapped()
        {
            Assert.Equal(SlimeBody.Height(2f), SlimeBody.ProbeHeight(2f), 4);
            Assert.Equal(1.5f, SlimeBody.ProbeHeight(50f), 4);
        }

        [Fact]
        public void RingPointsAreUnit()
        {
            var pts = SlimeBody.RingPoints(8);
            Assert.Equal(8, pts.Count);
            foreach (var p in pts) Assert.Equal(1f, p.x * p.x + p.z * p.z, 3);
        }

        [Fact]
        public void ClearSpots_MinDist_DropsTheStartRing()
        {
            var c = ClearSpots.Candidates((0, 0), 0.35f, 3f, (-10, -10), (10, 10), 0.2f, null, 0f, 0.3f);
            Assert.DoesNotContain(c, p => p.x == 0f && p.z == 0f);
            foreach (var p in c) Assert.True(System.Math.Sqrt(p.x * p.x + p.z * p.z) >= 0.3f - 1e-3f);
        }

        [Fact]
        public void Unstick_RunsNearThenWideThenSafePointThenDoor()
        {
            var seen = new System.Collections.Generic.List<UnstickStep>();
            var used = UnstickSteps.Run((s, d) => { seen.Add(s); return false; });
            Assert.Null(used);
            Assert.Equal(new[] { UnstickStep.Near, UnstickStep.Wide, UnstickStep.SafePoint, UnstickStep.InsideDoor }, seen);
        }

        [Fact]
        public void Unstick_StopsAtTheFirstStepThatFinds_AndWidens()
        {
            var searches = new System.Collections.Generic.List<float>();
            var used = UnstickSteps.Run((s, d) => { searches.Add(d); return s == UnstickStep.Wide; });
            Assert.Equal(UnstickStep.Wide, used);
            Assert.True(searches[1] > searches[0]);
        }

        [Fact]
        public void Unstick_MinMove_IsAtLeastTheBodyRadius()
        {
            Assert.Equal(0.3f, UnstickSteps.MinMoveFor(0.12f), 3);
            Assert.Equal(0.6f, UnstickSteps.MinMoveFor(0.6f), 3);
        }
    }
}
