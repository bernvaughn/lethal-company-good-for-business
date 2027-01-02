using System.Text.RegularExpressions;
using GoodForBusiness.Logic.SoftMods;
using Xunit;

namespace GoodForBusiness.Tests.SoftMods;

/// <summary>Source-text checks: no optional mod can be linked without a spec, and nothing reads the Chainloader behind the link's back.</summary>
public class CoverageTests
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "GoodForBusiness.csproj"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    private static string Read(string rel) => File.ReadAllText(Path.Combine(Root(), rel));

    [Fact]
    public void Shopping_cart_has_no_mod_link()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories))
        {
            var source = File.ReadAllText(file);
            Assert.DoesNotContain("WhiteSpike.ShoppingCart", source);
            Assert.DoesNotContain("ShoppingCart.", source);
        }
    }

    [Fact]
    public void Every_link_has_a_lobby_probe()
    {
        var probes = Regex.Matches(Read("src/Compat/SoftMods.cs"), @"For\(ModSpecs\.(\w+)\)\.Check\(")
            .Select(m => typeof(ModSpecs).GetField(m.Groups[1].Value)!.GetValue(null)).Cast<ModSpec>();
        Assert.Equal(ModSpecs.All.OrderBy(s => s.Guid), probes.OrderBy(s => s.Guid));
    }

    [Fact]
    public void Craft_core_loads_before_farm_and_cook()
    {
        var plugin = Read("src/GoodForBusinessPlugin.cs");
        int core = plugin.IndexOf("BepInDependency(Compat.FarmAndCook.CraftCoreGuid, BepInDependency.DependencyFlags.SoftDependency)");
        int cook = plugin.IndexOf("BepInDependency(Compat.FarmAndCook.Guid, BepInDependency.DependencyFlags.SoftDependency)");
        Assert.True(core >= 0 && core < cook);
    }

    [Fact]
    public void Every_soft_dependency_in_the_plugin_has_a_spec()
    {
        var plugin = Read("src/GoodForBusinessPlugin.cs");
        var specGuids = ModSpecs.All.Select(s => s.Guid).ToHashSet();
        var literals = Regex.Matches(plugin, "BepInDependency\\(\"([^\"]+)\"").Select(m => m.Groups[1].Value).Where(g => g != "com.rune580.LethalCompanyInputUtils" && !g.StartsWith("evaisa.lethallib", StringComparison.OrdinalIgnoreCase));
        foreach (var g in literals)
            Assert.True(specGuids.Contains(g), "soft dependency without a spec: " + g);
        // Every spec is a declared soft dependency, by literal or by its Compat constant.
        foreach (var s in ModSpecs.All)
        {
            bool declared = plugin.Contains("\"" + s.Guid + "\"") || Regex.IsMatch(plugin, "BepInDependency\\(Compat\\.\\w+\\.Guid, BepInDependency\\.DependencyFlags\\.SoftDependency\\)") && Regex.IsMatch(ConstGuids(), "\"" + Regex.Escape(s.Guid) + "\"");
            Assert.True(declared, "spec without a soft dependency attribute: " + s.Guid);
        }
    }

    private static string ConstGuids()
        => string.Concat(Directory.GetFiles(Path.Combine(Root(), "src/Compat"), "*.cs").Select(f => string.Join("\n", File.ReadAllLines(f).Where(l => l.Contains("const string Guid")))));

    [Fact]
    public void Every_guid_constant_in_Compat_is_a_spec()
    {
        var specGuids = ModSpecs.All.Select(s => s.Guid).ToHashSet();
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src/Compat"), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "const string Guid = \"([^\"]+)\""))
                Assert.True(specGuids.Contains(m.Groups[1].Value), Path.GetFileName(f) + " has a Guid without a spec");
    }

    [Fact]
    public void Every_optional_mod_Compat_file_reads_through_a_soft_link()
    {
        var exempt = new[] { "Reflect.cs", "SoftMods.cs", "InteractiveTerminalBridge.cs", "CasinoWatch.cs", "LethalCasinoGames.cs", "VanillaManeater.cs" };
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src/Compat"), "*.cs"))
        {
            var name = Path.GetFileName(f);
            if (exempt.Contains(name)) continue;
            Assert.True(File.ReadAllText(f).Contains("SoftMods.For(") || File.ReadAllText(f).Contains(".Link."), name + " has no soft link");
        }
    }

    [Fact]
    public void Nothing_reads_the_chainloader_for_an_optional_mod_behind_the_link()
    {
        var allowed = new[] { "SoftMods.cs", "PluginConfig.cs", "TerminalLorePatch.cs", "GoodForBusinessPlugin.cs", "RescueWatch.cs", "SellBodies.cs" };
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(f);
            if (allowed.Contains(name) || f.Contains("/InteractiveTerminal/")) continue;
            Assert.DoesNotContain("PluginInfos", File.ReadAllText(f));
        }
    }

    /// <summary>Catches that may stay quiet: they guard a lookup that is not a call into the other mod, or they build diagnostic text.</summary>
    private static readonly string[] QuietCatchFiles = { "Reflect.cs", "SoftMods.cs" };
    private static readonly string[] QuietCatchBodies = { "a dynamic assembly may refuse", "Station diagnostics failed" };

    [Fact]
    public void Every_catch_in_Compat_turns_its_feature_off()
    {
        // A catch must fail the link, break the call, record a missing member, or set a flag. A silent catch retries every frame.
        var turnsOff = new Regex(@"\b(Fail|Break\w*|Missing|Off|ConfigFailed|ModFault\.Report)\(|\b_\w*(Broken|off|Off)\b\s*=|\b_\w+\s*=\s*null\s*;");
        var bad = new List<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src/Compat"), "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(f);
            var name = Path.GetFileName(f);
            foreach (Match m in Regex.Matches(text, @"\bcatch\b\s*(\([^)]*\))?\s*\{"))
            {
                int depth = 1, i = m.Index + m.Length;
                while (i < text.Length && depth > 0) { if (text[i] == '{') depth++; else if (text[i] == '}') depth--; i++; }
                var body = text.Substring(m.Index, i - m.Index);
                if (turnsOff.IsMatch(body)) continue;
                int line = text.Take(m.Index).Count(c => c == '\n') + 1;
                if (QuietCatchFiles.Contains(name) || QuietCatchBodies.Any(q => body.Contains(q))) continue;
                bad.Add($"{name}:{line}");
            }
        }
        Assert.True(bad.Count == 0, "silent catch in src/Compat: " + string.Join(", ", bad));
    }
}
