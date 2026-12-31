using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ForageRulesTests
    {
        private static readonly ISet<string> None = new HashSet<string>();

        /// <summary>An untouched item lying still outdoors in range.</summary>
        private static PorterItemFacts Loose(string name = "Hoarding Bug Sample") => new PorterItemFacts { Name = name, InRange = true, AtRest = true, ShipMeters = 30f };

        [Fact]
        public void CookingIngredientOutdoorsIsForage() => Assert.Null(ForageRules.LeftOutWhy(Loose("Carrot"), None));

        [Fact]
        public void UntouchedScrapOutdoorsIsForage() => Assert.Null(ForageRules.LeftOutWhy(Loose("Gold Bar"), None));

        [Fact]
        public void ItemAMonsterDroppedIsForage()
        {
            var f = Loose("Flask");
            Assert.Null(ForageRules.LeftOutWhy(f, None));
        }

        [Fact]
        public void ForagerLeavesAPlayerDroppedEggForThePorter()
        {
            var egg = Loose("Slime Egg"); egg.IsEgg = true;
            Assert.Null(ForageRules.LeftOutWhy(egg, None));
            egg.HasBeenHeld = true;
            Assert.Equal("Porter's (a player held it)", ForageRules.LeftOutWhy(egg, None));
        }

        [Fact]
        public void EachExclusionHasItsReason()
        {
            void Check(System.Func<PorterItemFacts, PorterItemFacts> make, string reason)
                => Assert.Equal(reason, ForageRules.LeftOutWhy(make(Loose()), None));
            Check(f => { f.Finished = true; return f; }, "finished this landing");
            Check(f => { f.Held = true; return f; }, "held");
            Check(f => { f.HeldByEnemy = true; return f; }, "held by a monster");
            Check(f => { f.Pocketed = true; return f; }, "pocketed");
            Check(f => { f.Deactivated = true; return f; }, "deactivated");
            Check(f => { f.HasParent = true; return f; }, "on a parent");
            Check(f => { f.InCart = true; return f; }, "in a shopping cart");
            Check(f => { f.InContainer = true; return f; }, "in a container");
            Check(f => { f.InShipRoom = true; return f; }, "in the ship (30.0 m from the ship)");
            Check(f => { f.OnCompanyCounter = true; return f; }, "on the Company counter");
            Check(f => { f.InFactory = true; return f; }, "in the facility");
            Check(f => { f.IsBody = true; return f; }, "Scavenger's (body)");
            Check(f => { f.IsDeadSlime = true; return f; }, "Scavenger's (body)");
            Check(f => { f.IsSlime = true; return f; }, "slime");
            Check(f => { f.HasBeenHeld = true; return f; }, "Porter's (a player held it)");
            Check(f => { f.FromDropship = true; return f; }, "Porter's (from the dropship)");
            Check(f => { f.PorterDropped = true; return f; }, "Porter's (a Porter's cargo)");
            Check(f => { f.UnderRoof = true; return f; }, "not loose loot (never held, not scrap, under a roof)");
            Check(f => { f.InRange = false; return f; }, "out of range");
            Check(f => { f.AtRest = false; return f; }, "not at rest");
            Assert.Equal("worth 0", ForageRules.LeftOutWhy(Loose(), None, true));
        }

        [Theory]
        [InlineData("Hive")]
        [InlineData("Slimed Beehive")]
        [InlineData("Shopping Cart")]
        public void HivesAndTheCartAreNeverTaken(string name)
            => Assert.NotNull(ForageRules.LeftOutWhy(Loose(name), None));

        [Fact]
        public void NeverTakesMatchesByNameIgnoringCaseAndEdgeSpaces()
        {
            var never = SlimeCombat.ParseNames(" gold bar , Carrot");
            Assert.Equal("on NeverTakes", ForageRules.LeftOutWhy(Loose("Gold Bar"), never));
            Assert.Equal("on NeverTakes", ForageRules.LeftOutWhy(Loose("Carrot"), never));
            Assert.Null(ForageRules.LeftOutWhy(Loose("Gold Bars"), never));
        }

        [Fact]
        public void DefaultNeverTakesKeepsGoldBar()
        {
            var never = SlimeCombat.ParseNames(ForageRules.DefaultNeverTakes);
            Assert.Null(ForageRules.LeftOutWhy(Loose("Gold Bar"), never));
        }

        [Theory]
        [InlineData("Beer", false)]
        [InlineData("Beer", true)]
        [InlineData("Chips", false)]
        [InlineData("Chips", true)]
        [InlineData("Pipe", false)]
        [InlineData("Pipe", true)]
        public void CasinoItemsAreSkippedByTheDefaultListAndTakenWhenItIsEmpty(string name, bool inCasino)
        {
            var f = Loose(name); f.IsScrap = true; f.ScrapValue = 40; f.InCasino = inCasino;
            var never = SlimeCombat.ParseNames(ForageRules.DefaultNeverTakes);
            Assert.Equal("on NeverTakes", ForageRules.LeftOutWhy(f, never, true));
            Assert.Null(ForageRules.LeftOutWhy(f, SlimeCombat.ParseNames(""), false));
        }

        [Fact]
        public void ScrapInsideTheCasinoIsTaken()
        {
            var f = Loose("Brass bell"); f.IsScrap = true; f.ScrapValue = 30; f.InCasino = true;
            Assert.Null(ForageRules.LeftOutWhy(f, SlimeCombat.ParseNames(ForageRules.DefaultNeverTakes), true));
        }

        [Fact]
        public void GoldBarPrizeInsideTheCasinoIsTaken()
        {
            var f = Loose("Gold bar"); f.IsScrap = true; f.ScrapValue = 150; f.InCasino = true; f.UnderRoof = true;
            Assert.Null(ForageRules.LeftOutWhy(f, SlimeCombat.ParseNames(ForageRules.DefaultNeverTakes), true));
        }

        [Fact]
        public void NonScrapInTheCasinoIsNotJudgedByTheRoof()
        {
            var f = Loose("Carrot"); f.InCasino = true; f.UnderRoof = true;
            Assert.Null(ForageRules.LeftOutWhy(f, None));
        }

        [Fact]
        public void ZeroValueItemIsSkippedWithTheSettingOnAndTakenWithItOff()
        {
            var f = Loose("Flashlight");
            Assert.Equal("worth 0", ForageRules.LeftOutWhy(f, None, true));
            Assert.Null(ForageRules.LeftOutWhy(f, None, false));
            f.ScrapValue = 5;
            Assert.Null(ForageRules.LeftOutWhy(f, None, true));
        }

        [Fact]
        public void ZeroValueSlimeMadeItemAndEggAreTaken()
        {
            var made = Loose("Silk Bundle"); made.MadeBySlime = true;
            Assert.Null(ForageRules.LeftOutWhy(made, None, true));
            var egg = Loose("Slime Egg"); egg.IsEgg = true;
            Assert.Null(ForageRules.LeftOutWhy(egg, None, true));
        }

        [Fact]
        public void ZeroValueItemNotAtRestIsNotJudgedYet()
        {
            var f = Loose("Flashlight"); f.AtRest = false;
            Assert.Equal("not at rest", ForageRules.LeftOutWhy(f, None, true));
        }

        [Fact]
        public void LooseScrapOutsideIsTaken()
        {
            var f = Loose("Gold Bar"); f.IsScrap = true;
            Assert.Null(ForageRules.LeftOutWhy(f, SlimeCombat.ParseNames("Beer")));
        }

        [Fact]
        public void MonsterSampleOutsideIsTaken()
        {
            var f = Loose("Hoarding Bug Sample"); f.IsScrap = true;
            Assert.Null(ForageRules.LeftOutWhy(f, SlimeCombat.ParseNames("Beer")));
        }

        [Fact]
        public void ScrapUnderARoofIsStillTaken()
        {
            var f = Loose("Gold Bar"); f.IsScrap = true; f.UnderRoof = true;
            Assert.Null(ForageRules.LeftOutWhy(f, None));
        }

        [Fact]
        public void NonScrapNeverHeldIsSkippedUnderARoofAndTakenInTheOpen()
        {
            var f = Loose("Carrot");
            Assert.True(ForageRules.NeedsRoofCheck(f));
            Assert.Null(ForageRules.LeftOutWhy(f, None));
            f.UnderRoof = true;
            Assert.NotNull(ForageRules.LeftOutWhy(f, None));
        }

        [Fact]
        public void SlimeMadeItemUnderARoofIsTaken()
        {
            var f = Loose("Carrot"); f.MadeBySlime = true; f.UnderRoof = true;
            Assert.False(ForageRules.NeedsRoofCheck(f));
            Assert.Null(ForageRules.LeftOutWhy(f, None));
        }

        [Fact]
        public void ChipsBagOutsideTheCasinoIsTaken()
        {
            var f = Loose("Chips"); f.IsScrap = true; f.MadeBySlime = true;
            Assert.Null(ForageRules.LeftOutWhy(f, SlimeCombat.ParseNames("Beer")));
        }

        [Fact]
        public void PorterRulesIgnoreTheForagerOnlyFacts()
        {
            var plain = new PorterItemFacts { Name = "Gold Bar", HasBeenHeld = true };
            var marked = plain; marked.InCasino = true; marked.ScrapValue = 0; marked.UnderRoof = true; marked.IsScrap = true;
            Assert.Equal(PorterRules.LeftOutWhy(plain), PorterRules.LeftOutWhy(marked));
        }

        [Fact]
        public void SkipLineNamesItemAndReason() => Assert.Equal("skips Beer: on NeverTakes.", ForageRules.SkipLine("Beer", "on NeverTakes"));

        [Fact]
        public void ForageAndPorterItemsDoNotOverlap()
        {
            var forage = Loose("Carrot");
            Assert.Null(ForageRules.LeftOutWhy(forage, None));
            Assert.NotNull(PorterRules.LeftOutWhy(forage)); // never held, not delivered
            var held = forage; held.HasBeenHeld = true;
            Assert.Null(PorterRules.LeftOutWhy(held));
            Assert.NotNull(ForageRules.LeftOutWhy(held, None));
            var delivered = forage; delivered.FromDropship = true;
            Assert.Null(PorterRules.LeftOutWhy(delivered));
            Assert.NotNull(ForageRules.LeftOutWhy(delivered, None));
        }

        [Fact]
        public void RangeFollowsSize()
        {
            Assert.Equal(350f, ForageRules.DefaultRangeMeters);
            Assert.Equal(500f, ForageRules.DefaultRangeMetersTooBig);
            Assert.Equal(60f, ForageRules.RangeFor(false, 60f, 120f));
            Assert.Equal(120f, ForageRules.RangeFor(true, 60f, 120f));
        }

        [Fact]
        public void RestNeedsTwoSeconds()
        {
            Assert.False(ForageRules.AtRest(1.9f));
            Assert.True(ForageRules.AtRest(2f));
        }

        [Theory]
        [InlineData(0, false, 1)]
        [InlineData(2, false, 1)]
        [InlineData(3, false, 1)]
        [InlineData(0, true, 1)]
        [InlineData(1, true, 1)]
        [InlineData(2, true, 3)]
        [InlineData(3, true, 6)]
        public void CarryCounts(int stage, bool tooBig, int expected)
            => Assert.Equal(expected, ForageRules.CarryCountFor("1,1,3,6", stage, tooBig));

        [Fact]
        public void BadListGivesTheDefaultsAndCountIsClamped()
        {
            Assert.Equal(6, ForageRules.CarryCountFor("nonsense", 3, true));
            Assert.Equal(3, ForageRules.CarryCountFor("", 2, true));
            Assert.Equal(6, ForageRules.CarryCountFor("1,1,3,99", 3, true)); // a value over 30 is a bad list
        }

        [Fact]
        public void LogLines()
        {
            Assert.Equal("0 forage item(s) in range", ForageRules.InRangeLine(0, new string[0]));
            Assert.Equal("2 forage item(s) in range; left: A (held), B (claimed)", ForageRules.InRangeLine(2, new[] { "A (held)", "B (claimed)" }));
            Assert.Equal("takes Carrot, 12.5 m from the ship", ForageRules.TakesLine("Carrot", 12.5f));
            Assert.Equal("brought Carrot to the ship", ForageRules.BroughtLine("Carrot"));
        }
    }
}
