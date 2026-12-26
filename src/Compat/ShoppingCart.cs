using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to Shopping Cart (WhiteSpike). Reflection only, so there is no hard dependency.
    /// The cart holds items as transform children. Its limits are fields on the base class ContainerBehaviour
    /// from Custom Item Behaviour Library. A missing member turns the cart off once, and the Porter carries by hand.
    /// </summary>
    internal static class ShoppingCart
    {
        public const string Guid = "com.github.WhiteSpike.ShoppingCart";
        private const string Asm = "CustomItemBehaviourLibrary";
        private const string BaseType = "CustomItemBehaviourLibrary.AbstractItems.ContainerBehaviour";
        private static bool? _loaded;
        private static bool _resolved, _broken;
        private static Type? _container;
        private static FieldInfo? _restriction, _maxItems, _maxWeight, _reduce;
        private static MethodInfo? _count, _total, _recount;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        public static bool Usable
        {
            get
            {
                if (!Loaded || _broken) return false;
                Resolve();
                return !_broken && _container != null;
            }
        }

        private static void Break(string why)
        {
            if (_broken) return;
            _broken = true;
            GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Shopping Cart link is off: " + why);
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _container = Reflect.FindType(Asm, BaseType);
                if (_container == null) { Break("ContainerBehaviour not found"); return; }
                _restriction = _container.GetField("restriction", Reflect.All);
                _maxItems = _container.GetField("maximumAmountItems", Reflect.All);
                _maxWeight = _container.GetField("maximumWeightAllowed", Reflect.All);
                _reduce = _container.GetField("weightReduceMultiplier", Reflect.All);
                _count = _container.GetMethod("GetCurrentAmountItems", Reflect.All);
                _total = _container.GetMethod("GetTotalWeight", Reflect.All);
                _recount = _container.GetMethod("DecrementStoredItems", Reflect.All);
                if (_restriction == null || _maxItems == null || _count == null) Break("a limit member is missing");
            }
            catch (Exception e) { Break(e.Message); }
        }

        /// <summary>Every cart on the map, as game items.</summary>
        public static List<GrabbableObject> FindCarts()
        {
            var list = new List<GrabbableObject>();
            if (!Usable) return list;
            try
            {
                foreach (var o in UnityEngine.Object.FindObjectsOfType(_container!))
                    if (o is GrabbableObject g && g != null && g.itemProperties != null
                        && string.Equals(g.itemProperties.itemName, PorterRules.CartName, StringComparison.OrdinalIgnoreCase)) list.Add(g);
            }
            catch (Exception e) { Break("cart lookup failed: " + e.Message); }
            return list;
        }

        /// <summary>How many more items the cart takes, by its own limits and the hard cap. 0 when a member fails.</summary>
        public static int Room(GrabbableObject cart, GrabbableObject next)
        {
            if (!Usable) return 0;
            try
            {
                string mode = _restriction!.GetValue(cart)?.ToString() ?? "ItemCount";
                bool useCount = mode == "ItemCount" || mode == "All";
                bool useWeight = (mode == "TotalWeight" || mode == "All") && _maxWeight != null && _total != null;
                int stored = Convert.ToInt32(_count!.Invoke(cart, null));
                int maxItems = Convert.ToInt32(_maxItems!.GetValue(cart));
                float weight = useWeight ? Convert.ToSingle(_total!.Invoke(cart, null)) : 0f;
                float maxWeight = useWeight ? Convert.ToSingle(_maxWeight!.GetValue(cart)) : 0f;
                float mult = _reduce != null ? Convert.ToSingle(_reduce.GetValue(cart)) : 1f;
                float one = Mathf.Max(0f, (next.itemProperties.weight - 1f) * mult);
                return PorterRules.CartRoom(stored, maxItems, weight, maxWeight, one, useCount, useWeight);
            }
            catch (Exception e) { Break("limit read failed: " + e.Message); return 0; }
        }

        /// <summary>A point inside the cart's placeable box, at its top, in the cart's local space.</summary>
        public static Vector3 PlacePoint(GrabbableObject cart, System.Random rng)
        {
            var box = FindBox(cart);
            if (box == null) return Vector3.up * 0.5f;
            var c = box.center;
            var s = box.size;
            var local = new Vector3(c.x + ((float)rng.NextDouble() - 0.5f) * s.x * 0.8f, c.y + s.y * 0.5f, c.z + ((float)rng.NextDouble() - 0.5f) * s.z * 0.8f);
            return box.transform == cart.transform ? local : cart.transform.InverseTransformPoint(box.transform.TransformPoint(local));
        }

        private static BoxCollider? FindBox(GrabbableObject cart)
        {
            foreach (var b in cart.GetComponentsInChildren<BoxCollider>(true))
                if (b != null && b.name == "PlaceableBounds") return b;
            return null;
        }

        /// <summary>Host only. Asks the cart to recount what it holds. Safe when the call is missing.</summary>
        public static void Recount(GrabbableObject cart)
        {
            try { _recount?.Invoke(cart, null); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Shopping Cart recount failed: " + e.Message); }
        }
    }
}
