using System.IO;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>A sliced job names each yield, so the log says which step was long. A bare <c>yield return null</c> logs as "step N".</summary>
    public class SlicedJobsNameEveryStepTests
    {
        private static string Src(params string[] parts)
        {
            var d = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Tests", "GoodForBusiness.Tests.csproj"))) d = d.Parent;
            Assert.NotNull(d);
            return File.ReadAllText(Path.Combine(d!.FullName, "src", Path.Combine(parts)));
        }

        [Theory]
        [InlineData("ShipWalkMap.cs")]
        [InlineData("ProbedGround.cs")]
        [InlineData("ForeignStructures.cs")]
        [InlineData("ShipStackSpots.cs")]
        public void NoBareYieldNull(string file)
        {
            Assert.DoesNotContain("yield return null;", Src("Slimes", file));
        }

        [Fact]
        public void ProbedGroundEnsure_NeverPumpsInline()
        {
            var text = Src("Slimes", "ProbedGround.cs");
            int a = text.IndexOf("public static void Ensure(StartOfRound round)");
            int b = text.IndexOf("public static void Pump()");
            Assert.True(a > 0 && b > a);
            Assert.DoesNotContain("Pump()", text.Substring(a, b - a));
        }
    }
}
