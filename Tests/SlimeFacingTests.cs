using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeFacingTests
    {
        [Theory]
        [InlineData(true, false, 5f, FaceTarget.Hop)]
        [InlineData(false, true, 0.3f, FaceTarget.Hop)]
        [InlineData(false, true, 3f, FaceTarget.Hop)]
        [InlineData(false, false, 0.1f, FaceTarget.Hop)]
        [InlineData(false, false, 0.3f, FaceTarget.Hop)]
        [InlineData(false, false, 0.499f, FaceTarget.Hop)]
        [InlineData(false, false, 0.5f, FaceTarget.Player)]
        [InlineData(false, false, 5f, FaceTarget.Player)]
        public void OnlySettledSlimesLookForPlayers(bool hopping, bool onTrip, float seconds, FaceTarget expected)
        {
            Assert.Equal(expected, SlimeFacing.Choose(hopping, onTrip, seconds, false, false));
        }

        [Theory]
        [InlineData(true, true, true, FaceTarget.Monster)]
        [InlineData(false, false, true, FaceTarget.Monster)]
        [InlineData(true, true, false, FaceTarget.Hop)]
        [InlineData(false, true, false, FaceTarget.Casino)]
        [InlineData(false, false, false, FaceTarget.Casino)]
        public void MonsterLungeBeatsHopAndHopBeatsCasino(bool hopping, bool onTrip, bool lunge, FaceTarget expected)
        {
            Assert.Equal(expected, SlimeFacing.Choose(hopping, onTrip, 1f, lunge, casinoFacing: true));
        }
    }
}
