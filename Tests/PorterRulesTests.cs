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
        public void HeldBeforeScrapMayBeCarried() => Assert.True(PorterRules.MayCarry(Ok()));

        [Fact]
        public void DeliveredItemMayBeCarried()
        {
            var f = new PorterItemFacts { Name = "Flashlight", FromDropship = true };
            Assert.True(PorterRules.MayCarry(f));
        }

        [Fact]
        public void DeliveredNeverHeldItemIsCarriedEvenWithFactoryFlag()
            => Assert.True(PorterRules.MayCarry(new PorterItemFacts { Name = "Walkie-talkie", FromDropship = true, InFactory = true }));

        [Fact]
        public void HeldBeforeItemInFactoryIsRefused()
        {
            var f = new PorterItemFacts { Name = "Bottles", HasBeenHeld = true, InFactory = true };
            Assert.Equal("in the facility", PorterRules.LeftOutWhy(f));
            Assert.False(PorterRules.MayCarry(f));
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
            Assert.Equal(PorterRules.LeftOutWhy(f) == null, PorterRules.MayCarry(f));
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
        }

        [Fact]
        public void PlayerDroppedEggGoesToThePorterOnlyOutsideTheFacility()
        {
            var egg = Ok(); egg.Name = "Slime Egg"; egg.IsEgg = true;
            Assert.True(PorterRules.MayCarry(egg));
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
        public void AMonsterHoldsTheRunBackAndKeepsTheLoad()
        {
            var i = Base();
            i.CarriedCount = 1; i.MonsterNear = true;
            Assert.Equal(PorterAction.HoldBack, PorterRules.Decide(i));
            i.CarriedCount = 0;
            Assert.Equal(PorterAction.HoldBack, PorterRules.Decide(i));
        }

        [Fact]
        public void OnlyAHitDropsTheLoad()
        {
            var i = Base();
            i.CarriedCount = 1; i.Hit = true;
            Assert.Equal(PorterAction.DropAll, PorterRules.Decide(i));
            i = Base(); i.CarriedCount = 1; i.Hit = true; i.MonsterNear = true;
            Assert.Equal(PorterAction.DropAll, PorterRules.Decide(i));
            i = Base(); i.CarriedCount = 1; i.Fleeing = true;
            Assert.NotEqual(PorterAction.DropAll, PorterRules.Decide(i));
        }

        [Fact]
        public void RecallOrAShutDoorDropsTheLoad()
        {
            var i = Base(); i.CarriedCount = 1; i.RecallActive = true;
            Assert.Equal(PorterAction.DropAll, PorterRules.Decide(i));
            i = Base(); i.CarriedCount = 1; i.ShipOpen = false;
            Assert.Equal(PorterAction.DropAll, PorterRules.Decide(i));
        }

        [Fact]
        public void AboardOrGaveUpDoesNotHoldBack()
        {
            var i = Base(); i.CarriedCount = 1; i.MonsterNear = true; i.Aboard = true;
            Assert.NotEqual(PorterAction.HoldBack, PorterRules.Decide(i));
            i = Base(); i.CarriedCount = 1; i.MonsterNear = true; i.GaveUp = true;
            Assert.Equal(PorterAction.GoToShip, PorterRules.Decide(i));
        }

        private static readonly HashSet<string> None = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Ignoring = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Flowerman", "Puffer", "Stegosaurus" };
        private static readonly HashSet<string> IgnoringTooBig = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Baboon hawk" };
        private static readonly HashSet<string> Harmless = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Manticoil" };

        private static bool Hits(string name, bool dead = false, float d = 10f, float turn = 20f, bool tooBig = false)
            => PorterRules.Interrupts(name, dead, d, turn, tooBig, Ignoring, IgnoringTooBig, Harmless);

        [Fact]
        public void ARealThreatInsideTheDistanceInterrupts() => Assert.True(Hits("Baboon hawk"));

        [Fact]
        public void AHarmlessCreatureDoesNotInterrupt() => Assert.False(Hits("Manticoil"));

        [Theory]
        [InlineData("Flowerman")]
        [InlineData("Puffer")]
        public void AMonsterThatIgnoresSlimesDoesNotInterrupt(string name) => Assert.False(Hits(name));

        [Fact]
        public void ATooBigPorterIgnoresWhatIgnoresTooBigSlimes()
        {
            Assert.False(Hits("Baboon hawk", tooBig: true));
            Assert.True(Hits("Baboon hawk", tooBig: false));
        }

        [Fact]
        public void ATooFarOrDeadMonsterDoesNotInterrupt()
        {
            Assert.False(Hits("Baboon hawk", d: 20f));
            Assert.False(Hits("Baboon hawk", d: 35f));
            Assert.False(Hits("Baboon hawk", dead: true));
        }

        [Fact]
        public void TheStegosaurusAlwaysInterrupts() => Assert.True(Hits("Stegosaurus"));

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
    
        [Fact]
        public void DeliveredOutsideItem_IsTakenAgainUnlessFinished()
        {
            // The loop: a too-big Porter leaves the item outside the ship, and the next run took it again.
            var f = new PorterItemFacts { Name = "PotatoSeeds", FromDropship = true, InShipRoom = false };
            Assert.Null(PorterRules.LeftOutWhy(f));
            f.Finished = true;
            Assert.Equal("finished this landing", PorterRules.LeftOutWhy(f));
            Assert.False(PorterRules.MayCarry(f));
        }

        [Fact]
        public void Pile_SkipsFinishedItems()
        {
            int taken = 0;
            for (int n = 0; n < 4; n++)
                if (PorterRules.MayCarry(new PorterItemFacts { Name = "Item" + n, FromDropship = true, Finished = n == 0 })) taken++;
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
        [InlineData("cart", "in a container")]
        public void PlayerDropLocationsAreRefused(string kind, string why)
        {
            var f = new PorterItemFacts { Name = "Cup", HasBeenHeld = true };
            if (kind == "held") f.Held = true;
            if (kind == "ship") { f.InShipRoom = true; f.ShipMeters = 1.5f; }
            if (kind == "factory") f.InFactory = true;
            if (kind == "counter") f.OnCompanyCounter = true;
            if (kind == "cart") f.InContainer = true;
            Assert.Equal(why, PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void FlaggedDropshipItemOutsideTheShipIsCarried()
        {
            var f = new PorterItemFacts { Name = "Flashlight", FromDropship = true, FlaggedInShip = true, InShipRoom = false, ShipMeters = 20f };
            Assert.True(PorterRules.MayCarry(f));
            Assert.Null(PorterRules.LeftOutWhy(f));
        }

        [Fact]
        public void FlaggedPlayerDropOutsideTheShipIsCarried()
        {
            var f = new PorterItemFacts { Name = "Cup", HasBeenHeld = true, FlaggedInShip = true, InShipRoom = false, ShipMeters = 20f };
            Assert.True(PorterRules.MayCarry(f));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void UnflaggedItemInsideTheShipIsNotCarried(bool dropship)
        {
            var f = new PorterItemFacts { Name = "Cup", HasBeenHeld = true, FromDropship = dropship, FlaggedInShip = false, InShipRoom = true, ShipMeters = 2.5f };
            Assert.False(PorterRules.MayCarry(f));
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
            Assert.True(PorterRules.MayCarry(f));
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
