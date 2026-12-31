using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ConfigScopeTests
    {
        [Fact]
        public void HostIsTheDefault() => Assert.Equal("[Host] ", ConfigScope.Tag("Medic Slime", "BiteHeal"));

        [Fact]
        public void LookAndSoundSettingsAreEachPlayer() => Assert.Equal("[Each player] ", ConfigScope.Tag("Visuals", "EyeStyle"));

        [Fact]
        public void LoadOnlyAndMatchingSettingsCarryBothTags()
        {
            Assert.Equal("[All players must match] [Restart] ", ConfigScope.Tag("General", "EnableMod"));
            Assert.Equal("[Host] [Restart] ", ConfigScope.Tag("Slime Egg", "Rarity"));
        }

        [Fact]
        public void SizeVariationStaysHostEvenInVisuals() => Assert.Equal(SettingScope.Host, ConfigScope.ScopeOf("Visuals", "SizeVariation"));
    }
}
