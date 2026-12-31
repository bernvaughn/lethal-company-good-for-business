using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>Each default in the README's "most useful settings" list must match the default in PluginConfig.cs.</summary>
    public class ReadmeDefaultsTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "README.md"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        private static string Normalize(string s) => s.Trim().Trim('`').Trim().ToLowerInvariant();

        private static string Resolve(string expr)
        {
            expr = expr.Trim();
            var dot = expr.LastIndexOf('.');
            if (dot > 0 && !char.IsDigit(expr[0]))
            {
                var type = typeof(ConfigRules).Assembly.GetTypes().FirstOrDefault(t => t.Name == expr.Substring(0, dot).Split('.').Last());
                var field = type?.GetField(expr.Substring(dot + 1));
                Assert.True(field != null, "Cannot resolve " + expr);
                return Convert.ToString(field!.GetValue(null), CultureInfo.InvariantCulture)!;
            }
            return expr.Trim('"').TrimEnd('f', 'F');
        }

        private static bool Same(string readme, string code)
        {
            readme = Normalize(readme);
            code = Normalize(code);
            if (double.TryParse(readme, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
                && double.TryParse(code, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)) return a == b;
            return readme == code;
        }

        [Fact]
        public void MostUsefulSettings_QuoteTheCodeDefaults()
        {
            var root = Root();
            var readme = File.ReadAllLines(Path.Combine(root, "README.md"));
            var start = Array.FindIndex(readme, l => l.StartsWith("The most useful settings:"));
            Assert.True(start >= 0, "README.md has no 'The most useful settings:' list");
            var bullets = readme.Skip(start + 1).SkipWhile(l => l.Trim().Length == 0).TakeWhile(l => l.StartsWith("- ")).ToList();
            var source = File.ReadAllText(Path.Combine(root, "src", "Configuration", "PluginConfig.cs"));
            int checkedCount = 0;
            foreach (var bullet in bullets)
            {
                if (!bullet.Contains("(default")) continue;
                var matches = Regex.Matches(bullet, @"`(\w+)` \(default (`[^`]+`|[^)]+)\)");
                Assert.True(matches.Count > 0, "Cannot read the default in: " + bullet);
                foreach (Match m in matches)
                {
                    var key = m.Groups[1].Value;
                    var bind = Regex.Match(source, "Bind\\((?:config,\\s*)?\"[^\"]+\",\\s*\"" + key + "\",\\s*([^,\\r\\n]+),");
                    Assert.True(bind.Success, "PluginConfig.cs has no setting " + key);
                    Assert.True(Same(m.Groups[2].Value, Resolve(bind.Groups[1].Value)),
                        $"README says {key} defaults to {m.Groups[2].Value}; the code says {bind.Groups[1].Value}");
                    checkedCount++;
                }
            }
            Assert.True(checkedCount >= 8, "The list should quote at least 8 defaults");
        }
    }
}
