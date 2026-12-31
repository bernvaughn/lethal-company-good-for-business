using System.IO;
using System.Linq;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The baby state calls exist, the rule "babies never produce a lost notice" is written down and wired.</summary>
    public class ApiBabyStateDocsTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "API.md"))) dir = dir.Parent;
            return dir!.FullName;
        }

        private static string Read(string rel) => File.ReadAllText(Path.Combine(Root(), rel));

        [Fact]
        public void Api_declares_the_three_calls()
        {
            var src = Read("src/Api/GoodForBusinessAPI.cs");
            Assert.Contains("public static int GetBabyState(", src);
            Assert.Contains("public static GameObject? SpawnBaby(int state, Vector3 position)", src);
            Assert.Contains("public static bool Wiggle(", src);
        }

        [Fact]
        public void Docs_name_the_calls_and_the_rule()
        {
            foreach (var file in new[] { "API.md" })
            {
                var md = Read(file);
                Assert.Contains("GetBabyState", md);
                Assert.Contains("SpawnBaby", md);
                Assert.Contains("Wiggle", md);
                Assert.Contains("babies never produce a lost notice", md, System.StringComparison.OrdinalIgnoreCase);
            }
            Assert.Contains("babies never produce a lost notice", Read("CHANGELOG.md"));
            Assert.Contains("babies never produce a lost notice", Read("docs/DEVLOG.md"));
        }

        [Fact]
        public void Takeoff_passes_the_baby_flag_and_the_notice_has_one_call_site()
        {
            var sync = Read("src/Slimes/SlimeNetworkSync.cs");
            Assert.Contains("HoldRules.AtTakeoff(HoldKind, InShipBounds(transform.position), GetComponent<BusinessGooAI>() == null)", sync);
            int calls = sync.Split(new[] { "LeftBehindClientRpc(" }, System.StringSplitOptions.None).Length - 1;
            Assert.Equal(2, calls); // the declaration and one call
        }
    }
}
