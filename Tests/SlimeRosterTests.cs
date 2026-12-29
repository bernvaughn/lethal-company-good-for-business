using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeRosterTests
    {
        private static SlimeRow Baby() => new SlimeRow { Kind = SlimeType.Equipment, Grown = false, Fed = 120, FedGoal = 300, Place = SlimePlace.Ship };
        private static SlimeRow Grown() => new SlimeRow { Kind = SlimeType.BeeLover, Grown = true, Stage = 1, MaxStage = 3, Health = 60, MaxHealth = 100, Fed = 450, FedGoal = 800, Place = SlimePlace.Facility };
        private static SlimeRow TooBig() => new SlimeRow { Kind = SlimeType.Scavenger, Grown = true, TooBig = true, Stage = 3, MaxStage = 3, Health = 100, MaxHealth = 100, Fed = 1600, FedGoal = 1600, Place = SlimePlace.Deck };

        [Fact]
        public void BabyRow()
        {
            Assert.Equal("Equipment Slime - baby - ship\n  size 0 of 4, fed 120 / 300\n  health -", SlimeRoster.RowText(Baby()));
        }

        [Fact]
        public void GrownRow()
        {
            Assert.Equal("Bee Lover Slime - grown - facility\n  size 2 of 4, fed 450 / 800\n  health [######----] 60/100", SlimeRoster.RowText(Grown()));
        }

        [Fact]
        public void TooBigRowIsFullAtTopStage()
        {
            Assert.Equal("Scavenger Slime - too big - deck\n  size 4 of 4, fed 1600 / 1600 (full)\n  health [##########] 100/100", SlimeRoster.RowText(TooBig()));
        }

        [Fact]
        public void HealthBarEnds()
        {
            Assert.Equal("health [----------] 0/100", SlimeRoster.HealthBar(0, 100));
            Assert.Equal("health [##########] 100/100", SlimeRoster.HealthBar(100, 100));
            Assert.Equal("health [#---------] 1/100", SlimeRoster.HealthBar(1, 100));
            Assert.Equal("health [##########] 100/100", SlimeRoster.HealthBar(500, 100));
            Assert.Equal("health [##########] 99/100", SlimeRoster.HealthBar(99, 100));
            Assert.Equal("health -", SlimeRoster.HealthBar(5, 0));
        }

        [Fact]
        public void PlaceWords()
        {
            Assert.Equal("ship", SlimeRoster.PlaceWord(SlimePlace.Ship));
            Assert.Equal("deck", SlimeRoster.PlaceWord(SlimePlace.Deck));
            Assert.Equal("outside", SlimeRoster.PlaceWord(SlimePlace.Outside));
            Assert.Equal("facility", SlimeRoster.PlaceWord(SlimePlace.Facility));
            Assert.Equal("away", SlimeRoster.PlaceWord(SlimePlace.Away));
        }

        private const int MaxLine = 50; // each roster line stays under this many characters

        [Fact]
        public void EveryKindHasAShortLine()
        {
            foreach (var d in SlimeKindTable.All)
            foreach (var place in new[] { SlimePlace.Ship, SlimePlace.Facility, SlimePlace.Outside, SlimePlace.Deck, SlimePlace.Away })
            {
                var r = TooBig(); r.Kind = d.Kind; r.Place = place; r.Fed = 123456; r.FedGoal = 123456;
                foreach (var line in SlimeRoster.RowLines(r)) Assert.True(line.Length < MaxLine, line);
            }
        }

        [Fact]
        public void EmptyList()
        {
            Assert.Contains("No slimes yet.", SlimeRoster.ListText(new SlimeRow[0]));
        }

        [Fact]
        public void ListHasEveryRow()
        {
            var text = SlimeRoster.ListText(new[] { Baby(), Grown(), TooBig() });
            Assert.Contains("baby", text);
            Assert.Contains("grown", text);
            Assert.Contains("too big", text);
        }

        [Fact]
        public void DetailHasRowAndLore()
        {
            var text = SlimeRoster.DetailText(Grown(), "LORE");
            Assert.StartsWith(SlimeRoster.RowText(Grown()), text);
            Assert.EndsWith("LORE", text);
        }

        [Theory]
        [InlineData("slimes list", true)]
        [InlineData("  Slimes   LIST ", true)]
        [InlineData("slimes", false)]
        [InlineData("slimes lists", false)]
        [InlineData("", false)]
        public void RosterCommand(string typed, bool expected) => Assert.Equal(expected, SlimeRoster.ParsePage(typed) != null);

        [Fact]
        public void LoreListHasTheMenuEntry() => Assert.Contains("> SLIMES LIST", SlimeLore.ListText(SlimeLore.All, _ => true));

        private static System.Collections.Generic.List<SlimeRow> Many(int n)
        {
            var l = new System.Collections.Generic.List<SlimeRow>();
            for (int i = 0; i < n; i++) l.Add(new SlimeRow { Kind = SlimeType.Equipment, Fed = i, FedGoal = 300 });
            return l;
        }

        [Theory]
        [InlineData(0, 1, 0)]
        [InlineData(1, 1, 1)]
        [InlineData(SlimeRoster.PageSize, 1, SlimeRoster.PageSize)]
        [InlineData(SlimeRoster.PageSize + 1, 2, 1)]
        [InlineData(60, 60 / SlimeRoster.PageSize, SlimeRoster.PageSize)]
        public void PaginateSplitsAndKeepsOrder(int count, int pages, int lastSize)
        {
            var rows = Many(count);
            var result = SlimeRoster.Paginate(rows);
            Assert.Equal(pages, result.Count);
            Assert.Equal(pages, SlimeRoster.PageCount(count));
            Assert.Equal(lastSize, result[result.Count - 1].Length);
            Assert.Equal(rows, System.Linq.Enumerable.SelectMany(result, x => x));
        }

        [Fact]
        public void HeaderAndClamp()
        {
            Assert.Equal("No slimes yet.", SlimeRoster.PageHeader(1, 0));
            Assert.Equal("1 slime - page 1 of 1", SlimeRoster.PageHeader(1, 1));
            Assert.Equal("63 slimes - page 2 of 16", SlimeRoster.PageHeader(2, 63));
            Assert.Equal(1, SlimeRoster.ClampPage(0, 63));
            Assert.Equal(16, SlimeRoster.ClampPage(99, 63));
            Assert.Equal(1, SlimeRoster.ClampPage(5, 0));
        }

        [Theory]
        [InlineData("slimes list", 1)]
        [InlineData("slimes list 2", 2)]
        [InlineData(" SLIMES  LIST 3 ", 3)]
        [InlineData("slimes list 0", null)]
        [InlineData("slimes list x", null)]
        [InlineData("slimes list -1", null)]
        [InlineData("slimes lists", null)]
        [InlineData("slimes", null)]
        [InlineData(null, null)]
        public void ParsePage(string? typed, int? expected) => Assert.Equal(expected, SlimeRoster.ParsePage(typed));

        [Fact]
        public void ListTextShowsOnlyThePage()
        {
            var rows = Many(10);
            string text = SlimeRoster.ListText(rows, 2);
            Assert.Contains("10 slimes - page 2 of 3", text);
            Assert.Contains("fed 4 /", text);
            Assert.Contains("fed 7 /", text);
            Assert.DoesNotContain("fed 3 /", text);
            Assert.DoesNotContain("fed 8 /", text);
            Assert.Contains("slimes list 3 for the next page", text);
            Assert.Contains("slimes list 1 for the previous page", text);
        }
    }
}
