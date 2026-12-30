using System.Text.RegularExpressions;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DirectLoggerTests
    {
        private static readonly Regex Direct = new Regex(
            @"(?:\.\s*Log(?:Info|Warning|Error|Debug|Message|Fatal)|\bDebug\s*\??\.\s*Log\w*|\b(?:Logger|GoodForBusinessPlugin\.Log)\s*\??\.\s*Log)\s*\(");

        [Fact]
        public void OnlyModLogCallsTheLogger()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "GoodForBusiness.csproj")))
                root = root.Parent;
            Assert.NotNull(root);
            var src = Path.Combine(root.FullName, "src");
            var violations = new List<string>();
            foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                if (file == Path.Combine(src, "Core", "ModLog.cs")) continue;
                string source = File.ReadAllText(file);
                foreach (Match match in Direct.Matches(source))
                {
                    int line = 1 + source.Take(match.Index).Count(c => c == '\n');
                    violations.Add($"{Path.GetRelativePath(src, file)}:{line} {match.Value}");
                }
            }
            Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        }

        [Theory]
        [InlineData("log.LogInfo(text)")]
        [InlineData("Log?.LogWarning (text)")]
        [InlineData("Logger.LogError(text)")]
        [InlineData("log.LogDebug(text)")]
        [InlineData("UnityEngine.Debug.Log(text)")]
        [InlineData("Debug.LogWarning(text)")]
        [InlineData("Debug.LogError(text)")]
        [InlineData("Debug.LogFormat(text)")]
        [InlineData("Debug.LogException(e)")]
        public void DetectsDirectCalls(string code) => Assert.Matches(Direct, code);

        [Theory]
        [InlineData("ModLog.Debug(text)")]
        [InlineData("SlimeHit.LogLine(name, call, damage, health)")]
        public void AllowsHelpers(string code) => Assert.DoesNotMatch(Direct, code);
    }
}
