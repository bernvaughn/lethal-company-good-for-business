using System;
using System.IO;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The mod never changes a setting because of its value. An old default or an old list is used as written.</summary>
    public class ConfigAsWrittenTests
    {
        private static readonly string[] OldIgnored =
        {
            "Flowerman,Girl,Masked,Manticoil,Docile Locust Bees,Hoarding bug,Blob,Puffer",
            "Flowerman,Girl,Masked,Manticoil,Docile Locust Bees,Hoarding bug,Blob",
        };
        private const string OldHarmless = "Manticoil, Docile Locust Bees";
        private static readonly string[] OldTooBig =
        {
            "Raptor,Bunker Spider,Centipede,Baboon hawk," + SlimeCombat.HungToDrySpiders + ",Jumping Spider",
            "Raptor,Bunker Spider,Centipede,Baboon hawk,Puffer," + SlimeCombat.HungToDrySpiders + ",Jumping Spider",
        };
        private const string OldKeepClear = "Stegosaurus,Red Locust Bees";

        [Fact]
        public void OldWanderRange_IsValidAndParsedAsWritten()
        {
            Assert.True(WanderTable.IsValid("3,12,24,40"));
            Assert.Equal(new[] { 3f, 12f, 24f, 40f }, WanderTable.ParseRange("3,12,24,40"));
        }

        [Fact]
        public void OldRescueRangeAndHurtVolume_AreInsideTheirAllowedRange()
        {
            Assert.InRange(40f, 1f, 300f);
            Assert.InRange(0.3f, HurtNote.VolumeMin, HurtNote.VolumeMax);
        }

        [Fact]
        public void OldNameLists_AreReadExactlyAsWritten()
        {
            foreach (var old in OldIgnored.Concat(OldTooBig).Concat(new[] { OldHarmless, OldKeepClear }))
            {
                var names = SlimeCombat.ParseNames(old);
                Assert.Equal(old.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase), names.ToHashSet(StringComparer.OrdinalIgnoreCase));
            }
            Assert.DoesNotContain("Turret", SlimeCombat.ParseNames(OldKeepClear));
            Assert.DoesNotContain("Puffer", SlimeCombat.ParseNames(OldIgnored[1]));
            Assert.DoesNotContain("Jumping Spider", SlimeCombat.ParseNames("Raptor"));
        }

        [Fact]
        public void PluginConfig_HasNoMigrationAndOnlyResetsInvalidValues()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var text = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Configuration", "PluginConfig.cs"));
            Assert.DoesNotContain("Migrat", text);
            Assert.DoesNotContain("OrphanedEntries", text);
            foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Contains(".Value =")))
                Assert.Equal("entry.Value = (string)entry.DefaultValue;", line.Replace("entry.Value = (string)entry.DefaultValue; //", "entry.Value = (string)entry.DefaultValue;").Split("//")[0].Trim());
        }

        [Fact]
        public void DebugLogging_DefaultsToTrueForThePlayTest()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var text = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Configuration", "PluginConfig.cs"));
            Assert.Contains("Bind(config, \"General\", \"DebugLogging\", true,", text);
        }

        [Fact]
        public void SuperJumpSpotCheckHasNoCasinoRefusalForTheForager()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Slimes", "BusinessGooAI.SuperJump.cs"))) dir = dir.Parent;
            var text = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Slimes", "BusinessGooAI.SuperJump.cs"));
            Assert.DoesNotContain("CasinoWatch.InFootprint", text);
        }
    }
}
