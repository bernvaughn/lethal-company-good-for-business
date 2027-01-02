using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeLoreTests
    {
        [Fact] public void ScavengerTextShowsTheNewRanges()
        {
            var text = SlimeLore.ForKind(SlimeType.Scavenger)!.Text();
            Assert.Contains("350 m", text);
            Assert.Contains("500 m", text);
        }

        [Fact] public void PorterDescribesThePackAndKeepsTheClassicHandle()
        {
            var entry = SlimeLore.ForKind(SlimeType.Porter)!;
            Assert.Contains("backpack", entry.Text());
            Assert.Contains("pocket", entry.Text());
            Assert.Contains("handle", entry.Text(SlimeLore.Defaults, classic: true));
            Assert.Contains("packs your scrap", HatchNotice.Body(SlimeType.Porter));
        }

        [Fact]
        public void CasinoMentionsTheTuxInLoreAndOnHatching()
        {
            Assert.Contains("tux", SlimeLore.ForKind(SlimeType.Casino)!.Baby);
            Assert.Contains("tux", SlimeLore.HatchLine(SlimeType.Casino));
            Assert.DoesNotContain("tux", SlimeLore.ClassicBaby[SlimeType.Casino]);
        }

        [Fact] public void EveryKind_HasCompleteRow()
        {
            foreach (var def in SlimeKindTable.All)
            {
                var e = SlimeLore.ForKind(def.Kind);
                Assert.True(e != null, "No lore row for " + def.Name);
                Assert.False(string.IsNullOrWhiteSpace(e!.Baby), def.Name + " Baby");
                Assert.False(string.IsNullOrWhiteSpace(e.Grown), def.Name + " Grown");
                Assert.False(string.IsNullOrWhiteSpace(e.TooBig), def.Name + " Too big");
            }
        }

        [Fact] public void Keywords_AreUniqueLowerOneWord()
        {
            var words = SlimeLore.All.Select(e => e.Keyword).ToList();
            Assert.Equal(words.Count, words.Distinct().Count());
            foreach (var w in words)
            {
                Assert.Equal(w.ToLowerInvariant(), w);
                Assert.DoesNotContain(" ", w);
                Assert.NotEqual(SlimeLore.ListKeyword, w);
                Assert.NotEqual(SlimeCommand.Word, w);
            }
        }

        [Fact] public void EveryKey_HasDefault_AndFillLeavesNoBrace()
        {
            foreach (var e in SlimeLore.All)
            {
                foreach (var key in SlimeLore.KeysIn(e.Baby + e.Grown + e.TooBig))
                    Assert.True(SlimeLore.Defaults.ContainsKey(key), e.Title + " uses unknown key " + key);
                Assert.DoesNotContain("{", e.Text());
            }
        }

        private const int MaxWords = 120;

        private static int WordCount(string text) => text.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

        [Fact] public void FilledEntry_IsAtMost120Words()
        {
            foreach (var e in SlimeLore.All)
                Assert.True(WordCount(e.Text()) <= MaxWords, e.Title + " has " + WordCount(e.Text()) + " words");
        }

        [Fact] public void Fill_UsesLiveValue_ElseDefault()
        {
            var e = SlimeLore.ForKind(SlimeType.Medic)!;
            Assert.Contains("heals 55 health", e.Text(new System.Collections.Generic.Dictionary<string, string> { ["BiteHeal"] = "55" }));
            Assert.Contains("heals 20 health", e.Text());
            Assert.Contains("3 health a bite", SlimeLore.ForKind(SlimeType.Medic)!.Text());
        }

        [Fact] public void Scans_RoundTrip_AndSkipUnknown()
        {
            var text = SlimeLore.WriteScans(new[] { SlimeType.Medic, SlimeType.Rescue, SlimeType.Medic });
            Assert.Equal(new[] { SlimeType.Medic, SlimeType.Rescue }, SlimeLore.ReadScans(text));
            Assert.Equal(new[] { SlimeType.Scout }, SlimeLore.ReadScans("Nonsense,Scout,99,"));
            Assert.Empty(SlimeLore.ReadScans(null));
        }

        [Fact] public void ListText_NamesEveryKindAndKeyword()
        {
            var text = SlimeLore.ListText(SlimeLore.All, e => e.Kind == SlimeType.Medic);
            foreach (var e in SlimeLore.All)
            {
                Assert.Contains("> SLIME " + e.Keyword.ToUpperInvariant(), text);
            }
            Assert.Contains("[no data]", text);
            Assert.Contains("slime <kind>", text);
            Assert.Contains("baby Maneater", text);
        }
    }
}
