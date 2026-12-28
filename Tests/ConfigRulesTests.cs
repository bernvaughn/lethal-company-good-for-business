using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ConfigRulesTests
    {
        [Theory]
        [InlineData(10f, 20f, 20f)]
        [InlineData(10f, 5f, 11f)]
        public void LaunchBand_KeepsMaxAboveMin(float min, float max, float expectedMax)
        {
            var (lo, hi) = ConfigRules.LaunchBand(min, max);
            Assert.Equal(min, lo);
            Assert.Equal(expectedMax, hi);
        }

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

        [Fact] public void MigratedRegrow_MovesOldValue()
            => Assert.Equal(0.25f, ConfigRules.MigratedRegrow("0.25", 0.5f, 0.5f));
        [Fact] public void MigratedRegrow_KeepsChangedNewValue()
            => Assert.Null(ConfigRules.MigratedRegrow("0.25", 0.8f, 0.5f));
        [Fact] public void MigratedRegrow_IgnoresMissingOrBad()
        {
            Assert.Null(ConfigRules.MigratedRegrow(null, 0.5f, 0.5f));
            Assert.Null(ConfigRules.MigratedRegrow("abc", 0.5f, 0.5f));
        }
        [Fact] public void MigratedRegrow_ClampsOldValue()
            => Assert.Equal(1f, ConfigRules.MigratedRegrow("7", 0.5f, 0.5f));

        [Fact] public void WideLaunchMeters_NeverBelowLanding()
        {
            Assert.Equal(80f, ConfigRules.WideLaunchMeters(ConfigRules.LaunchMaxWideDefault, 40f));
            Assert.Equal(60f, ConfigRules.WideLaunchMeters(20f, 60f));
            Assert.Equal(150f, ConfigRules.WideLaunchMeters(999f, 40f));
        }

        [Fact] public void LandingMeters_ClampsToRange()
        {
            Assert.Equal(ConfigRules.LandingMetersMin, ConfigRules.Clamp(1f, ConfigRules.LandingMetersMin, ConfigRules.LandingMetersMax));
            Assert.Equal(ConfigRules.LandingMetersMax, ConfigRules.Clamp(500f, ConfigRules.LandingMetersMin, ConfigRules.LandingMetersMax));
            Assert.Equal(40f, ConfigRules.LandingMetersDefault);
        }
        [Fact] public void HeadHomeDefault_Parses() => Assert.True(HeadHome.ParseClock(HeadHome.DefaultTime) >= 0);
        [Fact] public void HeadHomeBad_DoesNotParse() => Assert.True(HeadHome.ParseClock("soon") < 0);
        [Fact] public void ChainStrandSettings_DefaultsAreInRange()
        {
            Assert.InRange(ConfigRules.ChainMaxPerStrandDefault, ConfigRules.ChainMaxPerStrandMin, ConfigRules.ChainMaxPerStrandMax);
            Assert.Equal(4, ConfigRules.ChainMaxPerStrandDefault);
            Assert.InRange(ConfigRules.ChainMaxDepthDefault, ConfigRules.ChainMaxDepthMin, ConfigRules.ChainMaxDepthMax);
            Assert.Equal(18f, ConfigRules.ChainMaxDepthDefault);
            Assert.Equal(12, ConfigRules.Clamp(99, 1, 12));

        }
        [Fact]
        public void MigratedOldDefault_MovesOnlyTheOldDefault()
        {
            Assert.Equal(0.8f, ConfigRules.MigratedOldDefault(0.3f, 0.3f, 0.8f));
            Assert.Null(ConfigRules.MigratedOldDefault(0.5f, 0.3f, 0.8f));
            Assert.Null(ConfigRules.MigratedOldDefault(0.8f, 0.3f, 0.8f));
            Assert.Null(ConfigRules.MigratedOldDefault(0f, 0.3f, 0.8f));
        }

        [Fact]
        public void MigratedNameList_MovesEveryPreviousDefault()
        {
            foreach (var prev in SlimeCombat.PreviousIgnored)
                Assert.Equal(SlimeCombat.DefaultIgnored, ConfigRules.MigratedNameList(prev, SlimeCombat.DefaultIgnored, SlimeCombat.PreviousIgnored));
            foreach (var prev in SlimeCombat.PreviousHarmless)
                Assert.Equal(SlimeCombat.DefaultHarmless, ConfigRules.MigratedNameList(prev, SlimeCombat.DefaultHarmless, SlimeCombat.PreviousHarmless));
            foreach (var prev in SlimeCombat.PreviousIgnoredTooBig)
                Assert.Equal(SlimeCombat.DefaultIgnoredTooBig, ConfigRules.MigratedNameList(prev, SlimeCombat.DefaultIgnoredTooBig, SlimeCombat.PreviousIgnoredTooBig));
        }

        [Fact]
        public void MigratedNameList_IgnoresOrderCaseAndSpaces()
        {
            Assert.Equal(SlimeCombat.DefaultHarmless, ConfigRules.MigratedNameList(" docile locust bees ,MANTICOIL", SlimeCombat.DefaultHarmless, SlimeCombat.PreviousHarmless));
        }

        [Theory]
        [InlineData("Manticoil, Docile Locust Bees, Hoarding bug")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("Manticoil, Docile Locust Bees, Tulip Snake")]
        public void MigratedNameList_LeavesEditedEmptyAndNewAlone(string? current)
        {
            Assert.Null(ConfigRules.MigratedNameList(current, SlimeCombat.DefaultHarmless, SlimeCombat.PreviousHarmless));
        }
    }
}
