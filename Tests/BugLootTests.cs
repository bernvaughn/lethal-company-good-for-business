using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BugLootTests
    {
        private static bool Take(bool enabled = true, bool ship = false, bool elevator = false, bool grown = false, bool captured = false)
            => BugLoot.CanTake(enabled, ship, elevator, grown, captured);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void NestBabyIsHoardedButNeverSearchedFor(bool enabled)
        {
            Assert.Equal((true, false), BugLoot.State(enabled, false, false, false, false, true));
            Assert.Equal((enabled, enabled), BugLoot.State(enabled, false, false, false, false, false));
        }

        [Theory]
        [InlineData(true, false, false, false)]
        [InlineData(false, true, false, false)]
        [InlineData(false, false, true, false)]
        [InlineData(false, false, false, true)]
        public void NestDoesNotOverrideProtection(bool ship, bool elevator, bool grown, bool captured)
            => Assert.Equal((false, false), BugLoot.State(true, ship, elevator, grown, captured, true));

        [Fact] public void Free_baby_outside_or_inside_is_loot() => Assert.True(Take());
        [Fact] public void Disabled_option_is_never_loot() => Assert.False(Take(enabled: false));
        [Fact] public void Ship_room_is_safe() => Assert.False(Take(ship: true));
        [Fact] public void Elevator_is_safe() => Assert.False(Take(elevator: true));
        [Fact] public void Grown_is_never_loot() => Assert.False(Take(grown: true));
        [Fact] public void Captured_is_never_loot() => Assert.False(Take(captured: true));
    }
}
