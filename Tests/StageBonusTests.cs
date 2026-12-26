using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class StageBonusTests
    {
        private static readonly float[] Lantern = StageBonus.Parse(StageBonus.DefaultLanternMultipliers, StageBonus.DefaultLanternMultipliers, 0f);

        [Fact] public void BatteryDefault_IsPerStagePercent() => Assert.Equal(new[] { 100f, 150f, 200f, 250f }, StageBonus.Parse(StageBonus.DefaultBatteryCharge, StageBonus.DefaultBatteryCharge, 1f));
        [Fact] public void BatteryEntryBelowOne_IsInvalid() => Assert.False(StageBonus.IsValid("100,0.5", 1f));
        [Fact] public void ParsesDefaults() => Assert.Equal(new[] { 1f, 0.7f, 0.4f, 0.1f }, StageBonus.Parse(StageBonus.DefaultPriceWeightFactors, StageBonus.DefaultPriceWeightFactors, 0f, 10f));
        [Fact] public void SkipsBadEntry() => Assert.Equal(new[] { 1f, 2f }, StageBonus.Parse("1,x,2,-3", StageBonus.DefaultLanternMultipliers, 0f));
        [Fact] public void AllBad_GivesDefault() => Assert.Equal(Lantern, StageBonus.Parse("a,b", StageBonus.DefaultLanternMultipliers, 0f));
        [Fact] public void Null_GivesDefault() => Assert.Equal(Lantern, StageBonus.Parse(null, StageBonus.DefaultLanternMultipliers, 0f));

        [Fact]
        public void IsValid()
        {
            Assert.True(StageBonus.IsValid("1,1.4", 0f));
            Assert.False(StageBonus.IsValid("1,x", 0f));
            Assert.False(StageBonus.IsValid("", 0f));
            Assert.False(StageBonus.IsValid(null, 0f));
            Assert.False(StageBonus.IsValid("1,-1", 0f));
            Assert.False(StageBonus.IsValid("1,NaN", 0f));
            Assert.False(StageBonus.IsValid("11", 0f, 10f));
            Assert.False(StageBonus.IsValid("0", 0.01f));
        }

        [Fact]
        public void IsShort()
        {
            Assert.True(StageBonus.IsShort("1,2", StageBonus.DefaultLanternMultipliers));
            Assert.False(StageBonus.IsShort("1,2,3,4", StageBonus.DefaultLanternMultipliers));
        }

        [Fact]
        public void ShortTable_TakesDefaultForMissingStages()
        {
            var t = StageBonus.Parse("2,2", StageBonus.DefaultLanternMultipliers, 0f);
            Assert.Equal(2f, StageBonus.ForStage(t, Lantern, 1));
            Assert.Equal(1.4f, StageBonus.ForStage(t, Lantern, 2));
            Assert.Equal(1.4f, StageBonus.ForStage(t, Lantern, 3));
        }

        [Fact]
        public void StageIsClamped()
        {
            Assert.Equal(1f, StageBonus.ForStage(Lantern, Lantern, -4));
            Assert.Equal(1.4f, StageBonus.ForStage(Lantern, Lantern, 9));
        }

        [Fact]
        public void Equipment_EmptyListUsesSingleFactor()
        {
            Assert.Equal(2.5f, StageBonus.PriceFactorFor("", 2.5f, 3));
            Assert.Equal(2.5f, StageBonus.PriceFactorFor("  ", 2.5f, 0));
            Assert.Equal(0.1f, StageBonus.PriceFactorFor(StageBonus.DefaultPriceWeightFactors, 2.5f, 3));
            Assert.Equal(1f, StageBonus.PriceFactorFor(StageBonus.DefaultPriceWeightFactors, 2.5f, 0));
        }

        [Fact]
        public void Beehive_ValueFollowsStage()
        {
            Assert.Equal(175, StageBonus.BeehiveValueFor(StageBonus.DefaultBeehiveValues, 999, 0));
            Assert.Equal(225, StageBonus.BeehiveValueFor(StageBonus.DefaultBeehiveValues, 999, 1));
            Assert.Equal(325, StageBonus.BeehiveValueFor(StageBonus.DefaultBeehiveValues, 999, 3));
            Assert.Equal(325, StageBonus.BeehiveValueFor("100", 999, 3));
        }

        [Fact]
        public void Beehive_EmptyListUsesSingleValue()
        {
            Assert.Equal(180, StageBonus.BeehiveValueFor("", 180, 2));
            Assert.Equal(1, StageBonus.BeehiveValueFor("", 0, 2));
        }

        [Fact]
        public void ScoutPause_ShrinksWithSpeed()
        {
            Assert.Equal(0.5f, StageBonus.ScoutPause(0.5f, 1f));
            Assert.Equal(0.25f, StageBonus.ScoutPause(0.5f, 2f), 3);
            Assert.True(float.IsFinite(StageBonus.ScoutPause(0.5f, 0f)));
        }
    }
}
