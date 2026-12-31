using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MultiplayerDocsTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        [Fact]
        public void EveryComparedKey_IsInTheMultiplayerDocs()
        {
            var docs = File.ReadAllText(Path.Combine(Root(), "docs", "MULTIPLAYER.md"));
            foreach (var key in SettingsHandshake.ComparedKeys)
                Assert.Contains(key.Id, docs);
        }

        [Fact]
        public void EveryComparedKey_IsBoundInPluginConfig()
        {
            var text = File.ReadAllText(Path.Combine(Root(), "src", "Configuration", "PluginConfig.cs"));
            var bound = Regex.Matches(text, "(?:config\\.Bind\\(|Bind\\(config, )\"([^\"]+)\", \"([^\"]+)\"").Select(m => $"[{m.Groups[1].Value}] {m.Groups[2].Value}").ToHashSet();
            foreach (var def in SlimeKindTable.All) bound.Add($"[{SlimeKindTable.Section}] {def.ConfigKey}");
            foreach (var key in SettingsHandshake.ComparedKeys)
                Assert.True(bound.Contains(key.Id), key.Id + " is not bound in PluginConfig.cs");
        }
    }
}
