using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BugLootTests
    {
        private static bool Take(bool enabled = true, bool ship = false, bool elevator = false, bool grown = false, bool captured = false)
            => BugLoot.CanTake(enabled, ship, elevator, grown, captured);

        [Fact] public void Free_baby_outside_or_inside_is_loot() => Assert.True(Take());
        [Fact] public void Disabled_option_is_never_loot() => Assert.False(Take(enabled: false));
        [Fact] public void Ship_room_is_safe() => Assert.False(Take(ship: true));
        [Fact] public void Elevator_is_safe() => Assert.False(Take(elevator: true));
        [Fact] public void Grown_is_never_loot() => Assert.False(Take(grown: true));
        [Fact] public void Captured_is_never_loot() => Assert.False(Take(captured: true));
    }
}
