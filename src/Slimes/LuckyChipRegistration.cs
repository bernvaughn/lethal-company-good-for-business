using GoodForBusiness.Egg;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Registers the Lucky Chip scrap item, used only when Lethal Casino is loaded. It clones a vanilla item and its network prefab, as the baby slime does.
    /// It has no moon rarity, so it never spawns as loot. A too-big Casino Slime spits one when the casino's own Chips cannot be found.
    /// </summary>
    public static class LuckyChipRegistration
    {
        public const string Name = "Lucky Chip";
        public const string PrefabName = "GoodForBusiness_LuckyChip";
        internal static readonly Vector3 GrabSize = new Vector3(0.22f, 0.04f, 0.22f);
        internal static readonly Vector3 GrabCenter = new Vector3(0f, 0.02f, 0f);

        public static GameObject? Prefab { get; private set; }
        public static Item? Item { get; private set; }

        public static void Register()
        {
            if (Prefab != null) return;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;
            var log = GoodForBusinessPlugin.Log;

            var donorPrefab = DonorClone.FindDonor(manager, BabySlimeRegistration.DonorNames, out var donorItem);
            if (donorPrefab == null || donorItem == null)
            {
                log.LogError("[GoodForBusiness] No vanilla item found to clone. The Lucky Chip is not registered.");
                return;
            }

            var item = Object.Instantiate(donorItem);
            item.name = Name;
            item.itemName = Name;
            item.isScrap = true;
            item.saveItemVariable = true;
            item.twoHanded = false;
            item.twoHandedAnimation = false;
            item.weight = 1.02f;
            item.minValue = 50;
            item.maxValue = 300;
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
            Item = item;
            log.LogInfo($"[GoodForBusiness] Registered the Lucky Chip, cloned from '{donorItem.itemName}'.");
        }

        private static void Convert(GameObject prefab, Item item)
        {
            var old = prefab.GetComponent<GrabbableObject>();
            var bundle = prefab.AddComponent<LuckyChipItem>();
            DonorClone.CopyGrabbableFields(old, bundle);
            Object.DestroyImmediate(old);
            bundle.grabbable = true;
            bundle.itemProperties = item;
            bundle.mainObjectRenderer = null; // LuckyChipItem sets it when it builds the body

            // Vanilla re-enables every mesh renderer on grab and drop, so remove the donor look.
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r);
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);

            DonorClone.FitProp(prefab, item, GrabSize, GrabCenter, 0.25f);

            var scan = prefab.GetComponentsInChildren<ScanNodeProperties>(true)[0];
            scan.headerText = Name;
            scan.subText = "";
            scan.nodeType = 2; // scrap: the game shows "Value: $N"
            scan.creatureScanID = -1;
            scan.minRange = 1;
            scan.maxRange = 10;
            scan.scrapValue = 0;
        }
    }
}
