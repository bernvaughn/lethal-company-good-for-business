using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CookingRulesTests
    {
        private static int[][] N(params int[][] n) => n;

        // The default Crockpot list of Farming and Cooking 1.6.1, in order.
        private static readonly List<RecipeDef> Defaults = new List<RecipeDef>
        {
            new RecipeDef(N(new[] { 1, 1 }), 1, 10, false, 1, 1, 0, 1f, "Imitation Meat Scraps"),
            new RecipeDef(N(new[] { 23, 1 }, new[] { 16, 1 }, new[] { 42, 1 }), 3, 4, false, 1, 1, 0, 1f, "Fish Sticks"),
            new RecipeDef(N(new[] { 2, 2 }), 4, 4, false, 1, 1, 0, 1f, "Meat Stew"),
            new RecipeDef(N(new[] { 3, 3 }), 3, 4, false, 1, 1, 0, 1f, "Vegetable Soup"),
            new RecipeDef(N(new[] { 7, 2 }, new[] { 76, 1 }), 3, 4, false, 1, 1, 0, 1f, "Fruit Jam"),
        };

        private static List<int[]> Held(params int[] ids) => ids.Select(i => new[] { i }).ToList();

        [Fact] public void Vegetables3_MakeSoup() => Assert.Equal(3, CookingRules.Match(Defaults, Held(3, 3, 3)));
        [Fact] public void Vegetables4_MakeSoup() => Assert.Equal(3, CookingRules.Match(Defaults, Held(3, 3, 3, 3)));
        [Fact] public void TwoVegetables_NoMatch() => Assert.Equal(-1, CookingRules.Match(Defaults, Held(3, 3)));
        [Fact] public void TwoMeatOneVeg_NoMatchAtThree() => Assert.Equal(-1, CookingRules.Match(Defaults, Held(2, 2, 3)));
        [Fact] public void TwoMeatTwoAny_MakesStew() => Assert.Equal(2, CookingRules.Match(Defaults, Held(2, 2, 3, 9)));
        [Fact] public void FishBreadOil_FishSticks() => Assert.Equal(1, CookingRules.Match(Defaults, Held(23, 16, 42)));
        [Fact] public void FruitFruitSugar_Jam() => Assert.Equal(4, CookingRules.Match(Defaults, Held(7, 7, 76)));
        [Fact] public void OneGoop_MatchesAtOnce() => Assert.Equal(0, CookingRules.Match(Defaults, Held(1)));
        [Fact] public void Empty_NoMatch() => Assert.Equal(-1, CookingRules.Match(Defaults, Held()));

        [Fact]
        public void OneItemWithSeveralIds_CountsEachId()
        {
            var held = new List<int[]> { new[] { 3, 7 }, new[] { 3 }, new[] { 3 } };
            Assert.Equal(3, CookingRules.Match(Defaults, held));
        }

        [Fact]
        public void ListOrder_FirstMatchWins()
        {
            var list = new List<RecipeDef>
            {
                new RecipeDef(N(new[] { 3, 1 }), 1, 4, false, 1, 1, 0, 1f, "A"),
                new RecipeDef(N(new[] { 3, 1 }), 1, 4, false, 1, 1, 0, 1f, "B"),
            };
            Assert.Equal(0, CookingRules.Match(list, Held(3)));
        }

        [Fact]
        public void ToolRecipes_AreSkipped()
        {
            var list = new List<RecipeDef>
            {
                new RecipeDef(N(new[] { 3, 1 }), 1, 4, true, 1, 1, 0, 1f, "Tool"),
                new RecipeDef(N(new[] { 3, 1 }), 1, 4, false, 1, 1, 0, 1f, "Free"),
            };
            Assert.Equal(1, CookingRules.Match(list, Held(3)));
        }

        [Fact]
        public void LengthOneNeed_CountsAsOne()
        {
            var list = new List<RecipeDef> { new RecipeDef(N(new[] { 5 }), 1, 4, false, 1, 1, 0, 1f) };
            Assert.Equal(0, CookingRules.Match(list, Held(5)));
            Assert.Equal(-1, CookingRules.Match(list, Held(6)));
        }

        [Fact]
        public void Fallback_NeedsThree()
        {
            Assert.False(CookingRules.FallbackMatches(2));
            Assert.True(CookingRules.FallbackMatches(3));
            Assert.True(CookingRules.FallbackMatches(4));
        }

        [Fact] public void FallbackIngredient_FoodOnly() { Assert.True(CookingRules.IsFallbackIngredient(new[] { 3 })); Assert.False(CookingRules.IsFallbackIngredient(new[] { 0, 99 })); }

        [Fact] public void HeldCap_ClampsGoopRecipeToFour() => Assert.Equal(4, CookingRules.HeldCap(Defaults));
        [Fact] public void HeldCap_NullIsFallback() => Assert.Equal(3, CookingRules.HeldCap(null));

        [Fact]
        public void Target_SmallestSizeAboveHeld()
        {
            Assert.Equal(3, CookingRules.Target(Defaults, 1));
            Assert.Equal(3, CookingRules.Target(Defaults, 2));
            Assert.Equal(4, CookingRules.Target(Defaults, 3));
            Assert.Equal(4, CookingRules.Target(Defaults, 4));
        }

        [Fact]
        public void Outcome_PicksDishOrNoRecipe()
        {
            Assert.Equal(CookingRules.CookResult.Dish, CookingRules.Outcome(2, false, 1));
            Assert.Equal(CookingRules.CookResult.NoRecipe, CookingRules.Outcome(-1, false, 1));
            Assert.Equal(CookingRules.CookResult.NoRecipe, CookingRules.Outcome(2, false, 0));
            Assert.Equal(CookingRules.CookResult.Dish, CookingRules.Outcome(-1, true, 2));
        }

        [Fact]
        public void Show_DishCooksAndDances_NoRecipeIsSad()
        {
            var dish = CookingRules.Show(CookingRules.CookResult.Dish);
            Assert.True(dish.CookSound);
            Assert.True(dish.Dance);
            Assert.False(dish.NoSound);
            Assert.Equal(0f, dish.SadSeconds);
            var no = CookingRules.Show(CookingRules.CookResult.NoRecipe);
            Assert.False(no.CookSound);
            Assert.False(no.Dance);
            Assert.True(no.NoSound);
            Assert.Equal(CookingRules.NoRecipeSeconds, no.SadSeconds);
        }

        [Fact]
        public void ScanLine_NoRecipe()
        {
            Assert.Equal("cooking: no recipe", CookingRules.ScanLine(0, 3, false, true));
            Assert.Equal("cooking: no recipe", CookingRules.ScanLine(2, 3, true, true));
        }

        [Fact]
        public void ScanLine_ShowsHeldAndTarget()
        {
            Assert.Equal("cooking: 2 of 3", CookingRules.ScanLine(2, 3, false));
            Assert.Equal("cooking...", CookingRules.ScanLine(3, 3, true));
            Assert.Equal("", CookingRules.ScanLine(0, 3, false));
        }

        [Fact]
        public void DishValue_Formula()
        {
            Assert.Equal(60, CookingRules.DishValue(30, 0, 1f, 1, 1f));
            Assert.Equal(30, CookingRules.DishValue(30, 0, 1f, 1, 0f));
            Assert.Equal(30, CookingRules.DishValue(30, 0, 1f, 2, 1f));
            Assert.Equal(1, CookingRules.DishValue(0, 0, 1f, 1, 0.5f));
        }

        [Fact] public void Ingredient_UsedByToolFreeRecipe() { Assert.True(CookingRules.IsCookingIngredient(new[] { 3 }, Defaults)); Assert.False(CookingRules.IsCookingIngredient(new[] { 99 }, Defaults)); }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 0)]
        [InlineData(2, 2)]
        [InlineData(3, 4)]
        [InlineData(9, 4)]
        public void ForageCount_PerStage(int stage, int expected) => Assert.Equal(expected, CookingRules.ForageCount("0,0,2,4", stage));

        [Fact] public void ForageCount_BadListUsesDefault() => Assert.Equal(4, CookingRules.ForageCount("junk", 3));
        [Fact] public void ForageCount_ShortListFillsFromDefault() => Assert.Equal(4, CookingRules.ForageCount("1", 3));
        [Fact] public void ForageCount_Custom() => Assert.Equal(7, CookingRules.ForageCount("0,0,0,7", 3));

        private static List<ForageCandidate> Candidates() => new List<ForageCandidate>
        {
            new ForageCandidate("Carrot", new[] { 3 }, true, -1, false),
            new ForageCandidate("Beet", new[] { 3 }, true, -1, false),
            new ForageCandidate("Steak", new[] { 2 }, true, -1, false),
            new ForageCandidate("Vegetable Soup", new[] { 3 }, true, -1, true),
            new ForageCandidate("Knife", new[] { 3 }, true, 4, false),
            new ForageCandidate("Wrench", new[] { 99 }, true, -1, false),
            new ForageCandidate("Body", new[] { 0 }, true, -1, false),
            new ForageCandidate("Shovel", new[] { 3 }, false, -1, false),
        };

        [Fact]
        public void ForagePool_RawIngredientsOnly()
        {
            var pool = CookingRules.ForagePool(Candidates(), Defaults);
            Assert.Equal(new[] { "Carrot", "Beet", "Steak" }, pool.Select(p => p.Name).ToArray());
        }

        [Fact]
        public void PickForage_PicksTypeFirst()
        {
            var pool = CookingRules.ForagePool(Candidates(), Defaults);
            // Two vegetables, one meat: type roll 1 always gives the meat.
            for (int item = 0; item < 4; item++) Assert.Equal("Steak", pool[CookingRules.PickForage(pool, 1, item)].Name);
            var veg = Enumerable.Range(0, 2).Select(i => pool[CookingRules.PickForage(pool, 0, i)].Name).ToArray();
            Assert.Equal(new[] { "Carrot", "Beet" }, veg);
        }

        [Fact] public void PickForage_EmptyPool() => Assert.Equal(-1, CookingRules.PickForage(new List<ForageItem>(), 1, 1));
    }
}
