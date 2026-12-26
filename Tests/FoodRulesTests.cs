using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FoodRulesTests
    {
        private static readonly FoodLists Defaults = FoodLists.Defaults();

        private static bool Food(string name, string? prefab = null) => FoodRules.IsFood(name, prefab, null, null, Defaults);

        public static readonly string[] AreFood =
        {
            "Meatloaf", "Meat Stew", "Vegetable Soup", "Meat Pie", "Burstberry Pie", "Fruit Tart", "Hamburger", "Slider", "Grilled Cheese",
            "Bruschetta", "Meat Skewer", "Fish Sticks", "Honey Glazed Cookies", "Bread", "Baguette", "Flour", "Fruit Jam", "Honey Jar", "Milk",
            "Egg Carton", "Cheese Wedge", "Cooking Oil", "Carrots", "Potato", "Wheat Bundle", "Garlic", "Yellow Onion", "Tomato", "Golden Tomato",
            "Red Grapes", "Green Grapes", "Burstberry", "Burstberry Chunk", "Anglowberry", "Mandrake", "Meat Scraps", "Imitation Meat Scraps",
            "Fish Meat", "Mossy Squirt", "Muddy Pleader", "Twilight Scribbler", "Big Bibbler", "Lockjaw", "Mauler", "Red Grape Juice",
            "Green Grape Juice", "Apple Juice", "Fruit Smoothie", "Cherry Popsicle", "Banana", "Slime Banana", "Red Wine", "White Wine", "Apple Cider", "Beer", "Vodka", "Mead",
        };

        public static readonly string[] AreNotFood =
        {
            "Wooden Fishing Pole", "Iron Fishing Pole", "Aluminium Fishing Pole", "Brass Fishing Pole", "Golden Fishing Pole", "E.M.I. Bee Pacifier",
            "Candle", "Keg", "Docile Bee Queen", "Roaming Locust Queen", "Masked Hornet Queen", "Basic Hive Frame", "Waxed Hive Frame",
            "Theatrical Hive Frame", "Beeswax", "CarrotSeeds", "PotatoSeeds", "WheatSeeds", "RedGrapeSeeds", "GreenGrapeSeeds", "GarlicSeeds",
            "OnionSeeds", "Tomato Seed", "Golden Tomato Seeds", "Fertilizer", "Burstberry Bait", "Honey Bait",
            "Cookie mold pan", "Whoopie cushion", "Plastic fish", "Egg beater", "Easter egg",
        };

        [Fact] public void AllFoodNames_AreFood() { foreach (var n in AreFood) Assert.True(Food(n), n); }
        [Fact] public void DefaultFoodNames_HoldBanana() { Assert.True(FoodRules.NameMatches(FoodRules.ParseNames(FoodRules.DefaultFoodNames), "Banana")); Assert.Contains("banana", FoodRules.DefaultFoodNames); }
        [Fact] public void AllNotFoodNames_AreNotFood() { foreach (var n in AreNotFood) Assert.False(Food(n), n); }

        [Fact]
        public void NeverEatDefaults_MatchOwnerItems()
        {
            var list = FoodRules.ParseNames(FoodRules.DefaultNeverEatNames);
            foreach (var n in new[] { "Apparatus", "Bozo-Apparatus", "Doomsday Apparatus", "Shopping Cart", "Belt bag", "Utility Belt", "Key" })
                Assert.True(FoodRules.NameMatches(list, n), n);
            foreach (var n in new[] { "Meat Pie", "Gold bar", "Fishing pole" })
                Assert.False(FoodRules.NameMatches(list, n), n);
        }

        [Fact] public void Normalise_DropsCaseAndPunctuation() => Assert.Equal("emibeepacifier", FoodRules.Normalise("E.M.I. Bee Pacifier"));

        [Fact]
        public void Containment()
        {
            var lists = new FoodLists("pickles, cheese", "", "", "");
            Assert.True(FoodRules.IsFood("Jar of pickles", null, null, null, lists));
            foreach (var n in new[] { "Cheese Wedge", "Blue cheese", "Grilled Cheese" })
                Assert.True(FoodRules.IsFood(n, null, null, null, lists), n);
            Assert.False(FoodRules.IsFood("Gold bar", null, null, null, lists));
        }

        [Fact] public void PrefabNameMatches() => Assert.True(FoodRules.IsFood("Odd", "Meat0", null, null, Defaults));

        [Fact]
        public void DawnTags_FullKeyAndBareName()
        {
            var full = new FoodLists("", "lethal_company:natural", "", "");
            Assert.True(FoodRules.IsFood("X", null, new[] { "lethal_company:natural" }, null, full));
            Assert.False(FoodRules.IsFood("X", null, new[] { "other:natural" }, null, full));
            var bare = new FoodLists("", "food", "", "");
            Assert.True(FoodRules.IsFood("X", null, new[] { "any_ns:Food" }, null, bare));
            Assert.False(FoodRules.IsFood("X", null, new[] { "any_ns:consumable" }, null, bare));
        }

        [Fact]
        public void LllTags_IgnoreCase()
        {
            var lists = new FoodLists("", "", "Food", "");
            Assert.True(FoodRules.IsFood("X", null, null, new[] { "food" }, lists));
            Assert.False(FoodRules.IsFood("X", null, null, new[] { "tool" }, lists));
        }

        [Fact]
        public void NotFoodWinsOverEveryBox()
        {
            var lists = new FoodLists("pole", "food", "food", "pole");
            Assert.False(FoodRules.IsFood("Fishing pole", null, new[] { "ns:food" }, new[] { "food" }, lists));
        }

        [Fact]
        public void EmptyBoxes_NothingIsFood()
        {
            var lists = new FoodLists("", "", "", "");
            Assert.False(FoodRules.IsFood("Meat Pie", "Pie0", new[] { "ns:food" }, new[] { "food" }, lists));
        }

        [Fact]
        public void FedAmount()
        {
            Assert.Equal(34, FoodRules.FedAmount(34, false, 2));
            Assert.Equal(68, FoodRules.FedAmount(34, true, 2));
            Assert.Equal(34, FoodRules.FedAmount(34, true, 1));
            Assert.Equal(34, FoodRules.FedAmount(34, true, 0));
            Assert.Equal(int.MaxValue, FoodRules.FedAmount(int.MaxValue, true, 100));
        }
    }
}
