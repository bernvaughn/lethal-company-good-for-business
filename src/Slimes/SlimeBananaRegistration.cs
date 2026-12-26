using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Registers the Slime Banana scrap item, used only when Lethal Gorilla is loaded. It clones a vanilla item and its network prefab, as the baby slime does.
    /// It has no moon rarity, so it never spawns as loot. A Banana Slime spits it when the gorilla mod has no banana we can find.
    /// </summary>
    public static class SlimeBananaRegistration
    {
        public const string PrefabName = "GoodForBusiness_SlimeBanana";
        internal static readonly Vector3 GrabSize = new Vector3(0.22f, 0.06f, 0.08f);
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
                log.LogError("[GoodForBusiness] No vanilla item found to clone. The Slime Banana is not registered.");
                return;
            }

            var item = Object.Instantiate(donorItem);
            item.name = BananaRules.SlimeBananaName;
            item.itemName = BananaRules.SlimeBananaName;
            item.isScrap = true;
            item.saveItemVariable = true;
            item.twoHanded = false;
            item.twoHandedAnimation = false;
            item.weight = 1.02f;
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
            log.LogInfo($"[GoodForBusiness] Registered the Slime Banana, cloned from '{donorItem.itemName}'.");
        }

        private static void Convert(GameObject prefab, Item item)
        {
            var old = prefab.GetComponent<GrabbableObject>();
            var banana = prefab.AddComponent<SlimeBananaItem>();
            DonorClone.CopyGrabbableFields(old, banana);
            Object.DestroyImmediate(old);
            banana.grabbable = true;
            banana.itemProperties = item;
            banana.mainObjectRenderer = null; // SlimeBananaItem sets it when it builds the body

            // Vanilla re-enables every mesh renderer on grab and drop, so remove the donor look.
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r);
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);

            DonorClone.FitProp(prefab, item, GrabSize, GrabCenter, 0.3f);

            var scan = prefab.GetComponentsInChildren<ScanNodeProperties>(true)[0];
            scan.headerText = BananaRules.SlimeBananaName;
            scan.subText = "";
            scan.nodeType = 2; // scrap: the game shows "Value: $N"
            scan.creatureScanID = -1;
            scan.minRange = 1;
            scan.maxRange = 10;
            scan.scrapValue = 0;
        }
    }
}
