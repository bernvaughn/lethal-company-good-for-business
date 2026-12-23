using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DropTableTests
    {
        private static void AssertIsDefault(IReadOnlyList<DropEntry> e)
        {
            Assert.Same(DropTable.Default, e);
        }

        [Fact]
        public void DefaultJson_ParsesToDefaultValues()
        {
            Assert.True(DropTable.TryParse(DropTable.DefaultJson, out var e));
            Assert.Equal(DropTable.Default.Select(d => (d.Item, d.Weight)), e.Select(d => (d.Item, d.Weight)));
        }

        [Theory]
        [InlineData("not json")]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("{}")]
        [InlineData("[]")]
        [InlineData("[1]")]
        [InlineData("[{\"weight\":5}]")]
        [InlineData("[{\"item\":\"\",\"weight\":5}]")]
        [InlineData("[{\"item\":\"A\",\"weight\":\"5\"}]")]
        [InlineData("[{\"item\":\"A\",\"weight\":0}]")]
        [InlineData("[{\"item\":\"A\",\"weight\":-3}]")]
        [InlineData("[{\"item\":\"A\",\"weight\":99999999999}]")]
        [InlineData("[{\"item\":\"A\",\"weight\":1},{\"item\":\"B\"}]")]
        public void BadTable_FallsBackToDefault(string? json)
        {
            Assert.False(DropTable.TryParse(json, out _));
            AssertIsDefault(DropTable.ParseOrDefault(json));
        }

        [Fact]
        public void GoodCustomTable_IsUsed()
        {
            var e = DropTable.ParseOrDefault("[{\"item\":\"A\",\"weight\":2}]");
            Assert.Single(e);
            Assert.Equal("A", e[0].Item);
            Assert.Equal(2, e[0].Weight);
        }

        [Fact]
        public void Pick_NeverReturnsZeroWeightItem()
        {
            var entries = new[] { new DropEntry("Zero", 0), new DropEntry("A", 3), new DropEntry("Neg", -2), new DropEntry("B", 2) };
            for (int roll = 0; roll < 5; roll++)
            {
                var picked = DropTable.Pick(entries, n => { Assert.Equal(5, n); return roll; });
                Assert.NotEqual("Zero", picked);
                Assert.NotEqual("Neg", picked);
            }
        }

        [Fact]
        public void Pick_AllZero_ReturnsNull()
        {
            var entries = new[] { new DropEntry("A", 0), new DropEntry("B", 0) };
            Assert.Null(DropTable.Pick(entries, _ => 0));
            Assert.Null(DropTable.Pick(Array.Empty<DropEntry>(), _ => 0));
        }

        [Fact]
        public void Pick_CumulativeBoundaries()
        {
            var entries = new[] { new DropEntry("A", 3), new DropEntry("B", 2) };
            Assert.Equal("A", DropTable.Pick(entries, _ => 0));
            Assert.Equal("A", DropTable.Pick(entries, _ => 2));
            Assert.Equal("B", DropTable.Pick(entries, _ => 3));
            Assert.Equal("B", DropTable.Pick(entries, _ => 4));
        }

        [Fact]
        public void Pick_HugeWeights_DoNotOverflow()
        {
            var entries = new[] { new DropEntry("A", int.MaxValue), new DropEntry("B", int.MaxValue) };
            Assert.Equal("A", DropTable.Pick(entries, n => { Assert.Equal(int.MaxValue, n); return 0; }));
        }
    }
}
