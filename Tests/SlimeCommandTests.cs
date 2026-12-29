using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeCommandTests
    {
        [Fact] public void EveryKind_OpensWithSlimeAndInfoSlime()
        {
            foreach (var e in SlimeLore.All)
            {
                Assert.Equal(e.Kind, SlimeCommand.Parse("slime " + e.Keyword)?.Kind);
                Assert.Equal(e.Kind, SlimeCommand.Parse("info slime " + e.Keyword)?.Kind);
                Assert.Equal(e.Kind, SlimeCommand.Parse("  SLIME   " + e.Keyword.ToUpperInvariant() + " ")?.Kind);
            }
        }

        [Theory]
        [InlineData("slime egg")]
        [InlineData("info slime egg")]
        [InlineData("slime eggs")]
        public void EggIsNotOurs(string typed) => Assert.Null(SlimeCommand.Parse(typed));

        [Theory]
        [InlineData("slime")]
        [InlineData("slime nonsense")]
        [InlineData("info slime")]
        public void NoKindOrUnknown_OpensTheList(string typed)
        {
            var r = SlimeCommand.Parse(typed);
            Assert.NotNull(r);
            Assert.True(r!.Value.IsList);
        }

        [Fact] public void SpacedKindAndSubmittedPageLine()
        {
            Assert.Equal(SlimeType.BeeLover, SlimeCommand.Parse("slime bee lover")?.Kind);
            Assert.Equal(SlimeType.Medic, SlimeCommand.Parse("> SLIME MEDIC  [no data]")?.Kind);
        }

        [Theory]
        [InlineData("medic")]
        [InlineData("scout")]
        [InlineData("info medic")]
        [InlineData("medicslime")]
        [InlineData("slimes")]
        [InlineData("slimes list")]
        [InlineData("buy medic bag")]
        [InlineData("scout regiment salute")]
        [InlineData("")]
        public void OtherLinesAreNotOurs(string typed) => Assert.Null(SlimeCommand.Parse(typed));

        // A small model of the game's start-of-word store match, and of an emote mod's prefix match.
        private static string? GameMatch(string typed, IEnumerable<string> words)
            => words.FirstOrDefault(w => w.StartsWith(typed, StringComparison.OrdinalIgnoreCase));

        [Theory]
        [InlineData("medic", "Medic Bag")]
        [InlineData("scout", "scoutregimentsalute")]
        public void SlimeCommandWinsOverStartOfWordMatches(string kind, string other)
        {
            var words = new[] { other };
            Assert.Equal(other, GameMatch(kind, words)); // the clash: the plain word goes to the other mod
            var r = SlimeCommand.Parse("slime " + kind);
            Assert.NotNull(r);
            Assert.Equal(SlimeLore.Find(kind)!.Kind, r!.Value.Kind);
            Assert.Null(GameMatch("slime " + kind, words)); // and nothing else matches the full command
        }
    }
}
