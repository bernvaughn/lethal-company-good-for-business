using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// The vanilla round end removes scrap when every player is dead. By the owner's ruling
    /// (2027-01-01) a baby slime survives a full crew wipe and an egg does not. The two
    /// `isScrap` flags alone do that, so these tests lock them.
    /// </summary>
    public class WipeKeepsBabiesTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        private static int Count(string relative, string pattern)
            => Regex.Matches(File.ReadAllText(Path.Combine(Root(), relative)), pattern).Count;

        /// <summary>A baby is not scrap, so the vanilla full crew wipe keeps it (owner ruling).</summary>
        [Fact]
        public void BabyIsNotScrapSoItSurvivesACrewWipe()
        {
            Assert.True(Count("src/Slimes/BabySlimeRegistration.cs", @"item\.isScrap = false;") == 1,
                "The baby must set isScrap = false once: a baby survives a full crew wipe (owner ruling 2027-01-01).");
            Assert.True(Count("src/Slimes/BabySlimeRegistration.cs", @"item\.isScrap = true;") == 0,
                "The baby must never be scrap: a full crew wipe would remove it.");
        }

        /// <summary>An egg is scrap, so a full crew wipe removes it like every other item (owner ruling).</summary>
        [Fact]
        public void EggIsScrapSoACrewWipeRemovesIt()
        {
            Assert.True(Count("src/Egg/SlimeEggRegistration.cs", @"item\.isScrap = true;") == 1,
                "The egg must set isScrap = true once: an egg is lost in a full crew wipe (owner ruling 2027-01-01).");
            Assert.True(Count("src/Egg/SlimeEggRegistration.cs", @"item\.isScrap = false;") == 0,
                "The egg must never be non-scrap: it would survive a full crew wipe.");
        }
    }
}
