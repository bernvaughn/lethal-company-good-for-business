using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Registers the Dead Slime scrap item. It clones a vanilla item and its network prefab, as the baby slime does.
    /// It has no moon rarity, so it never spawns as loot. A dying slime spawns it.
    /// </summary>
    public static class DeadSlimeRegistration
    {
        public const string PrefabName = "GoodForBusiness_DeadSlime";
        internal static readonly Vector3 GrabSize = new Vector3(0.3f, 0.08f, 0.3f);
        internal static readonly Vector3 GrabCenter = new Vector3(0f, 0.04f, 0f);

        public static GameObject? Prefab { get; private set; }

        public static void Register()
        {
            if (Prefab != null) return;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;
            var log = GoodForBusinessPlugin.Log;

            var donorPrefab = DonorClone.FindDonor(manager, BabySlimeRegistration.DonorNames, out var donorItem);
            if (donorPrefab == null || donorItem == null)
            {
                log.LogError("[GoodForBusiness] No vanilla item found to clone. The Dead Slime is not registered.");
                return;
            }

            var item = Object.Instantiate(donorItem);
            item.name = DeadSlimeRules.ItemName;
            item.itemName = DeadSlimeRules.ItemName;
            item.isScrap = true;
            item.saveItemVariable = true;
            item.twoHanded = false;
            item.twoHandedAnimation = false;
            item.weight = 1.05f;
            item.minValue = 1;
            item.maxValue = 1;
            item.creditsWorth = 0;
            item.itemSpawnsOnGround = true;
            item.canBeGrabbedBeforeGameStart = true;
            item.verticalOffset = 0f;
            item.meshVariants = new Mesh[0];
            item.materialVariants = new Material[0];
            Object.DontDestroyOnLoad(item);

            var prefab = LethalLib.Modules.NetworkPrefabs.CloneNetworkPrefab(donorPrefab, PrefabName);
            Convert(prefab, item);
            item.spawnPrefab = prefab;
            if (!manager.NetworkConfig.Prefabs.Contains(prefab))
                manager.AddNetworkPrefab(prefab);
            // Registered as an item with no moon rarity: the game saves it with the ship items but no moon spawns it.
            Items.RegisterItem(item);
            Prefab = prefab;
            log.LogInfo($"[GoodForBusiness] Registered the Dead Slime, cloned from '{donorItem.itemName}'.");
        }

        private static void Convert(GameObject prefab, Item item)
        {
            var old = prefab.GetComponent<GrabbableObject>();
            var dead = prefab.AddComponent<DeadSlimeItem>();
            DonorClone.CopyGrabbableFields(old, dead);
            Object.DestroyImmediate(old);
            dead.grabbable = true;
            dead.itemProperties = item;
            dead.mainObjectRenderer = null; // DeadSlimeItem sets it when it builds the body

            // Vanilla re-enables every mesh renderer on grab and drop, so remove the donor look.
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r);
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);

            var col = prefab.GetComponent<Collider>();
            BoxCollider box;
            if (col is BoxCollider b) box = b;
            else
            {
                bool wasTrigger = col != null && col.isTrigger;
                if (col != null) Object.DestroyImmediate(col);
                box = prefab.AddComponent<BoxCollider>();
                box.isTrigger = wasTrigger;
            }
            box.size = GrabSize;
            box.center = GrabCenter;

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
            scan.headerText = DeadSlimeRules.ItemName;
            scan.subText = "";
            scan.nodeType = 2; // scrap: the game shows "Value: $N"
            scan.creatureScanID = -1;
            scan.minRange = 1;
            scan.maxRange = 10;
            scan.scrapValue = 0;
            foreach (var c in scan.GetComponents<Collider>()) Object.DestroyImmediate(c);
            scan.transform.localPosition = GrabCenter;
            var scanCol = scan.gameObject.AddComponent<SphereCollider>();
            scanCol.isTrigger = true;
            scanCol.radius = 0.3f;
        }
    }
}
