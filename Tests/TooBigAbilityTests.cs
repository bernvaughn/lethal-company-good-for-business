using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TooBigAbilityTests
    {
        private static readonly float[] Flat = { 1f, 1.4f, 1.4f, 1.4f };
        private static readonly float[] Rising = { 1f, 1.4f, 2f, 3f };

        [Fact]
        public void FirstTooBigStage_IsOne() => Assert.Equal(1f, TooBigAbility.LighthouseMultiplier(Flat, Flat, 2, 2));

        [Fact]
        public void FlatList_GivesStep() => Assert.Equal(1.4f, TooBigAbility.LighthouseMultiplier(Flat, Flat, 3, 2), 3);

        [Fact]
        public void RisingList_GivesRatio() => Assert.Equal(1.5f, TooBigAbility.LighthouseMultiplier(Rising, Flat, 3, 2), 3);

        [Fact]
        public void NeverTooBig_IsOne() => Assert.Equal(1f, TooBigAbility.LighthouseMultiplier(Flat, Flat, 3, -1));

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void IsSad_OnlyWhileFloating(bool tooBig, bool floating, bool sad)
            => Assert.Equal(sad, TooBigAbility.IsSad(tooBig, floating));
    }
}
