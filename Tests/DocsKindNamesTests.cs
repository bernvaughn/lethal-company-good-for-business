using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The player-facing text (CHANGELOG.md, README.md and docs/SETTINGS.md) names only slime kinds that exist.</summary>
    public class DocsKindNamesTests
    {
        static readonly string[] Allowed = { "Dead", "Baby", "Grown" };
        static readonly string[] Removed = { "Banana", "Prospector", "Battery" };

        static IEnumerable<SlimeType> Kinds() => Enum.GetValues(typeof(SlimeType)).Cast<SlimeType>().Where(k => k != SlimeType.None);

        static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !(File.Exists(Path.Combine(dir.FullName, "CHANGELOG.md")) && File.Exists(Path.Combine(dir.FullName, "src", "Core", "SlimeType.cs")))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        /// <summary>Returns each name in the text that is not a kind in SlimeType.</summary>
        public static List<string> UnknownKindNames(string text)
        {
            var bad = new List<string>();
            var known = Kinds().Select(k => Growth.KindName(k).Replace(" Slime", "")).ToList();
            foreach (var name in Removed)
                foreach (Match m in Regex.Matches(text, @"\b" + name + @" slimes?\b|\bslime " + name + @"\b", RegexOptions.IgnoreCase)) bad.Add(m.Value);
            foreach (Match m in Regex.Matches(text, @"\b((?:[A-Z][a-z]+ )+)Slimes?\b"))
            {
                var words = m.Groups[1].Value.Trim();
                if (known.Any(k => words == k || words.EndsWith(" " + k))) continue;
                var last = words.Split(' ').Last();
                if (Allowed.Contains(last)) continue;
                bad.Add(m.Value);
            }
            return bad;
        }

        [Theory]
        [InlineData("CHANGELOG.md")]
        [InlineData("README.md")]
        [InlineData("docs/SETTINGS.md")]
        [InlineData("docs/GUIDE.md")]
        [InlineData("docs/MONSTERS.md")]
        [InlineData("docs/MULTIPLAYER.md")]
        public void PlayerTextNamesOnlyRealKinds(string file)
        {
            Assert.Empty(UnknownKindNames(File.ReadAllText(Path.Combine(Root(), file))));
        }

        [Fact]
        public void CheckFlagsBadNamesAndPassesGoodOnes()
        {
            Assert.NotEmpty(UnknownKindNames("Feed the Banana Slime."));
            Assert.NotEmpty(UnknownKindNames("A banana slime."));
            Assert.NotEmpty(UnknownKindNames("The Prospector Slime digs."));
            Assert.NotEmpty(UnknownKindNames("Each Glitter Slime glows."));
            Assert.Empty(UnknownKindNames("A Bee Lover Slime and a Dead Slime. Each Casino Slime."));
        }

        [Fact]
        public void ReadmeKindsTableMatchesSlimeType()
        {
            var text = File.ReadAllText(Path.Combine(Root(), "README.md"));
            var start = text.IndexOf("\n## The slime kinds", StringComparison.Ordinal);
            Assert.True(start >= 0);
            var end = text.IndexOf("\n#", start + 5, StringComparison.Ordinal);
            var rows = text.Substring(start, end - start).Split('\n')
                .Where(l => l.StartsWith("| ") && !l.StartsWith("| Kind") && !l.StartsWith("|---"))
                .Select(l => l.Split('|')[1].Replace(" ", "")).OrderBy(x => x).ToList();
            Assert.Equal(Kinds().Select(k => k.ToString()).OrderBy(x => x).ToList(), rows);
        }

        [Fact]
        public void ReadmeTerminalListMatchesSlimeType()
        {
            var text = File.ReadAllText(Path.Combine(Root(), "README.md"));
            var line = text.Split('\n').First(l => l.StartsWith("- `slime <kind>` opens one entry"));
            var names = Regex.Matches(line, @"`slime ([a-z]+)`").Select(m => m.Groups[1].Value).Where(n => n != "kind").OrderBy(x => x).ToList();
            Assert.Equal(Kinds().Select(k => k.ToString().ToLowerInvariant()).OrderBy(x => x).ToList(), names);
        }
    }
}
