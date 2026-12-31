using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoStallMemoryTests
    {
        [Fact]
        public void AvoidsTheBlockedSegmentUntilTheNextLanding()
        {
            var memory = new CasinoStallMemory();
            memory.Note((2f, 0f), (6f, 0f));
            Assert.True(memory.RoutesThrough((0f, 0f), (4f, 0f), 1f));
            Assert.False(memory.RoutesThrough((0f, 2f), (4f, 2f), 1f));
            Assert.False(memory.RoutesThrough((0f, 0f), (-4f, 0f), 1f));
            memory.Clear();
            Assert.False(memory.RoutesThrough((0f, 0f), (4f, 0f), 1f));
        }

        [Fact]
        public void CanLeaveAStallInADifferentDirection()
        {
            var memory = new CasinoStallMemory();
            memory.Note((0f, 0f), (1f, 0f));
            Assert.True(memory.RoutesThrough((0f, 0f), (4f, 3f), 1f));
            Assert.False(memory.RoutesThrough((0f, 0f), (3f, 4f), 1f));
            Assert.False(memory.RoutesThrough((0f, 0f), (-4f, 0f), 1f));
        }
    }
}
