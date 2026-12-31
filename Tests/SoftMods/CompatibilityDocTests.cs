using System.Text.RegularExpressions;
using GoodForBusiness.Logic.SoftMods;
using Xunit;

namespace GoodForBusiness.Tests.SoftMods;

/// <summary>COMPATIBILITY_TESTING.md names the tested version of every optional mod.</summary>
public class CompatibilityDocTests
{
    private static string Doc()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "COMPATIBILITY_TESTING.md"))) d = d.Parent;
        return File.ReadAllText(Path.Combine(d!.FullName, "COMPATIBILITY_TESTING.md"));
    }

    [Fact]
    public void The_tested_versions_table_has_one_row_per_mod_with_a_version()
    {
        var doc = Doc();
        var section = doc.Substring(doc.IndexOf("## Tested versions", StringComparison.Ordinal));
        section = section.Substring(0, section.IndexOf("\n## ", 5, StringComparison.Ordinal));
        var rows = section.Split('\n').Where(l => l.StartsWith("| ") && !l.StartsWith("| Mod") && !l.StartsWith("|--"))
            .Select(l => l.Trim('|').Split('|').Select(c => c.Trim()).ToArray()).ToList();
        Assert.Equal(ModSpecs.All.Count, rows.Count);
        foreach (var spec in ModSpecs.All)
        {
            var row = Assert.Single(rows, r => r[1] == spec.Guid);
            Assert.Matches(new Regex(@"^\d+\.\d+\.\d+$"), row[2]);
            Assert.False(string.IsNullOrWhiteSpace(row[3]));
            Assert.Equal("No", row[4]);
        }
    }
}
