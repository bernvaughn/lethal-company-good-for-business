using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BodyPoseTests
    {
        private static readonly (float, float, float) Door = (0.5f, 1.4f, 1.1f);

        private static bool IsNeutral(BodyPoseResult r) => r.X == 1f && r.Y == 1f && r.Z == 1f && r.Lift == 1f && r.PosXZ == 1f;

        private static float Stretch(float t) => 1f + 0.2f * (float)Math.Sin(t * 6f);

        private static BodyPoseResult At(BodyEffect e, float t, bool on)
            => BodyPose.Resolve(on ? e : BodyEffect.None, true, Stretch(t), Door);

        public static readonly object[][] Effects = Enum.GetValues(typeof(BodyEffect)).Cast<BodyEffect>().Select(e => new object[] { e }).ToArray();

        [Theory, MemberData(nameof(Effects))]
        public void EveryEffectIsNeutralOnceOffAndAfterACut(BodyEffect e)
        {
            // Sample at start, mid and end with the effect on. Then cut it short at each point.
            foreach (float t in new[] { 0f, 0.5f, 1f })
            {
                var on = At(e, t, true);
                Assert.True(on.X > 0f && on.Y > 0f && on.Z > 0f);
                var cut = At(e, t, false);
                Assert.True(IsNeutral(cut), $"{e} at {t}: not neutral after the cut");
            }
        }

        [Theory, MemberData(nameof(Effects))]
        public void TheBuiltBodyScaleReturnsAfterTheEffect(BodyEffect e)
        {
            var built = (x: 1.3f, y: 0.9f, z: 1.3f);
            // The body is always rebuilt from the built scale, so an effect leaves no trace.
            var during = BodyPose.Scale(built, At(e, 0.5f, true));
            var after = BodyPose.Scale(built, At(e, 0.5f, false));
            Assert.Equal(built, after);
            if (e != BodyEffect.None && e != BodyEffect.Held) Assert.NotEqual(built, during);
        }

        [Theory, MemberData(nameof(Effects))]
        public void NoSquishSettingKeepsEveryEffectNeutral(BodyEffect e)
            => Assert.True(IsNeutral(BodyPose.Resolve(e, false, 1.4f, Door)));

        [Fact]
        public void DoorFadeEndsNeutralAtOne()
        {
            var p = BodyPose.Resolve(BodyEffect.DoorSqueeze, true, 1f, Door);
            Assert.Equal(p.X, BodyPose.WithFade(p, 1f).X);
            var gone = BodyPose.WithFade(p, 0f);
            Assert.Equal(0f, gone.Y);
            Assert.True(IsNeutral(BodyPose.WithFade(BodyPoseResult.Neutral, 1f)));
        }

        [Theory]
        [InlineData(2f)] [InlineData(3f)] [InlineData(4.5f)] [InlineData(6f)]
        public void PivotScaleIsTheDrawScaleWhenNotDying(float entry)
        {
            float draw = SlimeBody.DrawScale(entry, 1.1f);
            Assert.Equal(draw, BodyPose.PivotScale(draw, 1f, false, 0.3f), 5);
            Assert.Equal(draw * 0.3f, BodyPose.PivotScale(draw, 1f, true, 0.3f), 5);
            Assert.Equal(draw * 0.5f, BodyPose.PivotScale(draw, 0.5f, false, 0.3f), 5);
        }

        [Fact]
        public void BounceSquashStartsLowAndEndsAtOne()
        {
            Assert.True(SlimeSquash.Bounce(SlimeSquash.BounceSeconds * 0.1f, 1f) < 1f);
            Assert.Equal(1f, SlimeSquash.Bounce(SlimeSquash.BounceSeconds, 1f));
            Assert.Equal(1f, SlimeSquash.Bounce(-1f, 1f));
            Assert.Equal(1f, SlimeSquash.Bounce(0.3f, 0f));
        }

        [Fact]
        public void BounceEffectResolvesAndIsNeutralWithoutSquish()
        {
            Assert.False(IsNeutral(BodyPose.Resolve(BodyEffect.Bounce, true, 0.7f, Door)));
            Assert.True(IsNeutral(BodyPose.Resolve(BodyEffect.Bounce, false, 0.7f, Door)));
        }
    }
}
