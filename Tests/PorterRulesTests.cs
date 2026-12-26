using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterRulesTests
    {
        private static PorterItemFacts Ok() => new PorterItemFacts { Name = "Bottles", HasBeenHeld = true };

        [Fact]
        public void HeldBeforeScrapMayBeCarried() => Assert.True(PorterRules.MayCarry(Ok()));

        [Fact]
        public void DeliveredItemMayBeCarried()
        {
            var f = new PorterItemFacts { Name = "Flashlight", FromDropship = true };
            Assert.True(PorterRules.MayCarry(f));
        }

        [Fact]
        public void UntouchedScrapIsNeverCarried() => Assert.False(PorterRules.MayCarry(new PorterItemFacts { Name = "Bottles" }));

        [Theory]
        [InlineData("Hive")]
        [InlineData("hive")]
        [InlineData("Slimed Beehive")]
        [InlineData("Shopping Cart")]
        public void BeehivesAndTheCartAreNeverCarried(string name)
        {
            var f = Ok();
            f.Name = name;
            Assert.False(PorterRules.MayCarry(f));
            f.FromDropship = true;
            Assert.False(PorterRules.MayCarry(f));
        }

        [Fact]
        public void NothingHeldOrStoredIsCarried()
        {
            var f = Ok(); f.Held = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.HeldByEnemy = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.Pocketed = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.Deactivated = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.HasParent = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.InContainer = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.InShipRoom = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.InFactory = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.IsBody = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.IsSlime = true; Assert.False(PorterRules.MayCarry(f));
            f = Ok(); f.IsEgg = true; Assert.False(PorterRules.MayCarry(f));
        }

        [Theory]
        [InlineData(0, 2)]
        [InlineData(1, 3)]
        [InlineData(2, 5)]
        [InlineData(3, 8)]
        [InlineData(9, 8)]
        public void CarryCountFollowsTheStage(int stage, int want)
            => Assert.Equal(want, PorterRules.CarryCountFor(PorterRules.DefaultCarryCounts, stage));

        [Fact]
        public void BadCarryListUsesTheDefaultAndShortListFillsFromIt()
        {
            Assert.Equal(5, PorterRules.CarryCountFor("x,y", 2));
            Assert.Equal(7, PorterRules.CarryCountFor("7", 0));
            Assert.Equal(8, PorterRules.CarryCountFor("7", 3));
            Assert.Equal(2, PorterRules.CarryCountFor("500", 0)); // out of range: the default list
        }

        [Fact]
        public void CartRoomObeysCountWeightAndTheHardCap()
        {
            Assert.Equal(4, PorterRules.CartRoom(2, 6, 0f, 0f, 0f, true, false));
            Assert.Equal(0, PorterRules.CartRoom(6, 6, 0f, 0f, 0f, true, false));
            Assert.Equal(3, PorterRules.CartRoom(0, 99, 10f, 40f, 10f, true, true));
            Assert.Equal(PorterRules.MaxCarry - 28, PorterRules.CartRoom(28, 999, 0f, 0f, 0f, false, false));
            Assert.Equal(0, PorterRules.CartRoom(0, 0, 0f, 0f, 0f, true, false));
        }

        [Fact]
        public void CarrySlotsDifferAndStayInTheBody()
        {
            var seen = new System.Collections.Generic.HashSet<(float, float, float)>();
            for (int i = 0; i < 8; i++)
            {
                var s = PorterRules.CarrySlot(i, 8);
                Assert.True(seen.Add(s));
                Assert.InRange(s.x, -0.5f, 0.5f);
                Assert.InRange(s.z, -0.5f, 0.5f);
                Assert.InRange(s.y, 0.4f, 1.2f);
            }
        }

        private static PorterInput Base() => new PorterInput { Enabled = true, ShipOpen = true, CarryLimit = 2, PileCount = 3 };

        [Fact]
        public void GoesToAPileThenLoadsThenGoesToTheShip()
        {
            var i = Base();
            Assert.Equal(PorterAction.GoToPile, PorterRules.Decide(i));
            i.AtPile = true;
            Assert.Equal(PorterAction.Load, PorterRules.Decide(i));
            i.CarriedCount = 2; i.AtPile = false;
            Assert.Equal(PorterAction.GoToShip, PorterRules.Decide(i));
            i.AtShip = true;
            Assert.Equal(PorterAction.Drop, PorterRules.Decide(i));
        }

        [Fact]
        public void AMonsterOrFleeingDropsEverything()
        {
            var i = Base();
            i.CarriedCount = 1; i.MonsterNear = true;
            Assert.Equal(PorterAction.DropAll, PorterRules.Decide(i));
            i = Base(); i.CarriedCount = 1; i.Fleeing = true;
            Assert.Equal(PorterAction.DropAll, PorterRules.Decide(i));
            i = Base(); i.MonsterNear = true;
            Assert.Equal(PorterAction.None, PorterRules.Decide(i));
        }

        [Fact]
        public void ATooBigPorterEatsATrapAndAGrownOneRefuses()
        {
            var i = Base(); i.TrapNear = true; i.TooBig = true;
            Assert.Equal(PorterAction.Eat, PorterRules.Decide(i));
            i.TooBig = false;
            Assert.Equal(PorterAction.Refuse, PorterRules.Decide(i));
        }

        [Fact]
        public void OffOrClosedDoesNothing()
        {
            var i = Base(); i.Enabled = false;
            Assert.Equal(PorterAction.None, PorterRules.Decide(i));
            i = Base(); i.ShipOpen = false;
            Assert.Equal(PorterAction.None, PorterRules.Decide(i));
        }
    }
}
