using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GorillaDrawTests
    {
        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(2, true)]
        [InlineData(3, true)]
        [InlineData(4, false)]
        [InlineData(5, false)]
        [InlineData(6, false)]
        public void ChasesPlayerByState(int state, bool chases) => Assert.Equal(chases, GorillaDraw.ChasesPlayer(state));

        [Fact]
        public void SettableUnlessHoldingTreeHoppingOrTamed()
        {
            Assert.Null(GorillaDraw.WhyNotSettable(2, false, false, false));
            Assert.Null(GorillaDraw.WhyNotSettable(5, false, false, false));
            Assert.Equal("holding a player", GorillaDraw.WhyNotSettable(3, false, false, false));
            Assert.Equal("holding a player", GorillaDraw.WhyNotSettable(0, true, false, false));
            Assert.Equal("in a tree hop", GorillaDraw.WhyNotSettable(0, false, true, false));
            Assert.Equal("tamed by a player", GorillaDraw.WhyNotSettable(0, false, false, true));
        }

        [Fact]
        public void PackIsTheOthersWithinFlatRange()
        {
            var others = new (float x, float z)[] { (10, 0), (54, 0), (56, 0), (0, -30), (100, 100) };
            Assert.Equal(new[] { 0, 1, 3 }, GorillaDraw.PackMembers((0, 0), others, 55f));
            Assert.Empty(GorillaDraw.PackMembers((0, 0), new (float x, float z)[0], 55f));
        }

        [Fact]
        public void LogLines()
        {
            Assert.Equal("Distraction Slime: draws Gorilla, pack of 3", GorillaDraw.Draws("Gorilla", 3));
            Assert.Equal("Distraction Slime: Gorilla: gorilla takes the slime as target", GorillaDraw.Takes("Gorilla"));
            Assert.Equal("Distraction Slime: Gorilla: target not settable: in a tree hop", GorillaDraw.NotSettable("Gorilla", "in a tree hop"));
        }
    }
}
