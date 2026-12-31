using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GlowCoreTests
    {
        [Fact] public void ThinKeepsWidth() => Assert.Equal(0.1f, GlowCore.Width(0.1f));
        [Fact] public void WideUsesShare() => Assert.Equal(0.6f * 0.35f, GlowCore.Width(0.6f), 5);
        [Fact] public void ZeroWidthIsZero() => Assert.Equal(0f, GlowCore.Width(0f));
        [Fact] public void LevelHasFloor() => Assert.Equal(GlowCore.MinLevel, GlowCore.Level(0.2f));
        [Fact] public void HighLevelPasses() => Assert.Equal(4f, GlowCore.Level(4f));
    }
}
