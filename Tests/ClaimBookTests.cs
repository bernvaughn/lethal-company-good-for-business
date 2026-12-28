using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ClaimBookTests
    {
        private sealed class Item { }

        [Fact]
        public void AnotherOwnerCannotTakeOrReleaseAClaim()
        {
            var book = new ClaimBook<Item>();
            var a = new Item();
            Assert.True(book.TryClaim(1, a));
            Assert.False(book.TryClaim(2, a));
            Assert.False(book.Release(2, a));
            Assert.Equal(1, book.HolderOf(a));
            Assert.True(book.Release(1, a));
            Assert.Equal(0, book.HolderOf(a));
        }

        [Fact]
        public void ReleaseAllFreesOnlyThisOwner()
        {
            var book = new ClaimBook<Item>();
            var a = new Item(); var b = new Item();
            book.TryClaim(1, a); book.TryClaim(2, b);
            Assert.Equal(1, book.ReleaseAll(1));
            Assert.Equal(0, book.HolderOf(a));
            Assert.Equal(2, book.HolderOf(b));
        }

        [Fact]
        public void IdleScanDoesNotDropAnotherOwnersClaim()
        {
            // The old bug: an idle Porter freed every item of its last scan, including ones another Porter claimed since.
            var book = new ClaimBook<Item>();
            var a = new Item();
            book.TryClaim(2, a);
            book.ReleaseAll(1); // Porter 1 starts a scan with nothing claimed
            Assert.Equal(2, book.HolderOf(a));
        }

        [Fact]
        public void SweepFreesClaimsOfOwnersNotOnARun()
        {
            var book = new ClaimBook<Item>();
            var a = new Item(); var b = new Item();
            book.TryClaim(1, a); book.TryClaim(2, b);
            Assert.Equal(1, book.Sweep(o => o == 2));
            Assert.Equal(0, book.HolderOf(a));
            Assert.Equal(2, book.HolderOf(b));
        }
    }
}
