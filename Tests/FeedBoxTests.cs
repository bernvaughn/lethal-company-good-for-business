using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FeedBoxTests
    {
        public static float[] Scales()
            => SizeStages.ParseScales(SizeStages.DefaultScales).Concat(new[] { 2f, 12f, 1.8f }).ToArray();

        private static float HalfHeight(float scale) => FeedBox.Size.y / 2f * scale;

        private static float Dist(float scale, float ex, float ey)
            => InteractReach.BoxDistance(ex, ey - FeedBox.CenterY(scale), 0f, FeedBox.HalfWidth(scale), HalfHeight(scale), FeedBox.HalfWidth(scale));

        [Fact] public void Box_EnclosesDome_AtEveryScale()
        {
            foreach (var s in Scales())
            {
                float r = FeedBox.BodyRadius(s);
                Assert.True(FeedBox.HalfWidth(s) >= r - 1e-4f, "width " + s);
                Assert.True(FeedBox.HalfWidth(s) <= r + 0.02f * s, "pad " + s);
                Assert.True(FeedBox.CenterY(s) - HalfHeight(s) <= 1e-4f, "bottom " + s);
                Assert.True(FeedBox.CenterY(s) + HalfHeight(s) >= FeedBox.BodyHeight(s) - 1e-4f, "top " + s);
            }
        }

        [Fact] public void EyeBesideSurface_InReach()
        {
            foreach (var s in Scales())
                Assert.True(Dist(s, FeedBox.BodyRadius(s) + 2.5f, 1.6f) <= 3f, "side " + s);
        }

        [Fact] public void EyeAboveTop_InReach()
        {
            foreach (var s in Scales())
                Assert.True(Dist(s, 0f, FeedBox.BodyHeight(s) + 2.9f) <= 3f, "top " + s);
        }

        [Fact] public void OldBox_MissedAtScale9()
        {
            float k = 9f;
            float d = InteractReach.BoxDistance(FeedBox.BodyRadius(k) + 2.9f, 1.6f - 0.1f, 0f, 0.16f * k, 0.14f * k, 0.16f * k);
            Assert.True(d > 3f); // the vanilla prompt ray is 3 m long; the host slack does not help it
        }
    }
}
