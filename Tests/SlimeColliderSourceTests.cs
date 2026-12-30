using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>No slime part is solid, so none blocks the shovel's line or a player.</summary>
    public class SlimeColliderSourceTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        private static string[] Sources() => Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories);

        [Fact]
        public void EveryPrimitiveLosesItsCollider()
        {
            foreach (var file in Sources())
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].Contains("CreatePrimitive")) continue;
                    var window = string.Join("\n", lines.Skip(i + 1).Take(4));
                    Assert.True(Regex.IsMatch(window, @"Destroy(Immediate)?\("),
                        $"{Path.GetFileName(file)}:{i + 1} keeps the collider of a primitive");
                }
            }
        }

        [Fact]
        public void EveryAddedColliderIsATrigger()
        {
            // The item grab boxes copy the donor's trigger flag.
            var allowed = new[] { "BabySlimeRegistration.cs", "DonorClone.cs" };
            foreach (var file in Sources())
            {
                if (allowed.Contains(Path.GetFileName(file))) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!Regex.IsMatch(lines[i], @"AddComponent<\w*Collider>\(\)")) continue;
                    var window = string.Join("\n", lines.Skip(i + 1).Take(4));
                    Assert.True(window.Contains("isTrigger = true"),
                        $"{Path.GetFileName(file)}:{i + 1} adds a solid collider");
                }
            }
        }
    }
}
