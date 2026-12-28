using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ScoutMoteCloudTests
    {
        [Fact]
        public void Count_IsTwelveAtFirstTooBigAndEighteenAbove()
        {
            Assert.Equal(12, ScoutMoteCloud.Count(2, 2));
            Assert.Equal(18, ScoutMoteCloud.Count(3, 2));
        }

        [Fact]
        public void NoMoteIsInsideTheBody()
        {
            foreach (float r in new[] { 0.4f, 1f, 2.5f, 6f })
                foreach (int count in new[] { 12, 18 })
                    for (int t = 0; t < 200; t++)
                        for (int i = 0; i < count; i++)
                        {
                            var (x, y, z) = ScoutMoteCloud.Offset(i, count, t * 0.37f, r);
                            Assert.True(System.Math.Sqrt(x * x + y * y + z * z) > r);
                        }
        }

        [Fact]
        public void OffsetScalesWithRadius()
        {
            var a = ScoutMoteCloud.Offset(5, 12, 3.3f, 1f);
            var b = ScoutMoteCloud.Offset(5, 12, 3.3f, 2f);
            Assert.Equal(a.x * 2f, b.x, 4);
            Assert.Equal(a.y * 2f, b.y, 4);
            Assert.Equal(a.z * 2f, b.z, 4);
        }

        [Fact]
        public void OffsetIsDeterministic()
            => Assert.Equal(ScoutMoteCloud.Offset(7, 18, 9.1f, 1.5f), ScoutMoteCloud.Offset(7, 18, 9.1f, 1.5f));

        [Fact]
        public void FadeOutTakesAboutOneSecond()
        {
            float a = 1f;
            for (int i = 0; i < 54; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, 0f);
            Assert.True(a > 0f);
            for (int i = 0; i < 6; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, 0f);
            Assert.Equal(0f, a, 3);
        }

        [Fact]
        public void FadeInReachesOne()
        {
            float a = 0f;
            for (int i = 0; i < 70; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, 1f);
            Assert.Equal(1f, a);
        }

        [Fact]
        public void Target_IsFaintWithoutTrailAndFullWith()
        {
            Assert.Equal(0f, ScoutMoteCloud.Target(false, true));
            Assert.Equal(0.4f, ScoutMoteCloud.Target(true, false));
            Assert.Equal(1f, ScoutMoteCloud.Target(true, true));
        }

        [Fact]
        public void Step_MovesToFaintTargetFromBothSidesWithoutOvershoot()
        {
            float a = 0f;
            for (int i = 0; i < 70; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, 0.4f);
            Assert.Equal(0.4f, a);
            a = 1f;
            for (int i = 0; i < 70; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, 0.4f);
            Assert.Equal(0.4f, a);
        }

        [Fact]
        public void Shown_ScalesCountAndClamps()
        {
            Assert.Equal(5, ScoutMoteCloud.Shown(12, 0.4f));
            Assert.Equal(8, ScoutMoteCloud.Shown(18, 0.4f));
            Assert.Equal(12, ScoutMoteCloud.Shown(12, 1f));
            Assert.Equal(0, ScoutMoteCloud.Shown(12, 0f));
        }

        [Fact]
        public void MoteScale_IsFullAtFaintAndShrinksBelow()
        {
            Assert.Equal(1f, ScoutMoteCloud.MoteScale(0.4f));
            Assert.Equal(1f, ScoutMoteCloud.MoteScale(1f));
            Assert.Equal(0.5f, ScoutMoteCloud.MoteScale(0.2f), 3);
            Assert.Equal(0f, ScoutMoteCloud.MoteScale(0f));
        }
    }
}
