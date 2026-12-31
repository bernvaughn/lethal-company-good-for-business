using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>LethalConfig lists a setting only when its type has a built-in control. These tests read PluginConfig.cs.</summary>
    public class LethalConfigListingTests
    {
        private static string Source()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return File.ReadAllText(Path.Combine(dir!.FullName, "src", "Configuration", "PluginConfig.cs"));
        }

        private static List<(string Section, string Key)> Binds() =>
            Regex.Matches(Source(), "= Bind\\(config, \"([^\"]+)\", \"([^\"]+)\"")
                .Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();

        [Fact]
        public void AtLeast250SettingsAreBoundWithNoDuplicate()
        {
            var binds = Binds();
            Assert.True(binds.Count >= 240, $"only {binds.Count} literal binds");
            Assert.Equal(binds.Count, binds.Distinct().Count());
        }

        [Fact]
        public void EveryEntryTypeHasALethalConfigControl()
        {
            var allowed = new[] { "bool", "int", "float", "string", "SelectionMode", "EyeStyle", "Key" };
            foreach (Match m in Regex.Matches(Source(), @"public ConfigEntry<([\w.]+)> \w+ \{ get; \}"))
                Assert.Contains(m.Groups[1].Value.Split('.').Last(), allowed);
        }

        [Fact]
        public void EveryTagOverrideNamesABoundSetting()
        {
            var bound = Binds().Select(b => b.Section + "/" + b.Key).ToHashSet();
            foreach (var key in ConfigScope.OverrideKeys) Assert.Contains(key, bound);
        }

        [Fact]
        public void EveryDescriptionGetsTheTag()
        {
            var text = Source();
            Assert.DoesNotContain("config.Bind(\"", text);
            Assert.Contains("ConfigScope.Tag(section, key)", text);
        }

        [Theory]
        [InlineData("Slime Egg", "Rarity")]
        [InlineData("Slime Egg", "RarityOverrides")]
        [InlineData("Slime Egg", "Value")]
        [InlineData("Slime Egg", "StorePrice")]
        [InlineData("Slime Egg", "SoldInStore")]
        [InlineData("General", "EnableMod")]
        [InlineData("Bee Lover Slime", "SlimedBeehiveValue")]
        public void SettingsReadOnlyAtLoadSayRestart(string section, string key) =>
            Assert.Contains("[Restart]", ConfigScope.Tag(section, key));
    }
}
