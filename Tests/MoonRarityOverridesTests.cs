using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MoonRarityOverridesTests
    {
        private static List<KeyValuePair<string, int>> P(string? s, out List<string> w)
        {
            w = new List<string>();
            return MoonRarityOverrides.Parse(s, w);
        }

        [Fact]
        public void GoodString()
        {
            var r = P("Titan:40,Rend:0,Vertigo:25", out var w);
            Assert.Empty(w);
            Assert.Equal(3, r.Count);
            Assert.Equal(new KeyValuePair<string, int>("Titan", 40), r[0]);
            Assert.Equal(new KeyValuePair<string, int>("Vertigo", 25), r[2]);
        }

        [Fact]
        public void SpacesAreTrimmed()
        {
            var r = P("  Titan : 40 ,  Rend:5 ", out var w);
            Assert.Empty(w);
            Assert.Equal(2, r.Count);
            Assert.Equal("Titan", r[0].Key);
            Assert.Equal(40, r[0].Value);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void EmptyGivesNothing(string? s)
        {
            var r = P(s, out var w);
            Assert.Empty(r);
            Assert.Empty(w);
        }

        [Theory]
        [InlineData("Titan")]
        [InlineData(":5")]
        [InlineData("Titan:abc")]
        [InlineData("Titan:1.5")]
        [InlineData("Titan:-3")]
        public void BadEntriesAreSkippedWithWarning(string entry)
        {
            var r = P("Rend:7," + entry, out var w);
            Assert.Single(r);
            Assert.Equal("Rend", r[0].Key);
            Assert.Single(w);
        }

        [Fact]
        public void DuplicateLastWins()
        {
            var r = P("Titan:1,titan:9", out var w);
            Assert.Single(r);
            Assert.Equal(9, r[0].Value);
            Assert.Single(w);
        }

        [Theory]
        [InlineData("Titan", "TitanLevel")]
        [InlineData("41 Experimentation", "ExperimentationLevel")]
        [InlineData("titanlevel", "titanlevel")]
        [InlineData("Vertigo", "VertigoLevel")]
        [InlineData("", "")]
        public void CanonicalName(string input, string expected)
        {
            Assert.Equal(expected, MoonRarityOverrides.CanonicalLevelName(input));
        }
    }
}
