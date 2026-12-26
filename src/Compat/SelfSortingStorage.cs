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
    /// Soft link to Self Sorting Storage (Zigzag). Reflection only, so there is no hard dependency.
    /// Any missing member turns the feature off once, and the item drops on the floor as before.
    /// </summary>
    internal static class SelfSortingStorage
    {
        public const string Guid = "zigzag.SelfSortingStorage";
        private const string Asm = "SelfSortingStorage";
        private static bool? _loaded;
        private static bool _resolved, _broken;
        private static Type? _cupboard, _data, _pluginType;
        private static ConstructorInfo? _dataCtor;
        private static FieldInfo? _memory, _places, _trigger;
        private static FieldInfo? _itemList, _ignore, _dataId;
        private static MethodInfo? _storeData, _isFull, _spawnItem, _setSize, _dropSfx, _netQty, _dispQty, _isValid;
        private static FieldInfo? _texts;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>True when the mod is loaded and every member resolved.</summary>
        public static bool Usable
        {
            get
            {
                if (!Loaded || _broken) return false;
                Resolve();
                return !_broken;
            }
        }

        /// <summary>Finds the active storage unit on the ship. A unit in ship storage is inactive and skipped.</summary>
        public static bool TryFindUnit(out object unit)
        {
            unit = null!;
            if (!Usable) return false;
            try
            {
                var found = UnityEngine.Object.FindObjectOfType(_cupboard!);
                if (found is not Component c || c == null || !c.gameObject.activeInHierarchy) return false;
                if (c is Unity.Netcode.NetworkBehaviour nb && !nb.IsSpawned) return false;
                unit = found;
                return true;
            }
            catch (Exception e) { Break("unit lookup failed: " + e.Message); return false; }
        }

        /// <summary>Asks whether the unit would take the item. slot is -1 when full. refuse is null when no rule blocks it.</summary>
        public static bool TryCheck(object unit, GrabbableObject item, out int slot, out string? refuse)
        {
            slot = -1;
            refuse = null;
            if (!Usable) return false;
            try
            {
                var props = item.itemProperties;
                refuse = StorageRules.RefuseReason(props.itemName ?? "", props.isScrap, ScrapAllowed(props.itemName ?? ""), Blacklist());
                var memory = _memory!.GetValue(unit)!;
                var id = (string)_dataId!.GetValue(_dataCtor!.Invoke(new object[] { item }))!;
                var ids = new List<string>();
                foreach (var row in (IEnumerable)_itemList!.GetValue(memory)!)
                    foreach (var d in (IEnumerable)row)
                        ids.Add((bool)_isValid!.Invoke(d, null)! ? (string)_dataId.GetValue(d)! : StorageRules.Empty);
                var ignore = ((IEnumerable)_ignore!.GetValue(memory)!).Cast<int>().ToList();
                slot = StorageRules.PredictSlot(ids, ignore, id);
                return true;
            }
            catch (Exception e) { Break("check failed: " + e.Message); return false; }
        }

        /// <summary>The spot in front of the unit, where a player stands to store an item.</summary>
        public static Vector3 FrontPoint(object unit)
            => ((Component)_trigger!.GetValue(unit)!).transform.position;

        /// <summary>The shelf spot for a slot.</summary>
        public static Vector3 SlotPoint(object unit, int slot)
            => ((Transform[])_places!.GetValue(unit)!)[slot].position;

        /// <summary>Host only. Mirrors the host half of the storage mod's own store call. Call before the flown item is despawned.</summary>
        public static bool Store(object unit, GrabbableObject item)
        {
            if (!Usable) return false;
            try
            {
                var memory = _memory!.GetValue(unit)!;
                var data = _dataCtor!.Invoke(new object[] { item });
                var args = new object?[] { data, 0, false };
                bool isNew = (bool)_storeData!.Invoke(memory, args)!;
                int slot = (int)args[1]!;
                if ((bool)_isFull!.Invoke(memory, null)!)
                    _setSize!.Invoke(unit, new[] { _size!.GetValue(memory) });
                if (isNew) _spawnItem!.Invoke(unit, new object?[] { data, slot, false });
                else StackSfx(unit, slot);
                return true;
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Self Sorting Storage store failed: " + e.Message);
                return false;
            }
        }

        private static FieldInfo? _size, _placed;

        private static void StackSfx(object unit, int slot)
        {
            var placed = _placed?.GetValue(unit) as IDictionary;
            if (placed == null || !placed.Contains(slot)) return;
            var shelf = (GrabbableObject)placed[slot]!;
            if (shelf == null) return;
            var no = shelf.GetComponent<Unity.Netcode.NetworkObject>();
            _dropSfx!.Invoke(unit, new object[] { new Unity.Netcode.NetworkObjectReference(no) });
            var cfg = Config();
            if (cfg == null) return;
            if (Reflect.Get(cfg, "quantityCursortipActive") is BepInEx.Configuration.ConfigEntry<bool> tip && tip.Value && _netQty != null)
                _netQty.Invoke(unit, new object[] { no.NetworkObjectId, false });
            if (Reflect.Get(cfg, "quantityDisplayActive") is BepInEx.Configuration.ConfigEntry<bool> disp && disp.Value && _dispQty != null && _texts?.GetValue(unit) is Array texts)
            {
                var text = texts.GetValue(slot);
                var str = text != null ? Reflect.Get(text, "text") as string : null;
                if (int.TryParse(str, out int n)) _dispQty.Invoke(unit, new object[] { slot, n + 1 });
            }
        }

        private static IReadOnlyCollection<string> Blacklist()
        {
            var cfg = Config();
            var list = cfg != null ? Reflect.Get(cfg, "itemsBlacklist") as IEnumerable<string> : null;
            return list != null ? list.ToList() : new List<string>();
        }

        private static bool ScrapAllowed(string name)
        {
            var cfg = Config();
            var m = cfg?.GetType().GetMethod("IsScrapForcedWhitelisted", Reflect.All);
            return m == null || cfg == null || (bool)m.Invoke(cfg, new object[] { name })!;
        }

        private static object? Config() => _pluginType?.GetProperty("config", Reflect.All)?.GetValue(null) ?? _pluginType?.GetField("config", Reflect.All)?.GetValue(null);

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _cupboard = Reflect.FindType(Asm, "SelfSortingStorage.Cupboard.SmartCupboard");
                var mem = Reflect.FindType(Asm, "SelfSortingStorage.Cupboard.SmartMemory");
                _data = mem?.GetNestedType("Data", Reflect.All);
                _pluginType = Reflect.FindType(Asm, "SelfSortingStorage.Plugin");
                if (_cupboard == null || mem == null || _data == null) { Break("SmartCupboard / SmartMemory types not found"); return; }
                _memory = _cupboard.GetField("memory", Reflect.All);
                _places = _cupboard.GetField("placePositions", Reflect.All);
                _trigger = _cupboard.GetField("triggerScript", Reflect.All);
                _placed = _cupboard.GetField("placedItems", Reflect.All);
                _itemList = mem.GetField("ItemList", Reflect.All);
                _ignore = mem.GetField("IgnoreSpaces", Reflect.All);
                _size = mem.GetField("Size", Reflect.All);
                _storeData = mem.GetMethod("StoreData", Reflect.All);
                _isFull = mem.GetMethod("IsFull", Reflect.All);
                _dataCtor = _data.GetConstructor(new[] { typeof(GrabbableObject) });
                _dataId = _data.GetField("Id", Reflect.All);
                _isValid = _data.GetMethod("IsValid", Reflect.All);
                _spawnItem = _cupboard.GetMethod("SpawnItem", Reflect.All);
                _setSize = _cupboard.GetMethod("SetSizeClientRpc", Reflect.All);
                _dropSfx = _cupboard.GetMethod("PlayDropSFXClientRpc", Reflect.All);
                _netQty = _cupboard.GetMethod("UpdateNetworkQuantityClientRpc", Reflect.All); // optional
                _dispQty = _cupboard.GetMethod("UpdateDisplayedQuantityClientRpc", Reflect.All); // optional
                _texts = _cupboard.GetField("quantitiesTexts", Reflect.All); // optional
                var missing = new[]
                {
                    (_memory, "memory"), (_places, "placePositions"), (_trigger, "triggerScript"), (_itemList, "ItemList"),
                    (_ignore, "IgnoreSpaces"), (_size, "Size"), (_dataId, "Data.Id"), (_placed, "placedItems"),
                    ((object?)_storeData, "StoreData"), (_isFull, "IsFull"), (_dataCtor, "Data(GrabbableObject)"),
                    (_isValid, "Data.IsValid"), (_spawnItem, "SpawnItem"), (_setSize, "SetSizeClientRpc"), (_dropSfx, "PlayDropSFXClientRpc"),
                }.Where(p => p.Item1 == null).Select(p => p.Item2).ToList();
                if (missing.Count > 0) Break("not found: " + string.Join(", ", missing));
            }
            catch (Exception e) { Break("resolve failed: " + e.Message); }
        }

        private static void Break(string why)
        {
            if (_broken) return;
            _broken = true;
            GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Self Sorting Storage support is off: " + why);
        }
    }
}
