using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrowthTests
    {
        [Fact] public void HalfOfCost_GivesHalf() => Assert.Equal(0.5f, Growth.AddScrap(0f, 150, 300));
        [Fact] public void Overfeed_ClampsToOne() => Assert.Equal(1f, Growth.AddScrap(0.9f, 1000, 300));
        [Theory]
        [InlineData(0)]
        [InlineData(-50)]
        public void NonPositiveScrap_ChangesNothing(int scrap) => Assert.Equal(0.25f, Growth.AddScrap(0.25f, scrap, 300));
        [Fact] public void ZeroCost_DoesNotDivideByZero() => Assert.Equal(1f, Growth.AddScrap(0f, 5, 0));
        [Fact] public void NaNProgress_TreatedAsZero() => Assert.Equal(0.5f, Growth.AddScrap(float.NaN, 150, 300));
        [Fact] public void IsGrown_AtOne() { Assert.True(Growth.IsGrown(1f)); Assert.False(Growth.IsGrown(0.99f)); }
    }
}
