using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SqueezeTests
    {
        private static readonly List<(float x, float z, float r)> None = new List<(float x, float z, float r)>();

        [Fact]
        public void WideOpeningFits() =>
            Assert.Equal(SqueezeVerdict.Fits, Squeeze.Decide(true, true, true, false, false, false));

        [Fact]
        public void NarrowButPassableSqueezes() =>
            Assert.Equal(SqueezeVerdict.Squeeze, Squeeze.Decide(true, false, true, false, false, false));

        [Fact]
        public void TooNarrowEvenSqueezed() =>
            Assert.Equal(SqueezeVerdict.TooNarrow, Squeeze.Decide(true, false, false, false, false, false));

        [Fact]
        public void FarSideBlockedRefusesAlways() =>
            Assert.Equal(SqueezeVerdict.FarSideBlocked, Squeeze.Decide(false, false, true, false, false, false));

        [Fact]
        public void NoFreeSpotOnTheFarSideStaysOnThisSide() =>
            Assert.Equal(SqueezeVerdict.FarSideBlocked, Squeeze.Decide(true, false, true, false, false, false, false));

        [Fact]
        public void OccupiedOpeningWaits() =>
            Assert.Equal(SqueezeVerdict.Occupied, Squeeze.Decide(true, false, true, true, false, false));

        [Fact]
        public void TooBigNeverSqueezesExitDoor()
        {
            Assert.Equal(SqueezeVerdict.ExitDoor, Squeeze.Decide(true, false, true, false, true, true));
            Assert.Equal(SqueezeVerdict.Squeeze, Squeeze.Decide(true, false, true, false, true, false));
        }

        [Fact]
        public void SlimeInOpeningBlocksSegment()
        {
            var slimes = new List<(float x, float z, float r)> { (0.5f, 0.1f, 0.4f) };
            Assert.False(Squeeze.SegmentClear((0, 0), (1, 0), 0.2f, slimes));
            Assert.True(Squeeze.SegmentClear((0, 0), (1, 0), 0.2f, None));
            var far = new List<(float x, float z, float r)> { (0.5f, 2f, 0.4f) };
            Assert.True(Squeeze.SegmentClear((0, 0), (1, 0), 0.2f, far));
        }

        [Fact]
        public void ClaimHoldsOpeningUntilExpiry()
        {
            var claims = new OpeningClaims();
            Assert.True(claims.TryClaim(1, 5f, 5f, 0f, 1.6f));
            Assert.True(claims.IsBusy(2, 5.5f, 5f, 1f));
            Assert.False(claims.TryClaim(2, 5.5f, 5f, 1f, 1.6f));
            Assert.True(claims.TryClaim(1, 5f, 5f, 1f, 1.6f)); // the owner may claim again
            Assert.False(claims.IsBusy(2, 5.5f, 5f, 3f));
            Assert.False(claims.IsBusy(2, 20f, 5f, 0.5f)); // another opening
        }

        [Fact]
        public void ExitDoorPlaneCrossing()
        {
            Assert.True(Squeeze.CrossesLine((-1, 0), (1, 0), (0, -1), (0, 1), 0f));
            Assert.False(Squeeze.CrossesLine((-1, 3), (1, 3), (0, -1), (0, 1), 0f));
        }

        [Fact]
        public void FloorJumpSpotWidthUsesFactor()
        {
            Assert.Equal(1f, Squeeze.MinSpotWidth(0.5f, 1f), 5);
            Assert.Equal(0.33f, Squeeze.MinSpotWidth(0.5f, 0.33f), 5);
            Assert.Equal(0.25f, Squeeze.ArcRadius(0.5f, 1f), 5);
            Assert.Equal(0.165f, Squeeze.ArcRadius(0.5f, 0.33f), 5);
        }
    
        [Fact]
        public void NeededOpeningMatchesBoxShare() =>
            Assert.Equal(2f * Squeeze.BoxShare * 1f * 0.89f, Squeeze.NeededOpening(1f, 0.89f), 4);

        [Fact]
        public void SlipNeedsTwoRefusalsAndAMeasuredOpening()
        {
            Assert.False(Squeeze.SlipAllowed(true, HopRefusal.PathBlocked, 0.6f, 1, true, 2f, 3f, true, true));
            Assert.True(Squeeze.SlipAllowed(true, HopRefusal.PathBlocked, 0.6f, 2, true, 2f, 3f, true, true));
            Assert.True(Squeeze.SlipAllowed(true, HopRefusal.BodyBlocked, 0.4f, 2, true, 2f, 3f, true, true));
            Assert.False(Squeeze.SlipAllowed(true, HopRefusal.PathBlocked, 0f, 5, true, 2f, 3f, true, true));
            Assert.False(Squeeze.SlipAllowed(false, HopRefusal.PathBlocked, 0.6f, 5, true, 2f, 3f, true, true));
            Assert.False(Squeeze.SlipAllowed(true, HopRefusal.OtherSlime, 0.6f, 5, true, 2f, 3f, true, true));
            Assert.False(Squeeze.SlipAllowed(true, HopRefusal.PathBlocked, 0.6f, 2, false, 2f, 3f, true, true));
            Assert.False(Squeeze.SlipAllowed(true, HopRefusal.PathBlocked, 0.6f, 2, true, 5f, 3f, true, true));
            Assert.False(Squeeze.SlipAllowed(true, HopRefusal.PathBlocked, 0.6f, 2, true, 2f, 3f, false, true));
        }
    }
}
