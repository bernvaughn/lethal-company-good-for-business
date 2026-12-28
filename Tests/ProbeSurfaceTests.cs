using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ProbeSurfaceTests
    {
        [Fact]
        public void SingleHitIsTheFloor()
        {
            Assert.Equal(0, ProbeSurface.Pick(new[] { 0.5f }, 0f));
            Assert.Equal(-1, ProbeSurface.Pick(System.Array.Empty<float>(), 0f));
        }

        [Fact]
        public void AwningAboveTheFloorPicksTheFloor()
        {
            // An awning 3 m up and the dock under it: the awning is far from the dock height.
            var ys = new[] { 3.0f, -1.6f };
            Assert.Equal(1, ProbeSurface.Pick(ys, -1.5f));
        }

        [Fact]
        public void LowCeilingUnderOneMeterPicksTheHigherSurface()
        {
            // A rail 0.5 m over the floor: the floor has no headroom, the rail does.
            var ys = new[] { 0.5f, 0.0f };
            Assert.Equal(0, ProbeSurface.Pick(ys, 0f));
        }

        [Fact]
        public void RoofFarAboveIsNotPickedWhenFloorHasHeadroom()
        {
            var ys = new[] { 9f, 0f };
            Assert.Equal(1, ProbeSurface.Pick(ys, 0f));
        }

        [Fact]
        public void NothingStandableFallsBackToTheHighest()
        {
            // Two hits 0.3 m apart: the lower one is covered, the upper one stands.
            var ys = new[] { 0.3f, 0f };
            Assert.Equal(0, ProbeSurface.Pick(ys, 0f));
        }
    }
}
