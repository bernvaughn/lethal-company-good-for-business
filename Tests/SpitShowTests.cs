using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SpitShowTests
    {
        [Theory]
        [InlineData(0f, 0.5f)]
        [InlineData(2f, 0.65f)]
        [InlineData(100f, 0.9f)]
        [InlineData(-3f, 0.5f)]
        public void DurationClamps(float d, float expected) => Assert.Equal(expected, SpitArc.Duration(d), 3);

        [Fact]
        public void ShortDance_EasesOutAtItsOwnLength()
        {
            const float len = TooBigAbility.LandingCheerSeconds;
            Assert.Equal(1f, SlimeDance.Stretch(0f, len), 4);
            Assert.Equal(1f, SlimeDance.Stretch(len, len), 4);
            Assert.Equal(0f, SlimeDance.WiggleDegrees(len, len), 4);
            bool moved = false;
            for (float t = 0.3f; t < len - 0.3f; t += 0.05f) moved |= Math.Abs(SlimeDance.Stretch(t, len) - 1f) > 0.01f;
            Assert.True(moved);
            Assert.True(Math.Abs(SlimeDance.Stretch(len + 1f)) > 0f); // default length unchanged
        }

        [Fact]
        public void PeakStaysInRange()
        {
            foreach (var d in new[] { 0f, 1f, 5f, 50f })
                foreach (var h in new[] { 0f, 1f, 8f })
                    Assert.InRange(SpitArc.Peak(d, h), 0.5f, 0.9f);
        }

        [Fact]
        public void BloopIsBoundedAndEndsAtZero()
        {
            var s = SpitBloop.Samples();
            Assert.NotEmpty(s);
            foreach (var v in s) Assert.InRange(v, -1f, 1f);
            Assert.Equal(0f, s[s.Length - 1]);
        }

        [Fact]
        public void NoRecipeSoundIsBoundedAndDiffersFromBloop()
        {
            var s = NoRecipeSound.Samples();
            Assert.Equal((int)(NoRecipeSound.SampleRate * NoRecipeSound.Seconds), s.Length);
            foreach (var v in s) Assert.InRange(v, -1f, 1f);
            Assert.Equal(0f, s[s.Length - 1]);
            Assert.NotEqual(SpitBloop.Samples().Length, s.Length);
        }

        [Fact]
        public void DanceRestsOutsideWindow()
        {
            foreach (var t in new[] { -1f, 0f, SlimeDance.Seconds, SlimeDance.Seconds + 2f })
            {
                Assert.Equal(1f, SlimeDance.Stretch(t), 4);
                Assert.Equal(0f, SlimeDance.WiggleDegrees(t), 4);
            }
        }

        [Fact]
        public void DanceMovesInTheMiddleAndStaysBounded()
        {
            bool moved = false;
            for (float t = 0f; t <= SlimeDance.Seconds; t += 0.01f)
            {
                float s = SlimeDance.Stretch(t);
                Assert.InRange(s, 1f - SlimeDance.StretchAmount - 1e-3f, 1f + SlimeDance.StretchAmount + 1e-3f);
                Assert.InRange(SlimeDance.WiggleDegrees(t), -SlimeDance.WiggleAmount - 1e-3f, SlimeDance.WiggleAmount + 1e-3f);
                if (System.Math.Abs(s - 1f) > 0.1f) moved = true;
            }
            Assert.True(moved);
        }

        [Theory]
        [InlineData(SlimeEmotion.Hurt, SlimeEmotion.Hurt)]
        [InlineData(SlimeEmotion.Scared, SlimeEmotion.Scared)]
        [InlineData(SlimeEmotion.Sad, SlimeEmotion.Happy)]
        [InlineData(SlimeEmotion.Excited, SlimeEmotion.Happy)]
        [InlineData(SlimeEmotion.Happy, SlimeEmotion.Happy)]
        public void ShownWhileDancing(SlimeEmotion cur, SlimeEmotion expected) => Assert.Equal(expected, SlimeEmotions.Shown(cur, true));

        [Fact]
        public void ShownWhenNotDancingIsUnchanged() => Assert.Equal(SlimeEmotion.Sad, SlimeEmotions.Shown(SlimeEmotion.Sad, false));
    }
}
