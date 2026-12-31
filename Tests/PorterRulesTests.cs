using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterRulesTests
    {
        private static PorterItemFacts Ok() => new PorterItemFacts { Name = "Bottles", HasBeenHeld = true };

        [Fact]
        public void HeldBeforeScrapMayBeCarried() => Assert.Null(PorterRules.LeftOutWhy(Ok()));

        [Fact]
        public void FreshDeliveryInACartStaysThere()
        {
            var f = new PorterItemFacts { Name = "Flashlight", FromDropship = true, HasParent = true, InContainer = true };
            Assert.Null(PorterRules.LeftOutWhy(f));
            f.InCart = true;
            Assert.Equal("in a shopping cart", PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void FreshlyDeliveredCartIsNeverCarried()
        {
            var f = new PorterItemFacts { Name = "shopping cart", FromDropship = true };
            Assert.Equal("never carried (shopping cart)", PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void DeliveredItemMayBeCarried()
        {
            var f = new PorterItemFacts { Name = "Flashlight", FromDropship = true };
            Assert.Null(PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void DeliveredNeverHeldItemIsCarriedEvenWithFactoryFlag()
            => Assert.Null(PorterRules.LeftOutWhy(new PorterItemFacts { Name = "Walkie-talkie", FromDropship = true, InFactory = true }));

        [Fact]
        public void HeldBeforeItemInFactoryIsRefused()
        {
            var f = new PorterItemFacts { Name = "Bottles", HasBeenHeld = true, InFactory = true };
            Assert.Equal("in the facility", PorterRules.LeftOutWhy(f));
            Assert.NotNull(PorterRules.LeftOutWhy(f));
        }

        [Theory]
        [InlineData("held")]
        [InlineData("held by a monster")]
        [InlineData("pocketed")]
        [InlineData("deactivated")]
        [InlineData("on a parent")]
        [InlineData("in a container")]
        [InlineData("in the ship (1.5 m from the ship)")]
        [InlineData("Scavenger's (body)")]
        [InlineData("slime")]
        [InlineData("never carried (Hive)")]
        [InlineData("Forager's (loose item)")]
        public void EachReasonIsNamed(string why)
        {
            var f = new PorterItemFacts { Name = "Bottles", HasBeenHeld = true };
            switch (why)
            {
                case "held": f.Held = true; break;
                case "held by a monster": f.HeldByEnemy = true; break;
                case "pocketed": f.Pocketed = true; break;
                case "deactivated": f.Deactivated = true; break;
                case "on a parent": f.HasParent = true; break;
                case "in a container": f.InContainer = true; break;
                case "in the ship (1.5 m from the ship)": f.InShipRoom = true; f.ShipMeters = 1.5f; break;
                case "Scavenger's (body)": f.IsBody = true; break;
                case "slime": f.IsSlime = true; break;
                case "never carried (Hive)": f.Name = "Hive"; break;
                case "Forager's (loose item)": f.HasBeenHeld = false; break;
            }
            Assert.Equal(why, PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void UntouchedScrapIsNeverCarried() => Assert.NotNull(PorterRules.LeftOutWhy(new PorterItemFacts { Name = "Bottles" }));

        [Theory]
        [InlineData("Hive")]
        [InlineData("hive")]
        [InlineData("Slimed Beehive")]
        [InlineData("Shopping Cart")]
        public void BeehivesAndTheCartAreNeverCarried(string name)
        {
            var f = Ok();
            f.Name = name;
            Assert.NotNull(PorterRules.LeftOutWhy(f));
            f.FromDropship = true;
            Assert.NotNull(PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void NothingHeldOrStoredIsCarried()
        {
            var f = Ok(); f.Held = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.HeldByEnemy = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.Pocketed = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.Deactivated = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.HasParent = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.InContainer = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.InShipRoom = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.InFactory = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.IsBody = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
            f = Ok(); f.IsSlime = true; Assert.NotNull(PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void PlayerDroppedEggGoesToThePorterOnlyOutsideTheFacility()
        {
            var egg = Ok(); egg.Name = "Slime Egg"; egg.IsEgg = true;
            Assert.Null(PorterRules.LeftOutWhy(egg));
            Assert.Equal("Porter pile: Slime Egg - in the pile", PorterRules.PileLine(egg.Name, PorterRules.LeftOutWhy(egg)));
            egg.InFactory = true;
            Assert.Equal("in the facility", PorterRules.LeftOutWhy(egg));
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


        [Fact]
        public void TheTimeLimitFitsA500MeterSuperJumpTrip()
        {
            Assert.Equal(600f, PorterRules.RunTimeoutSeconds(1000f));
            Assert.True(2f * (4f + SuperJumpArc.Duration(500f)) < PorterRules.RunTimeoutSeconds(500f));
        }

        [Fact]
        public void TheTimeLimitGrowsWithTheRouteAndIsClamped()
        {
            Assert.Equal(150f, PorterRules.RunTimeoutSeconds(0f));
            Assert.Equal(150f, PorterRules.RunTimeoutSeconds(30f));
            Assert.Equal(230f, PorterRules.RunTimeoutSeconds(50f));
            Assert.True(PorterRules.RunTimeoutSeconds(80f) > PorterRules.RunTimeoutSeconds(50f));
            Assert.Equal(600f, PorterRules.RunTimeoutSeconds(5000f));
        }

        [Fact]
        public void TheBlockerNamesTheCause()
        {
            Assert.Equal("no nav path to the goal", PorterRules.TimeoutBlocker(false, 5f, false));
            Assert.Equal("stuck (moved 0.4 m in 10 s)", PorterRules.TimeoutBlocker(true, 0.4f, false));
            Assert.Equal("slow route", PorterRules.TimeoutBlocker(true, 12f, false));
            Assert.Equal("hopping", PorterRules.TimeoutBlocker(true, 0f, true));
            Assert.Equal("stuck (moved 0.0 m in 10 s), last refusal BodyBlocked by Hull", PorterRules.TimeoutBlocker(true, 0f, false, "BodyBlocked", "Hull"));
            Assert.Equal("stuck (moved 0.0 m in 10 s), last refusal PathBlocked", PorterRules.TimeoutBlocker(true, 0f, false, "PathBlocked", ""));
        }

        [Fact]
        public void TheLogLinesAreStable()
        {
            Assert.Equal("holds back for Baboon hawk 12.5 m away (turn-back 20.0 m), keeps 2 item(s).", PorterRules.HoldLine("Baboon hawk", 12.5f, 20f, 2));
            Assert.Equal("was hit by Baboon hawk, dropped 2 item(s); they go back on the pile.", PorterRules.HitLine("Baboon hawk", 2));
            Assert.Equal("delivered 3 item(s) to the ship.", PorterRules.DeliveredLine(3));
            Assert.Equal("run ended (run timed out after 151.0 s, limit 150.0 s, route 40.0 m): at (1.0, 2.0), to the pile, goal (3.0, 4.0) 5.0 m away, blocker: slow route.",
                PorterRules.TimeoutLine(151f, 150f, 40f, 1f, 2f, "to the pile", 3f, 4f, 5f, "slow route"));
        }

        [Fact]
        public void DeliveredOutsideItem_IsTakenAgainUnlessFinished()
        {
            // The loop: a too-big Porter leaves the item outside the ship, and the next run took it again.
            var f = new PorterItemFacts { Name = "PotatoSeeds", FromDropship = true, InShipRoom = false };
            Assert.Null(PorterRules.LeftOutWhy(f));
            f.Finished = true;
            Assert.Equal("finished this landing", PorterRules.LeftOutWhy(f));
            Assert.NotNull(PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void Pile_SkipsFinishedItems()
        {
            int taken = 0;
            for (int n = 0; n < 4; n++)
                if (PorterRules.LeftOutWhy(new PorterItemFacts { Name = "Item" + n, FromDropship = true, Finished = n == 0 }) == null) taken++;
            Assert.Equal(3, taken);
        }

        [Fact]
        public void PlayerDropNeedsBothGuards()
        {
            Assert.False(PorterRules.PlayerDropReady(29.9f, 30f, 50f, 10f));
            Assert.False(PorterRules.PlayerDropReady(60f, 30f, 9.9f, 10f));
            Assert.True(PorterRules.PlayerDropReady(30f, 30f, 10f, 10f));
            Assert.True(PorterRules.PlayerDropReady(0f, 0f, 0f, 0f));
        }

        [Theory]
        [InlineData("held", "held")]
        [InlineData("ship", "in the ship (1.5 m from the ship)")]
        [InlineData("factory", "in the facility")]
        [InlineData("counter", "on the Company counter")]
        [InlineData("cart", "in a shopping cart")]
        public void PlayerDropLocationsAreRefused(string kind, string why)
        {
            var f = new PorterItemFacts { Name = "Cup", HasBeenHeld = true };
            if (kind == "held") f.Held = true;
            if (kind == "ship") { f.InShipRoom = true; f.ShipMeters = 1.5f; }
            if (kind == "factory") f.InFactory = true;
            if (kind == "counter") f.OnCompanyCounter = true;
            if (kind == "cart") f.InCart = true;
            Assert.Equal(why, PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void FlaggedDropshipItemOutsideTheShipIsCarried()
        {
            var f = new PorterItemFacts { Name = "Flashlight", FromDropship = true, FlaggedInShip = true, InShipRoom = false, ShipMeters = 20f };
            Assert.Null(PorterRules.LeftOutWhy(f));
            Assert.Null(PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void FlaggedPlayerDropOutsideTheShipIsCarried()
        {
            var f = new PorterItemFacts { Name = "Cup", HasBeenHeld = true, FlaggedInShip = true, InShipRoom = false, ShipMeters = 20f };
            Assert.Null(PorterRules.LeftOutWhy(f));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void UnflaggedItemInsideTheShipIsNotCarried(bool dropship)
        {
            var f = new PorterItemFacts { Name = "Cup", HasBeenHeld = true, FromDropship = dropship, FlaggedInShip = false, InShipRoom = true, ShipMeters = 2.5f };
            Assert.NotNull(PorterRules.LeftOutWhy(f));
            Assert.Equal("in the ship (2.5 m from the ship)", PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void PlayerDropOutdoorsMayBeCarriedAndNamesItsSource()
        {
            Assert.Null(PorterRules.LeftOutWhy(new PorterItemFacts { Name = "Cup", HasBeenHeld = true }));
            Assert.Equal("a player", PorterRules.SourceText(PorterItemSource.Player));
            Assert.Equal("a Porter", PorterRules.SourceText(PorterItemSource.Porter));
            Assert.Equal("the dropship", PorterRules.SourceText(PorterItemSource.Dropship));
        }

        [Fact] public void FreshDelivery_WithParentOrContainer_IsCarried_ButAHeldOneIsNot()
        {
            var f = new PorterItemFacts { Name = "Wheat Seeds", FromDropship = true, HasParent = true, InContainer = true };
            Assert.Null(PorterRules.LeftOutWhy(f));
            f.HasBeenHeld = true;
            Assert.Equal("on a parent", PorterRules.LeftOutWhy(f));
            f = new PorterItemFacts { Name = "Hacking Tool", FromDropship = true, InContainer = true, Held = true };
            Assert.Equal("held", PorterRules.LeftOutWhy(f));
        }

        [Fact] public void PileLine_NamesTheItemAndTheReason()
        {
            Assert.Equal("Porter pile: Wheat Seeds - in the pile", PorterRules.PileLine("Wheat Seeds", null));
            Assert.Equal("Porter pile: Wheat Seeds - not carried: held", PorterRules.PileLine("Wheat Seeds", "held"));
            Assert.Equal("Porter pile: Wheat Seeds - waits: carry limit 2", PorterRules.PileLine("Wheat Seeds", "waits: carry limit 2"));
        }
    }
}
