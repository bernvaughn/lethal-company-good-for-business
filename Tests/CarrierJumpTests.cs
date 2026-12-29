using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CarrierJumpTests
    {
        [Theory]
        [InlineData(CarrierLeg.Fetch, "Large axle", "fetch")]
        [InlineData(CarrierLeg.CarryHome, "Slimed Beehive", "carry home")]
        [InlineData(CarrierLeg.Dropship, "dropship", "dropship")]
        [InlineData(CarrierLeg.Trap, "Turret", "trap")]
        [InlineData(CarrierLeg.Hive, "Beehive", "hive")]
        public void LogNamesTheLegAndTarget(CarrierLeg leg, string target, string action)
        {
            Assert.Equal(action + ", target " + target, CarrierJump.Reason(leg, target));
        }

        [Theory]
        [InlineData(CarrierLeg.Fetch)]
        [InlineData(CarrierLeg.Trap)]
        [InlineData(CarrierLeg.Hive)]
        public void OnlyTheOwnerCanJumpToAnExposedOutdoorTarget(CarrierLeg leg)
        {
            Assert.True(CarrierJump.CanStart(leg, true, false, 0, false));
            Assert.False(CarrierJump.CanStart(leg, false, false, 0, false));
            Assert.False(CarrierJump.CanStart(leg, true, true, 0, false));
            Assert.False(CarrierJump.CanStart(leg, true, false, 0, true));
        }

        [Fact]
        public void HomeRequiresCargoOutside()
        {
            Assert.True(CarrierJump.CanStart(CarrierLeg.CarryHome, false, false, 1, false));
            Assert.False(CarrierJump.CanStart(CarrierLeg.CarryHome, false, false, 0, false));
            Assert.False(CarrierJump.CanStart(CarrierLeg.CarryHome, false, false, 1, true));
        }

        [Theory]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, true)]
        public void ASecondCarrierCanClaimOnlyAfterBothRoutesFail(bool jumped, bool walk, bool available)
        {
            var claims = new ClaimBook<object>();
            var item = new object();
            Assert.True(claims.TryClaim(1, item));
            if (!CarrierJump.KeepClaim(jumped, walk)) claims.Release(1, item);
            Assert.Equal(available, claims.TryClaim(2, item));
        }
    }
}
