using System;
using GoodForBusiness.Logic.SoftMods;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GoodForBusiness.Logic;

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
        private static bool _resolved, _idsBroken;
        private static Type? _ingredientType;
        private static FieldInfo? _idsField;
        public const string CraftCoreGuid = "MelanieMelicious.CraftCore";
        private const string PluginType = "MelanieMeliciousCooked.Plugin";
        private static readonly LiveRecipes Reader = new LiveRecipes(ReadRecipes, Decode, LogRecipes);
        private static List<Item[]>? _products;

        private static readonly string[] FallbackDishNames = { "Vegetable Soup", "Meat Stew", "Fish Sticks" };

        private static readonly SoftLink Link = SoftMods.For(ModSpecs.FarmAndCook);
        public static bool Loaded => Link.Ready;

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

        /// <summary>Empty while waiting for registration. Only failed reads permit a random dish.</summary>
        public static IReadOnlyList<RecipeDef>? Recipes => Available ? Reader.Get() : null;
        public static bool UseFallback => Available && Reader.UseFallback;
        public static void OnLanding() => Reader.NewLanding();

        public static void Reset()
        {
            Reader.Reset();
            _products = null;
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
            return recipes != null ? CookingRules.IsCookingIngredient(ids, recipes) : UseFallback && CookingRules.IsFallbackIngredient(ids);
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
            if (recipes == null || recipes.Count == 0 || all == null) return null;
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

        private static bool _stationsBroken, _toolBroken;

        private static List<Item> OtherStationProducts()
        {
            var list = new List<Item>();
            if (_stationsBroken) return list;
            try
            {
                foreach (var name in new[] { "oven", "grill" })
                {
                    var f = Link.Member(PluginType, name) as FieldInfo;
                    if (!(f?.GetValue(null) is IEnumerable recipes)) continue;
                    foreach (var r in recipes)
                        if (Reflect.Get(r, "product") is IEnumerable products)
                            foreach (var p in products)
                                if (p is Item it) list.Add(it);
                }
            }
            catch (Exception e)
            {
                _stationsBroken = true;
                ModLog.Warn($"Farm and Cook {Link.Version}: reading the other stations failed ({e.GetType().Name}: {e.Message}); their products are skipped.");
            }
            return list;
        }

        private static int ToolOf(Item item)
        {
            if (_toolBroken) return -1;
            try
            {
                var comp = item.spawnPrefab.GetComponent(_ingredientType);
                var f = Link.Member("MelMelCraft.Ingredient", "tool") as FieldInfo;
                if (comp == null || f == null) return -1;
                return Convert.ToInt32(f.GetValue(comp));
            }
            catch (Exception e)
            {
                _toolBroken = true;
                ModLog.Warn($"Farm and Cook {Link.Version}: reading an ingredient tool failed ({e.GetType().Name}: {e.Message}); tools are ignored.");
                return -1;
            }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _ingredientType = Link.TypeOf("MelMelCraft.Ingredient");
                _idsField = Link.Member("MelMelCraft.Ingredient", "ingredient") as FieldInfo;
                if (_ingredientType == null || _idsField == null)
                    BreakIds("MelMelCraft.Ingredient.ingredient not found");
            }
            catch (Exception e)
            {
                BreakIds("lookup failed: " + e.Message);
            }
        }

        private static IEnumerable? ReadRecipes()
        {
            var field = Link.Member(PluginType, "crockpot") as FieldInfo;
            if (field == null) throw new MissingFieldException(PluginType, "crockpot");
            var value = field.GetValue(null);
            if (value == null) return null;
            return value as IEnumerable ?? throw new InvalidCastException("expected a recipe list, got " + value.GetType());
        }

        private static IReadOnlyList<RecipeDef> Decode(IEnumerable raw)
        {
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
            _products = products;
            return defs;
        }

        private static void LogRecipes(SoftLogLevel level, string message)
        {
            string text = $"Farming and Cooking {Link.Version} {PluginType}.crockpot {message}";
            if (level == SoftLogLevel.Info)
            {
                ModLog.Debug(text);
                return;
            }

            // Keep the original warning even if another diagnostic field changed.
            try
            {
                var plugin = Link.TypeOf(PluginType);
                if (plugin != null)
                {
                    var asm = plugin.Assembly;
                    int copies = AppDomain.CurrentDomain.GetAssemblies().Count(a => a.GetName().Name == asm.GetName().Name);
                    text += $" Assembly {asm.Location} ({copies} loaded), instance set {plugin.GetField("instance", Reflect.All)?.GetValue(null) != null}.";
                    foreach (var name in new[] { "grinder", "blender", "seeder", "oven", "grill" })
                    {
                        var list = plugin.GetField(name, Reflect.All)?.GetValue(null) as ICollection;
                        text += $" {name}={list?.Count.ToString() ?? "unknown"}";
                    }
                    text += ". If all are empty, check for an earlier error in Farming and Cooking's Awake.";
                }
            }
            catch (Exception e) { text += " Station diagnostics failed: " + e.Message; }
            ModLog.Warn(text);
        }

        private static void BreakIds(string why)
        {
            if (_idsBroken) return;
            _idsBroken = true;
            Link.Fail(why + ". The Cooking Slime feeds like other slimes");
        }
    }
}
