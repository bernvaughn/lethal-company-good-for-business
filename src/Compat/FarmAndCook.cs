using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to the Farming and Cooking mod (with its base mod, Melanie Crafting Core).
    /// Reflection only, so there is no hard dependency and nothing here names the other mod's types in a signature.
    /// Any failure turns the part that failed off and logs one warning.
    /// </summary>
    internal static class FarmAndCook
    {
        public const string Guid = "MelanieMelicious.FarmAndCook";
        private static bool? _loaded;
        private static bool _resolved, _idsBroken, _recipesBroken;
        private static Type? _ingredientType;
        private static FieldInfo? _idsField;
        private static List<RecipeDef>? _recipes;
        private static List<Item[]>? _products;

        private static readonly string[] FallbackDishNames = { "Vegetable Soup", "Meat Stew", "Fish Sticks" };

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>True when ingredient ids can be read. Without it the Cooking Slime does no cooking.</summary>
        public static bool Available
        {
            get
            {
                if (!Loaded || _idsBroken) return false;
                Resolve();
                return !_idsBroken && _idsField != null;
            }
        }

        /// <summary>The Crockpot recipes, or null when they cannot be read (the 3-ingredient rule applies then).</summary>
        public static IReadOnlyList<RecipeDef>? Recipes
        {
            get
            {
                if (!Available || _recipesBroken) return null;
                if (_recipes == null) ReadRecipes();
                return _recipesBroken ? null : _recipes;
            }
        }

        /// <summary>Forget the cached recipes, for a new lobby (custom recipes are added at round start).</summary>
        public static void Reset()
        {
            _recipes = null;
            _products = null;
            _recipesBroken = false;
        }

        public static Item[] Products(int recipeIndex)
            => _products != null && recipeIndex >= 0 && recipeIndex < _products.Count ? _products[recipeIndex] : new Item[0];

        /// <summary>Ingredient type ids of an item, read from its prefab. Empty when it has none.</summary>
        public static int[] IdsOf(GrabbableObject? item)
            => item != null && item.itemProperties != null ? IdsOf(item.itemProperties) : new int[0];

        public static int[] IdsOf(Item props)
        {
            if (!Available || props == null || props.spawnPrefab == null) return new int[0];
            try
            {
                var comp = props.spawnPrefab.GetComponent(_ingredientType);
                if (comp == null) return new int[0];
                var list = _idsField!.GetValue(comp) as IEnumerable;
                if (list == null) return new int[0];
                var ids = new List<int>();
                foreach (var o in list) ids.Add(Convert.ToInt32(o));
                return ids.ToArray();
            }
            catch (Exception e)
            {
                BreakIds("reading ingredient ids failed: " + e.Message);
                return new int[0];
            }
        }

        /// <summary>True when the item counts as an ingredient for this slime (see CookingRules).</summary>
        public static bool IsIngredient(GrabbableObject? item)
        {
            var ids = IdsOf(item);
            if (ids.Length == 0) return false;
            var recipes = Recipes;
            return recipes != null ? CookingRules.IsCookingIngredient(ids, recipes) : CookingRules.IsFallbackIngredient(ids);
        }

        /// <summary>Find an item by name in the game's item list.</summary>
        public static Item? FindItem(string name)
        {
            var list = StartOfRound.Instance != null && StartOfRound.Instance.allItemsList != null ? StartOfRound.Instance.allItemsList.itemsList : null;
            if (list == null) return null;
            return list.FirstOrDefault(i => i != null && i.itemName == name);
        }

        /// <summary>Every dish the Crockpot can make. Used for the 3-ingredient rule.</summary>
        public static List<Item> FallbackDishes()
        {
            var dishes = new List<Item>();
            if (Recipes != null && _products != null)
                foreach (var p in _products)
                    foreach (var i in p)
                        if (i != null && !dishes.Contains(i)) dishes.Add(i);
            if (dishes.Count > 0) return dishes;
            foreach (var n in FallbackDishNames)
            {
                var item = FindItem(n);
                if (item != null) dishes.Add(item);
            }
            return dishes;
        }

        /// <summary>Raw ingredients the forager may bring. Null when the recipes cannot be read.</summary>
        public static List<ForageItem>? ForagePool(out List<Item> items)
        {
            items = new List<Item>();
            var recipes = Recipes;
            var all = StartOfRound.Instance != null && StartOfRound.Instance.allItemsList != null ? StartOfRound.Instance.allItemsList.itemsList : null;
            if (recipes == null || all == null) return null;
            var dishes = new HashSet<Item>(FallbackDishes());
            // Oven and grill dishes are not raw either.
            foreach (var i in OtherStationProducts()) dishes.Add(i);
            var cands = new List<ForageCandidate>();
            foreach (var item in all)
            {
                if (item == null || item.spawnPrefab == null) continue;
                cands.Add(new ForageCandidate(item.itemName ?? "", IdsOf(item), item.isScrap, ToolOf(item), dishes.Contains(item)));
                items.Add(item);
            }
            return CookingRules.ForagePool(cands, recipes);
        }

        private static List<Item> OtherStationProducts()
        {
            var list = new List<Item>();
            try
            {
                var plugin = Reflect.FindType("MelanieMeliciousCooked", "MelanieMeliciousCooked.Plugin");
                if (plugin == null) return list;
                foreach (var name in new[] { "oven", "grill" })
                {
                    var f = plugin.GetField(name, Reflect.All);
                    if (!(f?.GetValue(null) is IEnumerable recipes)) continue;
                    foreach (var r in recipes)
                        if (Reflect.Get(r, "product") is IEnumerable products)
                            foreach (var p in products)
                                if (p is Item it) list.Add(it);
                }
            }
            catch (Exception) { }
            return list;
        }

        private static int ToolOf(Item item)
        {
            try
            {
                var comp = item.spawnPrefab.GetComponent(_ingredientType);
                var f = _ingredientType?.GetField("tool", Reflect.All);
                if (comp == null || f == null) return -1;
                return Convert.ToInt32(f.GetValue(comp));
            }
            catch (Exception) { return -1; }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _ingredientType = Reflect.FindType("MelanieMeliciousCraft", "MelMelCraft.Ingredient");
                _idsField = _ingredientType?.GetField("ingredient", Reflect.All);
                if (_ingredientType == null || _idsField == null)
                    BreakIds("MelMelCraft.Ingredient.ingredient not found");
            }
            catch (Exception e)
            {
                BreakIds("lookup failed: " + e.Message);
            }
        }

        private static void ReadRecipes()
        {
            try
            {
                var plugin = Reflect.FindType("MelanieMeliciousCooked", "MelanieMeliciousCooked.Plugin");
                var field = plugin?.GetField("crockpot", Reflect.All);
                if (!(field?.GetValue(null) is IEnumerable raw)) { BreakRecipes("Plugin.crockpot not found"); return; }
                var defs = new List<RecipeDef>();
                var products = new List<Item[]>();
                foreach (var r in raw)
                {
                    var needs = new List<int[]>();
                    if (Reflect.Get(r, "ingredients") is IEnumerable ing)
                        foreach (var pair in ing)
                            needs.Add(((IEnumerable)pair).Cast<object>().Select(Convert.ToInt32).ToArray());
                    var tools = Reflect.Get(r, "tools") as IEnumerable;
                    bool needsTools = tools != null && tools.Cast<object>().Any();
                    var prod = (Reflect.Get(r, "product") as IEnumerable)?.Cast<Item>().Where(i => i != null).ToArray() ?? new Item[0];
                    defs.Add(new RecipeDef(
                        needs.ToArray(),
                        Convert.ToInt32(Reflect.Get(r, "min")),
                        Convert.ToInt32(Reflect.Get(r, "max")),
                        needsTools,
                        prod.Length,
                        Convert.ToInt32(Reflect.Get(r, "quantity")),
                        Convert.ToInt32(Reflect.Get(r, "minValue")),
                        Convert.ToSingle(Reflect.Get(r, "maxValue")),
                        prod.Length > 0 ? prod[0].itemName : ""));
                    products.Add(prod);
                }
                if (defs.Count == 0) { BreakRecipes("the Crockpot recipe list is empty"); return; }
                _recipes = defs;
                _products = products;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Read {defs.Count} Crockpot recipe(s) from Farming and Cooking.");
            }
            catch (Exception e)
            {
                BreakRecipes("reading failed: " + e.Message);
            }
        }

        private static void BreakIds(string why)
        {
            if (_idsBroken) return;
            _idsBroken = true;
            GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Farming and Cooking ingredient ids are off, so the Cooking Slime feeds like other slimes: " + why);
        }

        private static void BreakRecipes(string why)
        {
            if (_recipesBroken) return;
            _recipesBroken = true;
            GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Farming and Cooking recipes cannot be read, so any 3 ingredients make a random dish: " + why);
        }
    }
}
