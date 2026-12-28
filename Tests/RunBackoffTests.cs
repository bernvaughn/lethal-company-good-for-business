using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class RunBackoffTests
    {
        [Theory]
        [InlineData(0, 0f)]
        [InlineData(1, 20f)]
        [InlineData(2, 40f)]
        [InlineData(3, 80f)]
        [InlineData(4, 160f)]
        [InlineData(5, 180f)]
        [InlineData(9, 180f)]
        public void WaitGrowsToTheCap(int streak, float seconds) => Assert.Equal(seconds, RunBackoff.Seconds(streak));

        [Fact]
        public void BlocksOnlyWhileTheWaitRunsForTheSameItems()
        {
            var failed = new HashSet<int> { 1, 2 };
            Assert.True(RunBackoff.Blocks(10f, 30f, new[] { 1, 2 }, failed));
            Assert.True(RunBackoff.Blocks(10f, 30f, new[] { 2 }, failed));
            Assert.False(RunBackoff.Blocks(30f, 30f, new[] { 1, 2 }, failed));
        }

        [Fact]
        public void ANewItemLiftsTheWait() => Assert.False(RunBackoff.Blocks(10f, 30f, new[] { 1, 3 }, new HashSet<int> { 1, 2 }));

        [Fact]
        public void EmptyPileDoesNotBlock() => Assert.False(RunBackoff.Blocks(10f, 30f, new int[0], new HashSet<int> { 1 }));
    }
}
