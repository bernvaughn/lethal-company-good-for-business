using System;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Logic;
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

        /// <summary>
        /// Fits a cloned prop to its visible body. The donor root has a small scale, so a box set in local space shrinks by it:
        /// the crosshair then misses the item. The sizes here are world metres. The method divides them by the root scale.
        /// It also lays the item flat (no resting rotation) and puts the root on the layer and tag the game uses for grab.
        /// </summary>
        public static void FitProp(GameObject prefab, Item item, Vector3 worldSize, Vector3 worldCenter, float scanRadius)
        {
            item.restingRotation = Vector3.zero;
            item.verticalOffset = 0f;
            item.rotationOffset = Vector3.zero;

            int propsLayer = LayerMask.NameToLayer("Props");
            if (propsLayer >= 0) prefab.layer = propsLayer;
            try { prefab.tag = "PhysicsProp"; } catch (UnityException) { }

            var s = prefab.transform.localScale;
            PropFit.LocalBox(worldSize.x, worldSize.y, worldSize.z, worldCenter.x, worldCenter.y, worldCenter.z,
                s.x, s.y, s.z, out var lsx, out var lsy, out var lsz, out var lcx, out var lcy, out var lcz);

            var col = prefab.GetComponent<Collider>();
            BoxCollider box;
            if (col is BoxCollider b) box = b;
            else
            {
                bool wasTrigger = col != null && col.isTrigger;
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                box = prefab.AddComponent<BoxCollider>();
                box.isTrigger = wasTrigger;
            }
            box.size = new Vector3(lsx, lsy, lsz);
            box.center = new Vector3(lcx, lcy, lcz);

            var scans = prefab.GetComponentsInChildren<ScanNodeProperties>(true);
            ScanNodeProperties scan;
            if (scans.Length > 0) scan = scans[0];
            else
            {
                var scanGo = new GameObject("ScanNode");
                scanGo.transform.SetParent(prefab.transform, false);
                scan = scanGo.AddComponent<ScanNodeProperties>();
            }
            int scanLayer = LayerMask.NameToLayer("ScanNode");
            if (scanLayer >= 0) scan.gameObject.layer = scanLayer;
            // The scan node may sit under the root. Its own scale (if any) adds to the root's.
            var ps = scan.transform.parent != null ? scan.transform.parent.lossyScale : Vector3.one;
            scan.transform.localScale = new Vector3(PropFit.InverseScale(ps.x), PropFit.InverseScale(ps.y), PropFit.InverseScale(ps.z));
            foreach (var c in scan.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            scan.transform.localPosition = new Vector3(lcx, lcy, lcz);
            var scanCol = scan.gameObject.AddComponent<SphereCollider>();
            scanCol.isTrigger = true;
            scanCol.radius = scanRadius; // the node is scaled so this is a world radius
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
