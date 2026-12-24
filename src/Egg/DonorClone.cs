using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Egg
{
    /// <summary>Helpers to clone a vanilla grabbable item. The egg and the baby slime share them.</summary>
    internal static class DonorClone
    {
        /// <summary>Finds a vanilla scrap prefab to clone. Tries the names in order, then any one-handed physics prop.</summary>
        public static GameObject? FindDonor(NetworkManager manager, string[] names, out Item? item)
        {
            var candidates = new List<(GameObject Prefab, Item Item)>();
            foreach (var entry in manager.NetworkConfig.Prefabs.Prefabs)
            {
                var go = entry.Prefab;
                if (go == null) continue;
                var grab = go.GetComponent<GrabbableObject>();
                if (grab == null || grab.itemProperties == null) continue;
                candidates.Add((go, grab.itemProperties));
            }
            foreach (var name in names)
            {
                foreach (var c in candidates)
                {
                    if (c.Item.itemName == name && c.Item.isScrap && c.Item.meshVariants != null)
                    {
                        item = c.Item;
                        return c.Prefab;
                    }
                }
            }
            foreach (var c in candidates)
            {
                if (c.Item.isScrap && !c.Item.twoHanded && c.Item.meshVariants != null && c.Prefab.GetComponent<PhysicsProp>() != null)
                {
                    item = c.Item;
                    return c.Prefab;
                }
            }
            item = null;
            return null;
        }

        /// <summary>Copies the serialized fields (renderer, offsets, and so on) from the donor component.</summary>
        public static void CopyGrabbableFields(GrabbableObject old, GrabbableObject target)
        {
            for (var t = old.GetType(); t != null && t != typeof(NetworkBehaviour); t = t.BaseType)
            {
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.IsLiteral || f.IsInitOnly) continue;
                    if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null) continue;
                    if (!f.DeclaringType!.IsAssignableFrom(target.GetType())) continue;
                    try { f.SetValue(target, f.GetValue(old)); } catch (Exception) { }
                }
            }
        }
    }
}
