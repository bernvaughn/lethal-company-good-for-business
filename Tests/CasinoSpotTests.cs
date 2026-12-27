using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoSpotTests
    {
        private static float D((float x, float z) a, (float x, float z) b)
            => (float)System.Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        [Fact]
        public void PicksARingPointClearOfPlayerAndInteractPoint()
        {
            var game = (10f, 10f);
            var interact = (10f, 8.2f);
            var player = (10f, 8f);
            var cands = CasinoSpot.Candidates(game);
            var rng = new System.Random(3);
            for (int n = 0; n < 50; n++)
            {
                Assert.True(CasinoSpot.Pick(game, interact, player, cands, null!, 0.5f, rng, out var spot, out _));
                Assert.InRange(D(spot, game), 1.5f - 0.01f, 3f + 0.01f);
                Assert.True(D(spot, interact) >= 1.2f);
                Assert.True(D(spot, player) >= 1.2f);
            }
        }

        [Fact]
        public void FacesTheGame()
        {
            Assert.True(CasinoSpot.Pick((0f, 0f), null, null, new[] { (0f, -2f) }, null!, 0.5f, new System.Random(1), out _, out float yaw));
            Assert.Equal(0f, yaw, 2); // looking toward +z
            Assert.Equal(90f, CasinoSpot.YawToward((0f, 0f), (5f, 0f)), 2);
        }

        [Fact]
        public void StaysApartFromOtherSlimes()
        {
            var others = new[] { (0f, -2f, 0.5f) };
            Assert.False(CasinoSpot.Pick((0f, 0f), null, null, new[] { (0f, -2f) }, others, 0.5f, new System.Random(1), out _, out _));
        }

        [Fact]
        public void NoCandidateInTheRingFails()
        {
            Assert.False(CasinoSpot.Pick((0f, 0f), null, null, new[] { (0f, -0.5f), (0f, 9f) }, null!, 0.5f, new System.Random(1), out _, out _));
            Assert.False(CasinoSpot.Pick((0f, 0f), null, null, new (float x, float z)[0], null!, 0.5f, new System.Random(1), out _, out _));
        }
    }
}
