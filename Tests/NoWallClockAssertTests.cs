using System;
using System.IO;
using System.Linq;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>A test never asserts on elapsed time. A shared CI runner makes it fail at random.</summary>
    public class NoWallClockAssertTests
    {
        private static readonly string[] Allowed =
        {
            "HerdBenchmarkTests.cs", "WalkMapBenchTests.cs", "LadderJumpTests.cs", "HopPlanBenchTests.cs", "CrumbsTests.cs", "DriveDeadlineTests.cs", "NoWallClockAssertTests.cs",
        };
        private static readonly string[] Clocks = { "Stopwatch", "DateTime.Now", "DateTime.UtcNow", "Environment.TickCount" };

        private static string TestsDir()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Tests", "GoodForBusiness.Tests.csproj"))) d = d.Parent;
            Assert.NotNull(d);
            return Path.Combine(d.FullName, "Tests");
        }

        [Fact]
        public void OnlyListedTestsReadAClock()
        {
            var bad = Directory.GetFiles(TestsDir(), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .Where(f => !Allowed.Contains(Path.GetFileName(f)))
                .Where(f => { var t = File.ReadAllText(f); return Clocks.Any(c => t.Contains(c)); })
                .Select(Path.GetFileName).ToList();
            Assert.True(bad.Count == 0, "Clock use in: " + string.Join(", ", bad));
        }

        [Fact]
        public void NoAssertLineMentionsMsOrElapsed()
        {
            var bad = Allowed.Where(n => n != "NoWallClockAssertTests.cs")
                .Where(n => File.ReadLines(Path.Combine(TestsDir(), n))
                    .Any(l => l.Contains("Assert") && (l.Contains("Ms") || l.Contains("Elapsed") || l.Contains("ms "))))
                .ToList();
            Assert.True(bad.Count == 0, "Time assert in: " + string.Join(", ", bad));
        }
    }
}
