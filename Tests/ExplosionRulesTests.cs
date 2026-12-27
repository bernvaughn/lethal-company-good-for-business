using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ExplosionRulesTests
    {
        [Fact] public void InRangeHurts() => Assert.True(ExplosionRules.Hurts(true, false, 3f, 5f, 6));
        [Fact] public void OutOfRangeDoesNot() => Assert.False(ExplosionRules.Hurts(true, false, 5.1f, 5f, 6));
        [Fact] public void EdgeHurts() => Assert.True(ExplosionRules.Hurts(true, false, 5f, 5f, 6));
        [Fact] public void BabyIsNotHurt() => Assert.False(ExplosionRules.Hurts(false, false, 1f, 5f, 6));
        [Fact] public void RodStrikeIsNotHurt() => Assert.False(ExplosionRules.Hurts(true, true, 1f, 5f, 6));
        [Fact] public void ZeroDamageIsOff() => Assert.False(ExplosionRules.Hurts(true, false, 1f, 5f, 0));

        [Theory]
        [InlineData(ExplosionSource.OldBirdMissile, "Old Bird missile")]
        [InlineData(ExplosionSource.Landmine, "landmine")]
        [InlineData(ExplosionSource.Lightning, "lightning")]
        [InlineData(ExplosionSource.Unknown, "explosion")]
        public void CauseNames(ExplosionSource s, string text) => Assert.Equal(text, ExplosionRules.Cause(s));
    }
}
