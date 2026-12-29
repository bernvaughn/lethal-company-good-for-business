using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class InteractReachTests
    {
        // Feed box: encloses the body dome (see FeedBox), scaled by the body scale.
        private static float HalfHeight(float scale) => FeedBox.Size.y / 2f * scale;

        private static float Dist(float scale, float ex, float ey, float ez)
            => InteractReach.BoxDistance(ex, ey - FeedBox.CenterY(scale), ez, FeedBox.HalfWidth(scale), HalfHeight(scale), FeedBox.HalfWidth(scale));

        [Fact] public void Inside_IsZero() => Assert.Equal(0f, InteractReach.BoxDistance(0.1f, 0.1f, 0f, 1f, 1f, 1f));
        [Fact] public void Face_Distance() => Assert.Equal(2f, InteractReach.BoxDistance(3f, 0f, 0f, 1f, 1f, 1f), 3);
        [Fact] public void Corner_Distance() => Assert.Equal(1.732f, InteractReach.BoxDistance(2f, 2f, 2f, 1f, 1f, 1f), 3);

        [Fact] public void SmallSlime_NearInFarOut()
        {
            Assert.True(InteractReach.InReach(Dist(2f, 2.5f, 1.6f, 0f), 3f));
            Assert.False(InteractReach.InReach(Dist(2f, 10f, 1.6f, 0f), 3f));
        }

        [Fact] public void LargestStage_OnTop_InReach()
        {
            // Scale 18: top at 5.35 m. Eye 1.6 m above the top.
            Assert.True(InteractReach.InReach(Dist(18f, 0f, FeedBox.BodyHeight(18f) + 1.6f, 0f), 3f));
        }

        [Fact] public void LargestStage_BesideAtFloor_InReach()
        {
            float d = Dist(18f, FeedBox.HalfWidth(18f) + 2f, 1.6f, 0f);
            Assert.True(d <= 2.01f);
            Assert.True(InteractReach.InReach(d, 3f));
            Assert.True(new System.Numerics.Vector2(4.88f, 0f).Length() > 4f);
        }

        [Fact] public void LargestStage_FarOff_OutOfReach()
            => Assert.False(InteractReach.InReach(Dist(18f, FeedBox.HalfWidth(18f) + 6f, 1.6f, 0f), 3f));

        [Fact] public void Limit_FallsBack()
        {
            Assert.Equal(4.5f, InteractReach.Limit(0f));
            Assert.Equal(4.5f, InteractReach.Limit(-2f));
            Assert.Equal(5.5f, InteractReach.Limit(4f));
        }

        [Fact] public void RefusalText_HasReasonAndDistance()
        {
            var t = InteractReach.RefusalText("Feed", "out of reach", 6.2f, 4.5f);
            Assert.Contains("Feed refused: out of reach", t);
            Assert.Contains("6.2 m", t);
            Assert.Contains("n/a", InteractReach.RefusalText("Feed", "x", -1f, 0f));
        }
    }
}
