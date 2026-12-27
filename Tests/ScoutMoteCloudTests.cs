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
            for (int i = 0; i < 54; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, false);
            Assert.True(a > 0f);
            for (int i = 0; i < 6; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, false);
            Assert.Equal(0f, a, 3);
        }

        [Fact]
        public void FadeInReachesOne()
        {
            float a = 0f;
            for (int i = 0; i < 70; i++) a = ScoutMoteCloud.Step(a, 1f / 60f, true);
            Assert.Equal(1f, a);
        }
    }
}
