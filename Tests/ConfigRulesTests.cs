using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ConfigRulesTests
    {
        [Theory]
        [InlineData(-5, 0, 10, 0)]
        [InlineData(50, 0, 10, 10)]
        [InlineData(7, 0, 10, 7)]
        public void ClampInt(int v, int min, int max, int expected) => Assert.Equal(expected, ConfigRules.Clamp(v, min, max));

        [Theory]
        [InlineData(-1f, 0f, 1f, 0f)]
        [InlineData(2f, 0f, 1f, 1f)]
        [InlineData(0.4f, 0f, 1f, 0.4f)]
        public void ClampFloat(float v, float min, float max, float expected) => Assert.Equal(expected, ConfigRules.Clamp(v, min, max));

        [Fact] public void NaN_GivesMin() => Assert.Equal(0.1f, ConfigRules.Clamp(float.NaN, 0.1f, 5f));
    }
}
