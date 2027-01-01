using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FarRulesTests
    {
        [Fact]
        public void FarStartsPastSixtyAndEndsUnderFiftyFive()
        {
            Assert.False(FarRules.IsFar(false, 60f, false));
            Assert.True(FarRules.IsFar(false, 60.1f, false));
            Assert.True(FarRules.IsFar(true, 57f, false)); // hysteresis: still far
            Assert.False(FarRules.IsFar(true, 55f, false));
        }

        [Fact]
        public void ASlimeAboardWithAPlayerAboardIsNeverFar()
        {
            Assert.False(FarRules.IsFar(true, 500f, true));
            Assert.True(FarRules.IsFar(false, 500f, false));
        }

        [Fact]
        public void OnlyAFarIdleSlimeWithNoSignalSkips()
        {
            float none = float.PositiveInfinity;
            Assert.True(FarRules.SkipInterval(true, true, false, none, 10f, 0));
            Assert.False(FarRules.SkipInterval(false, true, false, none, 10f, 0)); // near
            Assert.False(FarRules.SkipInterval(true, false, false, none, 10f, 0)); // last interval did something
            Assert.False(FarRules.SkipInterval(true, true, true, none, 10f, 0)); // job signal changed
        }

        [Fact]
        public void AMonsterInTheBandRunsEveryInterval()
        {
            Assert.False(FarRules.SkipInterval(true, true, false, 25f, 10f, 0)); // 10 * 2 + 10 = 30
            Assert.True(FarRules.SkipInterval(true, true, false, 31f, 10f, 0));
        }

        [Fact]
        public void NeverMoreThanTwoSkipsInARow()
        {
            int skipped = 0, ran = 0;
            for (int i = 0; i < 30; i++)
            {
                if (FarRules.SkipInterval(true, true, false, float.PositiveInfinity, 10f, skipped)) skipped++;
                else { skipped = 0; ran++; }
            }
            Assert.Equal(10, ran);
            Assert.Equal(FarRules.ThinkEvery, FarRules.WorstDelayIntervals);
        }
    }
}
