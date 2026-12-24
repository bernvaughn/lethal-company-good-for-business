using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Bees
{
    /// <summary>
    /// Builds the Slimed Beehive by cloning the vanilla hive (or any scrap item) and its network prefab.
    /// It is registered as an item with no moon rarity, so it never spawns on its own.
    /// </summary>
    public static class SlimedBeehiveRegistration
    {
        public const string PrefabName = "GoodForBusiness_SlimedBeehive";
        private static readonly string[] DonorNames = { "Hive" };
        private static readonly Color Tint = new Color(0.55f, 0.9f, 0.25f);

        public static GameObject? Prefab { get; private set; }

        public static void Register()
        {
            if (Prefab != null) return;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;
            var log = GoodForBusinessPlugin.Log;

            var donorPrefab = DonorClone.FindDonor(manager, DonorNames, out var donorItem);
            if (donorPrefab == null || donorItem == null)
            {
                log.LogError("[GoodForBusiness] No vanilla scrap prefab found to clone. The Slimed Beehive is not registered.");
                return;
            }

            var value = GoodForBusinessPlugin.ModConfig.SlimedBeehiveValue.Value;
            var item = Object.Instantiate(donorItem);
            item.name = FeedRules.SlimedBeehiveName;
            item.itemName = FeedRules.SlimedBeehiveName;
            item.isScrap = true;
            item.saveItemVariable = true;
            item.itemSpawnsOnGround = true;
            item.canBeGrabbedBeforeGameStart = true;
            item.minValue = value;
            item.maxValue = value;
            item.meshVariants = new Mesh[0];
            item.materialVariants = new Material[0];
            Object.DontDestroyOnLoad(item);

            var prefab = LethalLib.Modules.NetworkPrefabs.CloneNetworkPrefab(donorPrefab, PrefabName);
            Convert(prefab, item);
            item.spawnPrefab = prefab;
            if (!manager.NetworkConfig.Prefabs.Contains(prefab))
                manager.AddNetworkPrefab(prefab);
            // An item, not scrap: the game saves it with the ship items but no moon ever spawns it.
            Items.RegisterItem(item);
            Prefab = prefab;
            log.LogInfo($"[GoodForBusiness] Registered the Slimed Beehive, cloned from '{donorItem.itemName}'.");
        }

        private static void Convert(GameObject prefab, Item item)
        {
            var old = prefab.GetComponent<GrabbableObject>();
            var hive = prefab.AddComponent<SlimedBeehiveItem>();
            DonorClone.CopyGrabbableFields(old, hive);
            Object.DestroyImmediate(old);
            hive.grabbable = true;
            hive.itemProperties = item;

            foreach (var scan in prefab.GetComponentsInChildren<ScanNodeProperties>(true))
            {
                scan.headerText = FeedRules.SlimedBeehiveName;
                scan.subText = "";
                scan.creatureScanID = -1;
            }

            // Tint a copy of the hive look. Keep the mesh.
            Material? tinted = null;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                if (tinted == null)
                {
                    tinted = new Material(r.sharedMaterial) { name = "SlimedBeehiveMaterial" };
                    if (tinted.HasProperty("_BaseColor")) tinted.SetColor("_BaseColor", Tint);
                    if (tinted.HasProperty("_Color")) tinted.SetColor("_Color", Tint);
                    Object.DontDestroyOnLoad(tinted);
                }
                r.sharedMaterial = tinted;
            }
        }
    }
}
