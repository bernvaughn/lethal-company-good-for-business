using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HullBoxRulesTests
    {
        private static readonly ((float x, float z) min, (float x, float z) max) Def = HullBoxRules.DefaultAround((0f, 0f));

        [Fact]
        public void GoodBoxIsAccepted()
        {
            var src = HullBoxRules.Choose(true, (-12f, -11f), (11f, 10.7f), false, default, default, Def.min, Def.max, out var min, out var max);
            Assert.Equal(HullSource.Measured, src);
            Assert.Equal((-12f, -11f), min);
            Assert.Equal((11f, 10.7f), max);
        }

        [Fact]
        public void HugeBoxIsRejectedAndLastGoodUsed()
        {
            var src = HullBoxRules.Choose(true, (-400f, -12f), (409.2f, 12.7f), true, (-12f, -11f), (11f, 10.7f), Def.min, Def.max, out var min, out var max);
            Assert.Equal(HullSource.LastGood, src);
            Assert.Equal((-12f, -11f), min);
            Assert.Equal((11f, 10.7f), max);
        }

        [Fact]
        public void NoLastBoxUsesDefault()
        {
            var src = HullBoxRules.Choose(true, (-400f, -12f), (409.2f, 12.7f), false, default, default, Def.min, Def.max, out var min, out var max);
            Assert.Equal(HullSource.Default, src);
            Assert.Equal(Def.min, min);
            Assert.Equal(23.4f, max.x - min.x, 3);
            Assert.Equal(21.7f, max.z - min.z, 3);
        }

        [Fact]
        public void NothingMeasuredUsesDefault() =>
            Assert.Equal(HullSource.Default, HullBoxRules.Choose(false, default, default, false, default, default, Def.min, Def.max, out _, out _));

        [Fact]
        public void SixtyMetresIsTheLimit()
        {
            Assert.True(HullBoxRules.IsSane((0f, 0f), (60f, 20f)));
            Assert.False(HullBoxRules.IsSane((0f, 0f), (60.5f, 20f)));
            Assert.False(HullBoxRules.IsSane((0f, 0f), (20f, 61f)));
        }

        [Fact]
        public void GordionSpotOutsideTheMeasuredHullIsNotZero()
        {
            // Build c22e3b4: hull x to 14.9, a too-big slime spot at ship-local (24.10, -16.52). The log said 0.0 m.
            var d = ShipHull.Distance((24.10f, -16.52f), (-11.9f, -12.9f), (14.9f, 12.9f));
            Assert.True(d > 9f);
        }
    }
}
