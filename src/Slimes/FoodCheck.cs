using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>Game side of the food rules. Caches the answer per item type.</summary>
    public static class FoodCheck
    {
        private static readonly Dictionary<Item, bool> Cache = new Dictionary<Item, bool>();
        private static FoodLists? _lists;
        private static bool _hooked;

        public static bool IsFood(GrabbableObject? item)
        {
            if (item is DeadSlimeItem) return false; // scrap to feed, but never a food item
            var props = item != null ? item.itemProperties : null;
            if (props == null) return false;
            Hook();
            if (Cache.TryGetValue(props, out var cached)) return cached;
            var cfg = GoodForBusinessPlugin.ModConfig;
            _lists ??= new FoodLists(Configuration.SessionSettings.Get(cfg.FoodNames), Configuration.SessionSettings.Get(cfg.FoodTagsDawnLib), Configuration.SessionSettings.Get(cfg.FoodTagsLethalLevelLoader), Configuration.SessionSettings.Get(cfg.NotFoodNames));
            string? prefab = props.spawnPrefab != null ? props.spawnPrefab.name : null;
            bool food = FoodRules.IsFood(props.itemName, prefab, DawnTags.For(props), LllTags.For(props), _lists);
            Cache[props] = food;
            return food;
        }

        private static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            var cfg = GoodForBusinessPlugin.ModConfig;
            System.EventHandler clear = (_, __) => { _lists = null; Cache.Clear(); };
            Configuration.SessionSettings.Changed += () => { _lists = null; Cache.Clear(); };
            cfg.FoodNames.SettingChanged += clear;
            cfg.FoodTagsDawnLib.SettingChanged += clear;
            cfg.FoodTagsLethalLevelLoader.SettingChanged += clear;
            cfg.NotFoodNames.SettingChanged += clear;
        }
    }
}
