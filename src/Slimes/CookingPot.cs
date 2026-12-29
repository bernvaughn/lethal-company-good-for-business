using System;
using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>One ingredient a Cooking Slime holds.</summary>
    internal sealed class HeldIngredient
    {
        public HeldIngredient(string name, int value, int[] ids)
        {
            Name = name;
            Value = value;
            Ids = ids;
        }

        public string Name { get; }
        public int Value { get; }
        public int[] Ids { get; }
    }

    /// <summary>
    /// Host only. The "living crockpot" of a grown Cooking Slime: it holds fed ingredients, matches them against
    /// the Crockpot recipes of Farming and Cooking, waits, then spits out the dish. Sits on every slime and does nothing for other kinds.
    /// </summary>
    internal class CookingPot : MonoBehaviour
    {
        private SlimeNetworkSync? _sync;
        private BusinessGooAI? _goo;
        private readonly List<HeldIngredient> _held = new List<HeldIngredient>();
        private bool _cooking;
        private int _noRecipeGen;
        private bool _noRecipe;

        public static CookingPot? For(SlimeNetworkSync? sync) => sync != null ? sync.GetComponent<CookingPot>() : null;

        public IReadOnlyList<HeldIngredient> Held => _held;
        public bool Cooking => _cooking;

        private bool Debug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        private void Awake()
        {
            _sync = GetComponent<SlimeNetworkSync>();
            _goo = GetComponent<BusinessGooAI>();
        }

        private IEnumerator Start()
        {
            if (_sync == null || _goo == null) yield break;
            yield return new WaitForSeconds(1.5f);
            if (_sync == null || !_sync.IsServer || !_sync.IsSpawned || _sync.SlimeKind != SlimeType.Cooking) yield break;
            RestoreFromSave();
        }

        private void RestoreFromSave()
        {
            var saved = _goo != null ? _goo.PendingCook : null;
            if (saved == null || saved.Count == 0 || !FarmAndCook.Available) return;
            foreach (var rec in saved)
            {
                var item = rec.Name != null ? FarmAndCook.FindItem(rec.Name) : null;
                if (item == null)
                {
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] A Cooking Slime held '{rec.Name}', which no longer exists. Dropped it.");
                    continue;
                }
                _held.Add(new HeldIngredient(item.itemName, rec.Value, FarmAndCook.IdsOf(item)));
            }
            _goo!.PendingCook = null;
            Publish();
            TryCook();
        }

        /// <summary>The slime's saved ingredients, for the save file. A cook in progress counts as held.</summary>
        public List<HeldIngredientRecord> ToRecords()
        {
            var list = new List<HeldIngredientRecord>();
            foreach (var h in _held) list.Add(new HeldIngredientRecord { Name = h.Name, Value = h.Value });
            return list;
        }

        /// <summary>Host only. Take an ingredient. Returns false (and takes nothing) while busy. The caller despawns the item.</summary>
        public bool Take(GrabbableObject item)
        {
            if (_cooking || _sync == null || _goo == null || _goo.isEnemyDead) return false;
            var props = item.itemProperties;
            _noRecipeGen++; // a new batch clears the no-recipe line
            _noRecipe = false;
            _held.Add(new HeldIngredient(props != null ? props.itemName : "item", HeldItems.FeedValue(item), FarmAndCook.IdsOf(item)));
            return true;
        }

        /// <summary>Host only. After Take and the despawn: publish the count and start cooking when a recipe matches.</summary>
        public void AfterTake()
        {
            Publish();
            TryCook();
        }

        private void TryCook()
        {
            if (_cooking || _goo == null || _held.Count == 0) return;
            var recipes = FarmAndCook.Recipes;
            int idx = -1;
            if (recipes != null)
                idx = CookingRules.Match(recipes, _held.ConvertAll(h => h.Ids));
            else if (FarmAndCook.UseFallback && CookingRules.FallbackMatches(_held.Count))
                idx = 0;
            if (CookingRules.Outcome(idx, false, 1) == CookingRules.CookResult.Dish)
            {
                if (Debug)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Cooking Slime matched {(recipes != null ? recipes[idx].Name : "a random dish")} with {_held.Count} items.");
                _cooking = true;
                Publish();
                StartCoroutine(Cook(recipes != null ? idx : -1));
            }
            else if (_held.Count >= CookingRules.HeldCap(recipes))
            {
                StartCoroutine(GiveBack());
            }
        }

        private IEnumerator Cook(int recipeIndex)
        {
            yield return new WaitForSeconds(CookingRules.CookSeconds);
            if (_goo == null || _goo.isEnemyDead || _sync == null || !_sync.IsServer) yield break;
            var round = StartOfRound.Instance;
            bool noDish = false;
            try
            {
                Item[] products;
                int quantity = 1, minValue = 0;
                float maxValue = 1f;
                if (recipeIndex >= 0)
                {
                    var r = FarmAndCook.Recipes![recipeIndex];
                    products = FarmAndCook.Products(recipeIndex);
                    quantity = Mathf.Max(1, r.Quantity);
                    minValue = r.MinValue;
                    maxValue = r.MaxValue;
                }
                else
                {
                    products = FarmAndCook.FallbackDishes().ToArray();
                }
                int sum = 0;
                foreach (var h in _held) sum += Mathf.Max(0, h.Value);
                if (CookingRules.Outcome(recipeIndex, recipeIndex < 0, products.Length) == CookingRules.CookResult.NoRecipe)
                {
                    GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Cooking Slime found no dish to make. It gives the ingredients back.");
                    noDish = true;
                }
                else
                {
                    var dish = products[UnityEngine.Random.Range(0, products.Length)];
                    for (int i = 0; i < quantity; i++)
                    {
                        int value = CookingRules.DishValue(sum, minValue, maxValue, quantity, UnityEngine.Random.value);
                        SlimeSpit.Spawn(_goo, dish, value, "Cooking Slime", round, Debug);
                        if (Debug)
                            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Cooking Slime made {dish.itemName} worth {value}.");
                    }
                }
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Cooking Slime could not make a dish: {e.Message}");
            }
            if (noDish)
            {
                yield return GiveBack();
                yield break;
            }
            _held.Clear();
            _cooking = false;
            Publish();
            GrownSlimeStore.Save();
        }

        private IEnumerator GiveBack()
        {
            if (_goo == null) yield break;
            var round = StartOfRound.Instance;
            int n = _held.Count;
            _cooking = true; // refuse more while it spits
            var show = CookingRules.Show(CookingRules.CookResult.NoRecipe);
            int gen = ++_noRecipeGen;
            _noRecipe = true;
            if (_sync != null && _sync.IsServer && _sync.IsSpawned)
            {
                _sync.CookRefusedClientRpc();
                _sync.SetEmotion(SlimeEmotion.Sad, show.SadSeconds);
            }
            if (Debug) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Cooking Slime found no recipe: sad face, no-recipe sound.");
            float until = Time.time + show.SadSeconds;
            Publish();
            foreach (var h in _held.ToArray())
            {
                if (_goo == null || _goo.isEnemyDead) break;
                var item = FarmAndCook.FindItem(h.Name);
                if (item != null) SlimeSpit.Spawn(_goo, item, Mathf.Max(0, h.Value), "Cooking Slime", round, Debug, false);
                yield return new WaitForSeconds(0.6f);
            }
            _held.Clear();
            _cooking = false;
            Publish();
            if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Cooking Slime gave back {n} ingredients.");
            GrownSlimeStore.Save();
            float wait = until - Time.time;
            if (wait > 0f) yield return new WaitForSeconds(wait);
            if (gen == _noRecipeGen)
            {
                _noRecipe = false;
                Publish();
            }
        }

        private void Publish()
        {
            if (_sync == null || !_sync.IsServer || !_sync.IsSpawned) return;
            var recipes = FarmAndCook.Recipes;
            _sync.CookHeld.Value = _held.Count;
            _sync.CookTarget.Value = CookingRules.Target(recipes, _held.Count);
            _sync.CookBusy.Value = _cooking;
            _sync.CookNoRecipe.Value = _noRecipe;
        }
    }
}
