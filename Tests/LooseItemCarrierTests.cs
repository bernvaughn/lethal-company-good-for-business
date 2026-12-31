using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LooseItemCarrierTests
    {
        private static readonly ISet<string> NoNever = new HashSet<string>();

        private static PorterItemFacts Outside(string name) => new PorterItemFacts { Name = name, InRange = true, AtRest = true, ShipMeters = 30f };

        public static IEnumerable<object[]> Kinds()
        {
            // (name, facts, expected carrier)
            var list = new List<(string, PorterItemFacts, ItemCarrier)>();
            var sample = Outside("Bunker Spider Sample"); list.Add(("loose sample", sample, ItemCarrier.Forager));
            var madeSample = Outside("Bunker Spider Sample"); madeSample.MadeBySlime = true; madeSample.IsBody = true; list.Add(("made sample", madeSample, ItemCarrier.Forager));
            var seeds = Outside("Carrot Seeds"); seeds.MadeBySlime = true; seeds.InFactory = false; list.Add(("made seeds", seeds, ItemCarrier.Forager));
            var carrot = Outside("Carrot"); list.Add(("ingredient scrap", carrot, ItemCarrier.Forager));
            var madeTool = Outside("Shovel"); madeTool.MadeBySlime = true; madeTool.HasBeenHeld = true; list.Add(("made store tool", madeTool, ItemCarrier.Forager));
            var heldTool = Outside("Shovel"); heldTool.HasBeenHeld = true; list.Add(("player-held tool", heldTool, ItemCarrier.Porter));
            var shipTool = Outside("Walkie-talkie"); shipTool.FromDropship = true; list.Add(("dropship tool", shipTool, ItemCarrier.Porter));
            var cargo = Outside("Flask"); cargo.PorterDropped = true; list.Add(("Porter cargo", cargo, ItemCarrier.Porter));
            var body = Outside("Dead Thumper"); body.IsBody = true; list.Add(("Sell Bodies body", body, ItemCarrier.Scavenger));
            var playerBody = Outside("Body"); playerBody.IsBody = true; playerBody.HasBeenHeld = true; list.Add(("player body", playerBody, ItemCarrier.Scavenger));
            var dead = Outside("Dead Slime"); dead.IsDeadSlime = true; list.Add(("Dead Slime", dead, ItemCarrier.Scavenger));
            var egg = Outside("Slime Egg"); egg.IsEgg = true;
            list.Add(("untouched surface egg", egg, ItemCarrier.Forager));
            var dropped = egg; dropped.HasBeenHeld = true;
            list.Add(("player dropped egg", dropped, ItemCarrier.Porter));
            var delivered = egg; delivered.FromDropship = true;
            list.Add(("fresh dropship egg", delivered, ItemCarrier.Porter));
            delivered.HasBeenHeld = true;
            list.Add(("player dropped a bought egg", delivered, ItemCarrier.Porter));
            var lost = egg; lost.PorterDropped = true;
            list.Add(("Porter dropped egg", lost, ItemCarrier.Porter));
            var key = Outside("Key"); list.Add(("key", key, ItemCarrier.Forager));
            var zero = Outside("Old Boot"); list.Add(("value-0 scrap", zero, ItemCarrier.Forager));
            foreach (var (n, f, c) in list) yield return new object[] { n, f, c };
        }


        [Theory]
        [MemberData(nameof(Kinds))]
        public void EachKindHasExactlyTheExpectedCarrier(string label, PorterItemFacts f, ItemCarrier expected)
        {
            Assert.Equal((label, expected), (label, LooseItemCarrier.For(f)));
            Assert.NotEqual(ItemCarrier.None, LooseItemCarrier.For(f));
            // The three carriers' own tests agree: exactly one accepts it.
            bool forager = ForageRules.LeftOutWhy(f, NoNever) == null;
            bool porter = PorterRules.LeftOutWhy(f) == null;
            bool scav = LooseItemCarrier.IsScavengerKind(f);
            Assert.Equal(1, (forager ? 1 : 0) + (porter ? 1 : 0) + (scav ? 1 : 0));
            Assert.Equal(expected == ItemCarrier.Forager, forager);
            Assert.Equal(expected == ItemCarrier.Porter, porter);
            Assert.Equal(expected == ItemCarrier.Scavenger, scav);
        }

        [Fact]
        public void MadeBySlimeWinsOverBodyHeldDropshipAndTheFacilityFlag()
        {
            var f = Outside("Bunker Spider Sample");
            f.MadeBySlime = true; f.IsBody = true; f.IsDeadSlime = true; f.HasBeenHeld = true; f.FromDropship = true; f.PorterDropped = true;
            Assert.Equal(ItemCarrier.Forager, LooseItemCarrier.For(f, out string why));
            Assert.Equal("made by a slime", why);
            Assert.Null(ForageRules.LeftOutWhy(f, NoNever));
        }

        [Fact]
        public void AMadeItemInRangeAndAtRestIsNeverLeftAsBodyNeverHeldOrNoValue()
        {
            var f = Outside("Carrot Seeds"); f.MadeBySlime = true;
            Assert.Null(ForageRules.LeftOutWhy(f, NoNever));
            Assert.NotNull(PorterRules.LeftOutWhy(f));
        }

        [Theory]
        [InlineData("Hive")]
        [InlineData("Shopping Cart")]
        public void HiveAndCartHaveNoCarrier(string name)
        {
            var f = Outside(name); f.MadeBySlime = true;
            Assert.NotNull(LooseItemCarrier.NeverCarryWhy(f));
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(f, out string why));
            Assert.Contains("never carried", why);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void EggInTheFacilityHasNoCarrier(bool previouslyHeld)
        {
            var egg = Outside("Slime Egg"); egg.IsEgg = true;
            egg.InFactory = true; egg.HasBeenHeld = previouslyHeld;
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(egg, out string why));
            Assert.Equal("in the facility", why);
        }

        [Theory]
        [InlineData("Dead Thumper", true, false)]
        [InlineData("Dead Slime", false, true)]
        [InlineData("Shovel", false, false)]
        public void AllCarriersLeaveCartContentsAlone(string name, bool body, bool deadSlime)
        {
            var f = Outside(name);
            f.IsBody = body;
            f.IsDeadSlime = deadSlime;
            Assert.Null(LooseItemCarrier.NeverCarryWhy(f));
            f.InCart = true;
            Assert.Equal("in a shopping cart", LooseItemCarrier.NeverCarryWhy(f));
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(f));
        }

        [Fact]
        public void LiveSlimeHasNoCarrier()
        {
            var baby = Outside("Slime"); baby.IsSlime = true;
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(baby, out string why)); Assert.Equal("slime", why);
        }

        [Fact]
        public void AnItemInTheShipOrHeldHasNoCarrier()
        {
            var inShip = Outside("Carrot"); inShip.InShipRoom = true; inShip.MadeBySlime = true;
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(inShip));
            var held = Outside("Carrot"); held.Held = true;
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(held, out string why)); Assert.Equal("held", why);
        }

        [Fact]
        public void ALooseBodyLeftByTheForagerNamesTheScavenger()
        {
            var body = Outside("Dead Thumper"); body.IsBody = true;
            Assert.Equal("Scavenger's (body)", ForageRules.LeftOutWhy(body, NoNever));
            Assert.Equal("Scavenger's (body)", PorterRules.LeftOutWhy(body));
        }

        [Fact]
        public void TheScavengerTakesNothingBeyondBodiesAndDeadSlimes()
        {
            Assert.False(LooseItemCarrier.IsScavengerKind(Outside("Bunker Spider Sample")));
            Assert.False(LooseItemCarrier.IsScavengerKind(Outside("Carrot")));
            var madeBody = Outside("Dead Thumper"); madeBody.IsBody = true; madeBody.MadeBySlime = true;
            Assert.False(LooseItemCarrier.IsScavengerKind(madeBody));
        }

        [Theory]
        [InlineData("dead")] [InlineData("body")] [InlineData("held")] [InlineData("dropship")] [InlineData("scrap")]
        public void CounterItemIsNeverCarried(string kind)
        {
            var f = Outside("Thing");
            f.OnCompanyCounter = true;
            if (kind == "dead") f.IsDeadSlime = true;
            if (kind == "body") f.IsBody = true;
            if (kind == "held") f.HasBeenHeld = true;
            if (kind == "dropship") f.FromDropship = true;
            Assert.Equal("on the Company counter", LooseItemCarrier.NeverCarryWhy(f));
            Assert.Equal(ItemCarrier.None, LooseItemCarrier.For(f));
            Assert.NotNull(LooseItemCarrier.NotLooseWhy(f));
        }
    }
}
