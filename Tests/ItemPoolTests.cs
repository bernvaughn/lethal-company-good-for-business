using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ItemPoolTests
    {
        private static PoolCandidate[] Store() => new[]
        {
            new PoolCandidate("Flashlight", "FlashlightItem", 15, 0),
            new PoolCandidate("Pro-flashlight", "ProFlashlightItem", 25, 1),
            new PoolCandidate("Clipboard", "ClipboardManual", 5, 2),
            new PoolCandidate("Toy cube", "ToyCube", 40, 3),
            new PoolCandidate("Shovel", "Shovel", 30, 4),
        };

        [Theory]
        [InlineData("", "")]
        [InlineData("Slime Egg, shovel", "")]
        public void StoreEggIsNeverInThePool(string allowed, string blocked)
        {
            var all = Store().Append(new PoolCandidate("Slime Egg", "GoodForBusiness_SlimeEgg", 100, 5)).ToArray();
            Assert.DoesNotContain("Slime Egg", Names(ItemPool.Build(all, allowed, blocked)));
        }

        private static string[] Names(PoolResult r) => r.Items.Select(i => i.ItemName).ToArray();

        [Fact]
        public void LowerFactorAtHigherStage_FavoursCostlyItem()
        {
            var pool = new[] { new PoolCandidate("Cheap", "Cheap", 10, 0), new PoolCandidate("Costly", "Costly", 1000, 1) };
            float f0 = StageBonus.PriceFactorFor(StageBonus.DefaultPriceWeightFactors, 1f, 0);
            float f3 = StageBonus.PriceFactorFor(StageBonus.DefaultPriceWeightFactors, 1f, 3);
            double Share(float f) => ItemPool.Weight(1000, SelectionMode.PriceWeighted, f)
                / (ItemPool.Weight(1000, SelectionMode.PriceWeighted, f) + ItemPool.Weight(10, SelectionMode.PriceWeighted, f));
            Assert.True(Share(f3) > Share(f0));
            Assert.Equal(0, ItemPool.Pick(pool, SelectionMode.PriceWeighted, f0, 0.7));
            Assert.Equal(1, ItemPool.Pick(pool, SelectionMode.PriceWeighted, f3, 0.7));
        }

        [Fact]
        public void Normalize_IgnoresCaseSpacesAndPunctuation()
        {
            Assert.Equal("proflashlight", ItemPool.Normalize("Pro-flashlight"));
            Assert.Equal(ItemPool.Normalize("TOY CUBE"), ItemPool.Normalize("toy_cube"));
            Assert.Equal("", ItemPool.Normalize(null));
        }

        [Fact]
        public void DefaultBlockList_RemovesClipboardAndToyCube()
        {
            var r = ItemPool.Build(Store(), "", ItemPool.DefaultBlockedItems);
            Assert.Equal(new[] { "Flashlight", "Pro-flashlight", "Shovel" }, Names(r));
        }

        [Fact]
        public void AllowList_OnlyKeepsListedItemsAndWinsOverBlockList()
        {
            var r = ItemPool.Build(Store(), "shovel, clipboard", "Clipboard");
            Assert.Equal(new[] { "Clipboard", "Shovel" }, Names(r));
        }

        [Fact]
        public void AllowList_MatchesPrefabName()
        {
            var r = ItemPool.Build(Store(), "ProFlashlightItem", "");
            Assert.Equal(new[] { "Pro-flashlight" }, Names(r));
        }

        [Fact]
        public void Names_NeverMatchPartially()
        {
            Assert.Empty(ItemPool.Build(Store(), "Flash", "").Items);
            var r = ItemPool.Build(Store(), "Flashlight", "");
            Assert.Equal(new[] { "Flashlight" }, Names(r));
        }

        [Fact]
        public void EmptyAllowList_MeansEveryItemWhenBlockListIsEmpty()
        {
            Assert.Equal(5, ItemPool.Build(Store(), " , ", null).Items.Count);
        }

        [Fact]
        public void Unmatched_ReportsOnlyNamesThatMatchNothing()
        {
            var r = ItemPool.Build(Store(), "", "Clipboard, Nope Item");
            Assert.Equal(new[] { "Nope Item" }, r.Unmatched.ToArray());
        }

        [Fact]
        public void Weight_RandomIsAlwaysOne()
        {
            Assert.Equal(1.0, ItemPool.Weight(500, SelectionMode.Random, 1f));
            Assert.Equal(1.0, ItemPool.Weight(1, SelectionMode.Random, 3f));
        }

        [Fact]
        public void Weight_PriceWeightedUsesInversePower()
        {
            Assert.Equal(0.25, ItemPool.Weight(4, SelectionMode.PriceWeighted, 1f), 6);
            Assert.Equal(1.0 / 16, ItemPool.Weight(4, SelectionMode.PriceWeighted, 2f), 6);
            Assert.Equal(1.0, ItemPool.Weight(4, SelectionMode.PriceWeighted, 0f), 6);
            Assert.Equal(1.0, ItemPool.Weight(0, SelectionMode.PriceWeighted, 1f), 6);
            Assert.Equal(1.0, ItemPool.Weight(-5, SelectionMode.PriceWeighted, 1f), 6);
        }

        [Fact]
        public void Pick_EmptyPoolGivesMinusOne()
        {
            Assert.Equal(-1, ItemPool.Pick(new PoolCandidate[0], SelectionMode.Random, 1f, 0.5));
        }

        [Fact]
        public void Pick_RandomSplitsRollsEvenly()
        {
            var pool = Store();
            Assert.Equal(0, ItemPool.Pick(pool, SelectionMode.Random, 1f, 0.0));
            Assert.Equal(0, ItemPool.Pick(pool, SelectionMode.Random, 1f, 0.19));
            Assert.Equal(1, ItemPool.Pick(pool, SelectionMode.Random, 1f, 0.21));
            Assert.Equal(4, ItemPool.Pick(pool, SelectionMode.Random, 1f, 0.99));
        }

        [Fact]
        public void Pick_PriceWeightedFavoursCheapItems()
        {
            var pool = new[] { new PoolCandidate("A", null, 1, 0), new PoolCandidate("B", null, 3, 1) };
            Assert.Equal(0, ItemPool.Pick(pool, SelectionMode.PriceWeighted, 1f, 0.74));
            Assert.Equal(1, ItemPool.Pick(pool, SelectionMode.PriceWeighted, 1f, 0.76));
        }

        [Fact]
        public void Pick_RollNearOneStaysInRange()
        {
            var pool = Store();
            Assert.Equal(4, ItemPool.Pick(pool, SelectionMode.PriceWeighted, 1f, 0.9999999999));
            Assert.Equal(4, ItemPool.Pick(pool, SelectionMode.PriceWeighted, 1f, 1.0));
        }

        [Fact]
        public void IsCompanyScene_OnlyMatchesTheCompany()
        {
            Assert.True(ItemPool.IsCompanyScene("CompanyBuilding"));
            Assert.False(ItemPool.IsCompanyScene("Level1Experimentation"));
            Assert.False(ItemPool.IsCompanyScene(null));
        }
    
        [Fact] public void DefaultBlockNames_NotWarnable()
        {
            var w = ItemPool.WarnableUnmatched(new[] { "Clipboard", "ToyCube", "Jetpak" });
            Assert.Equal(new[] { "Jetpak" }, w);
        }
    }
}
