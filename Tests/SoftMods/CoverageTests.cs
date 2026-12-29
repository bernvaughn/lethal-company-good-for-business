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
        var exempt = new[] { "Reflect.cs", "SoftMods.cs", "InteractiveTerminalBridge.cs", "CasinoWatch.cs", "LethalCasinoGames.cs" };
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
}
