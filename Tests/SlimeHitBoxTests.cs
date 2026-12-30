using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The hit box follows the visible body, so a swing that reaches the surface hits.</summary>
    public class SlimeHitBoxTests
    {
        [Fact]
        public void HitBoxEnclosesBodyWithinTenPercent()
        {
            foreach (var stage in SizeStages.Effective(SizeStages.ParseScales(SizeStages.DefaultScales), 3))
            {
                foreach (var personal in new[] { 0.85f, 1f, 1.15f })
                {
                    float k = stage * personal;
                    var (sx, sy, sz) = FeedBox.HitBoxSize(k);
                    Assert.True(sx / 2f >= FeedBox.BodyRadius(k));
                    Assert.True(sz / 2f >= FeedBox.BodyRadius(k));
                    Assert.True(sy >= FeedBox.BodyHeight(k));
                    Assert.True(sx / 2f <= FeedBox.BodyRadius(k) * 1.1f);
                    Assert.True(sy <= FeedBox.BodyHeight(k) * 1.1f);
                }
            }
        }
    }
}
