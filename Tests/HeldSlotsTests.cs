using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HeldSlotsTests
    {
        private sealed class Item { }

        [Fact]
        public void Find_UtilityOnly_Is50()
        {
            var a = new Item(); var b = new Item();
            Assert.Equal(50, HeldSlots.Find(new Item?[] { a, null, null, null }, b, b));
        }

        [Fact]
        public void Find_PrefersItemSlots()
        {
            var a = new Item();
            Assert.Equal(1, HeldSlots.Find(new Item?[] { null, a, null }, a, a));
        }

        [Fact]
        public void Find_Absent_IsMinusOne()
        {
            Assert.Equal(-1, HeldSlots.Find(new Item?[] { new Item(), null }, new Item(), new Item()));
        }

        [Fact]
        public void Find_NullUtilityAndSlots()
        {
            var a = new Item();
            Assert.Equal(-1, HeldSlots.Find(new Item?[] { null, null }, null, a));
            Assert.Equal(-1, HeldSlots.Find<Item>(null, null, a));
        }

        [Fact]
        public void Label()
        {
            Assert.Equal("TAB", HeldSlots.Label(50));
            Assert.Equal("1", HeldSlots.Label(0));
            Assert.Equal("4", HeldSlots.Label(3));
            Assert.Equal("?", HeldSlots.Label(-1));
        }

        [Fact]
        public void WeightAfter_Clamps()
        {
            Assert.Equal(1f, HeldSlots.WeightAfter(1.2f, 1.5f));
            Assert.Equal(1.1f, HeldSlots.WeightAfter(1.3f, 1.2f), 3);
            Assert.Equal(10f, HeldSlots.WeightAfter(12f, 1f));
        }

        [Fact]
        public void NeedsWeightFix()
        {
            Assert.True(HeldSlots.NeedsWeightFix(1.4f, 1.4f, 1.4f));
            Assert.False(HeldSlots.NeedsWeightFix(1.4f, 1f, 1.4f));
            Assert.False(HeldSlots.NeedsWeightFix(1f, 1f, 1f));
        }

        [Fact]
        public void IsGhost()
        {
            Assert.True(HeldSlots.IsGhost(true, false));
            Assert.False(HeldSlots.IsGhost(true, true));
            Assert.False(HeldSlots.IsGhost(false, false));
        }
    }
}
