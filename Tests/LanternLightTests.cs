using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LanternLightTests
    {
        private static (float I, float R) Light(float fill, float size = 1f) => LanternLight.For(fill, size, 30f, 400f, 2f, 12f);

        [Fact] public void Baby_IsDim() { var l = Light(0f); Assert.Equal(30f, l.I); Assert.Equal(2f, l.R); }
        [Fact] public void Grown_IsBright() { var l = Light(1f); Assert.Equal(400f, l.I); Assert.Equal(12f, l.R); }
        [Fact] public void GrownMultiplier_ScalesGrownLightAndRange()
        {
            var l = LanternLight.For(1f, 1f, 30f, 400f, 2f, 12f, 1.4f);
            Assert.Equal(560f, l.Intensity, 2); Assert.Equal(16.8f, l.Range, 2);
        }
        [Fact] public void GrownMultiplier_LeavesBabyAlone() => Assert.Equal(Light(0f), LanternLight.For(0f, 1f, 30f, 400f, 2f, 12f, 3f));
        [Fact] public void RisesWithFill() { Assert.True(Light(0.5f).I > Light(0.2f).I); Assert.True(Light(0.5f).R > Light(0.2f).R); }
        [Fact] public void RisesWithPersonalSize() { Assert.True(Light(1f, 1.2f).I > Light(1f, 0.8f).I); }
        [Fact] public void FillIsClamped() { Assert.Equal(Light(1f), Light(5f)); Assert.Equal(Light(0f), Light(-3f)); Assert.Equal(Light(0f), Light(float.NaN)); }
        [Fact] public void NeverNegative()
        {
            var l = LanternLight.For(1f, 1f, -5f, -10f, -1f, -2f);
            Assert.Equal(0f, l.Intensity); Assert.Equal(0f, l.Range);
        }
    }
}
