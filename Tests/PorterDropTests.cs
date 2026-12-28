using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterDropTests
    {
        [Fact]
        public void TargetIsTheFloorNeverTheCarryHeight()
        {
            var (start, target) = PorterDrop.Target(5f, 4.8f, 0f, 0.1f);
            Assert.Equal(5f, start);
            Assert.Equal(0.14f, target, 3);
        }

        [Fact]
        public void ALedgeSpotFallsBackToTheGroundUnderTheSlime()
        {
            Assert.Equal(0f, PorterDrop.FloorFor(2f, 0f));
            Assert.Equal(0.3f, PorterDrop.FloorFor(0.3f, 0f));
        }

        [Fact]
        public void AnItemHighAboveItsFloorIsStillInTheAir()
        {
            Assert.True(PorterDrop.StillInAir(3f, 0f, false));
            Assert.False(PorterDrop.StillInAir(3f, 0f, true));
            Assert.False(PorterDrop.StillInAir(0.2f, 0f, false));
        }
    }
}
