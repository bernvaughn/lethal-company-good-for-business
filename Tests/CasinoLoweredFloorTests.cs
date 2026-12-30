using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// The casino has a main floor (y -1.6) and a lowered floor (y -2.5), 0.9 m down. The walk data joins cells that rise at most
    /// <see cref="ProbeGrid.MaxStep"/> per metre. These tests document why a slime on the lowered floor needs a hop-out fallback.
    /// </summary>
    public class CasinoLoweredFloorTests
    {
        private const float Main = -1.6f, Lowered = -2.5f;

        // Main floor for x >= 6, lowered floor for x <= 3. The seed is on the main floor at x = 8.
        private static ProbeGrid Room(System.Func<int, float> floorAt) =>
            ProbeGrid.Build(20, 1f, 0f, 0f, 8f, 0f, (ix, iz) =>
            {
                if (ix < -2 || ix > 12 || iz < -6 || iz > 6) return default;
                return new ProbeCell { Hit = true, Y = floorAt(ix), NormalY = 1f };
            });

        [Fact]
        public void GentleStairsJoinTheLoweredFloorToTheDoorSide()
        {
            var g = Room(x => x >= 6 ? Main : x == 5 ? -1.9f : x == 4 ? -2.2f : Lowered);
            Assert.True(g.IsGroundAny(8f, 0f, Main, 0.5f));
            Assert.True(g.IsGroundAny(0f, 0f, Lowered, 0.5f));
        }

        [Fact]
        public void ASharpLedgeLeavesTheLoweredFloorAnIsland()
        {
            var g = Room(x => x >= 4 ? Main : Lowered);
            Assert.True(g.IsGroundAny(8f, 0f, Main, 0.5f));
            Assert.False(g.IsGroundAny(0f, 0f, Lowered, 0.5f));
        }
    }
}
