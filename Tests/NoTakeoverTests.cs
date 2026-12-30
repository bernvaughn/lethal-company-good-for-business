using System;
using System.IO;
using System.Linq;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The mod never steers, turns, animates or hits for a monster against a slime. Slimes are hurt only by the game's own attacks.</summary>
    public class NoTakeoverTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        private static string[] Sources() => Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories);

        [Fact]
        public void TakeoverFilesAreGone()
        {
            var names = Sources().Select(Path.GetFileName).ToArray();
            Assert.DoesNotContain("MonsterAttacks.cs", names);
            Assert.DoesNotContain("MonsterAttack.cs", names);
            Assert.DoesNotContain("OldBirdSlimePatch.cs", names);
            Assert.DoesNotContain("BusinessGooAI.MonsterAttack.cs", names);
        }

        [Theory]
        [InlineData("MonsterProfile")]
        [InlineData("AttackPhase")]
        [InlineData("TickOthers")]
        [InlineData("MonsterAttacks.Offer")]
        [InlineData("SetTargetedThreat")]
        [InlineData("ProfileFor")]
        public void RemovedEntryPointsDoNotReturn(string word)
        {
            foreach (var file in Sources())
                Assert.False(File.ReadAllText(file).Contains(word), $"{Path.GetFileName(file)} contains {word}");
        }

        [Theory]
        [InlineData("agent.Move(")]
        [InlineData("agent.isStopped")]
        [InlineData("creatureAnimator.SetTrigger")]
        [InlineData("SetDestinationToPosition")]
        public void MonsterMovementAndAnimationStaysInTheLureFiles(string call)
        {
            // The Distraction Slime lure and the Jpog Raptor lure are the only code that moves a monster, and they draw it to a lure, not to attack.
            var allowed = new[] { "BusinessGooAI.Distraction.cs", "JpogRaptor.cs" };
            foreach (var file in Sources().Where(f => !allowed.Contains(Path.GetFileName(f))))
                Assert.False(File.ReadAllText(file).Contains(call), $"{Path.GetFileName(file)} contains {call}");
        }

        [Theory]
        [InlineData("HarmlessCreatures")]
        [InlineData("MonstersThatIgnoreSlimes")]
        [InlineData("MonstersThatIgnoreTooBigSlimes")]
        public void RemovedSettingsAreNotBound(string key)
        {
            var text = File.ReadAllText(Path.Combine(Root(), "src", "Configuration", "PluginConfig.cs"));
            Assert.DoesNotContain("\"" + key + "\"", text);
            Assert.Contains("\"CreaturesNotHostileToPlayers\"", text);
        }
    }
}
