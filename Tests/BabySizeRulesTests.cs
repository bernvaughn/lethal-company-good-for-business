using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BabySizeRulesTests
    {
        [Fact]
        public void DefaultAndClamp()
        {
            Assert.Equal(0.67f, BabySizeRules.Default);
            Assert.Equal(0.3f, BabySizeRules.Sanitize(0.1f));
            Assert.Equal(1.5f, BabySizeRules.Sanitize(9f));
            Assert.Equal(BabySizeRules.Default, BabySizeRules.Sanitize(float.NaN));
            Assert.Equal(BabySizeRules.Default, BabySizeRules.Sanitize(0f));
        }

        [Fact]
        public void ItemScaleFollowsFactor()
        {
            Assert.Equal(1.8f, BabySizeRules.ItemScale(1f, 1f, 1.8f), 4);
            Assert.Equal(1.8f * 0.67f, BabySizeRules.ItemScale(1f, 0.67f, 1.8f), 4);
            // SizeVariation applies on top.
            Assert.Equal(0.8f * 1.8f * 0.67f, BabySizeRules.ItemScale(0.8f, 0.67f, 1.8f), 4);
            Assert.Equal(1.2f * 1.8f * 0.67f, BabySizeRules.ItemScale(1.2f, 0.67f, 1.8f), 4);
        }

        [Fact]
        public void GrownSizesDoNotDependOnBabySize()
        {
            foreach (var table in new[] { SizeStages.DefaultScales, "4,6,9,12" })
            {
                var t = SizeStages.ParseScales(table);
                for (int s = 0; s < t.Length; s++)
                    Assert.Equal(t[s] * SlimeBody.BabyBoost, SlimeBody.Scale(SizeStages.ScaleFor(t, s), 1f, 1f), 4);
            }
        }
    }
}
