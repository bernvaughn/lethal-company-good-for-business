using System;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Logic;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Egg
{
    /// <summary>
    /// Builds the slime egg by cloning a vanilla scrap item and its network prefab, then registers it as scrap.
    /// A clone keeps the vanilla sounds, offsets and scan node, which the game needs.
    /// </summary>
    public static class SlimeEggRegistration
    {
        private const string PrefabName = "GoodForBusiness_SlimeEgg";
        private static readonly string[] DonorNames = { "Easter egg", "Egg", "Toy cube", "Rubber Ducky", "Pill bottle" };
        private static readonly Color Tint = new Color(0.35f, 0.85f, 0.3f);

        /// <summary>The one mesh every slime egg uses.</summary>
        internal static Mesh? FixedMesh;
        /// <summary>The one material every slime egg uses.</summary>
        internal static Material? FixedMaterial;

        private static bool _registered;

        public static GameObject? EggPrefab { get; private set; }

        /// <summary>Runs after the game network manager started, when the vanilla prefabs are loaded.</summary>
        public static void Register()
        {
            if (_registered) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var log = GoodForBusinessPlugin.Log;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;

            var donorPrefab = DonorClone.FindDonor(manager, DonorNames, out var donorItem);
            if (donorPrefab == null || donorItem == null)
            {
                log.LogError("[GoodForBusiness] No vanilla scrap prefab found to clone. The slime egg is not registered.");
                return;
            }
            _registered = true;

            var item = UnityEngine.Object.Instantiate(donorItem);
            item.name = "Slime Egg";
            item.itemName = "Slime Egg";
            item.isScrap = true;
            item.twoHanded = false;
            item.weight = 1.05f; // about 5 lb
            item.saveItemVariable = true;
            item.itemSpawnsOnGround = true;
            item.allowDroppingAheadOfPlayer = true;
            item.canBeGrabbedBeforeGameStart = true;
            // The game multiplies the random value by RoundManager.scrapValueMultiplier (0.4 vanilla),
            // so store the raw value that shows about the wanted value.
            int raw = EggKinds.RawScrapValue(cfg.EggValue.Value);
            item.minValue = raw;
            item.maxValue = raw;
            UnityEngine.Object.DontDestroyOnLoad(item);

            var prefab = LethalLib.Modules.NetworkPrefabs.CloneNetworkPrefab(donorPrefab, PrefabName);
            ConvertToEgg(prefab, item);
            item.spawnPrefab = prefab;
            EggPrefab = prefab;
            if (!manager.NetworkConfig.Prefabs.Contains(prefab))
                manager.AddNetworkPrefab(prefab);

            var levelRarities = new Dictionary<Levels.LevelTypes, int> { [Levels.LevelTypes.All] = cfg.EggRarity.Value };
            var customRarities = new Dictionary<string, int>();
            var warnings = new List<string>();
            foreach (var pair in MoonRarityOverrides.Parse(cfg.EggRarityOverrides.Value, warnings))
            {
                var canonical = MoonRarityOverrides.CanonicalLevelName(pair.Key);
                if (Enum.TryParse(canonical, true, out Levels.LevelTypes type) && IsSingleVanillaMoon(type))
                    levelRarities[type] = pair.Value;
                else
                    customRarities[pair.Key] = pair.Value;
            }
            foreach (var w in warnings)
                log.LogWarning("[GoodForBusiness] " + w);

            log.LogInfo("[GoodForBusiness] " + cfg.KindStatusLine());
            if (EggKinds.Hatchable(cfg.EggKindTable()).Count == 0)
            {
                log.LogWarning("[GoodForBusiness] Every slime kind is off in [Slime Kinds]. Slime eggs do not spawn.");
                return;
            }

            Items.RegisterScrap(item, levelRarities, customRarities);
            RegisterStore(item, cfg, log);
            log.LogInfo($"[GoodForBusiness] Registered Slime Egg as scrap, cloned from '{donorItem.itemName}' (rarity {cfg.EggRarity.Value}, {customRarities.Count + levelRarities.Count - 1} overrides).");
        }

        /// <summary>True once the egg is in the store.</summary>
        internal static bool ShopRegistered { get; private set; }

        /// <summary>The same Item goes in the store, so a bought egg is the same egg. Needs a restart to change.</summary>
        private static void RegisterStore(Item item, Configuration.PluginConfig cfg, BepInEx.Logging.ManualLogSource log)
        {
            int kinds = EggKinds.Hatchable(cfg.EggKindTable()).Count;
            if (!SlimeEggStore.Listed(cfg.EggSoldInStore.Value, kinds)) return;
            int price = SlimeEggStore.Price(cfg.EggStorePrice.Value);
            var info = ScriptableObject.CreateInstance<TerminalNode>();
            info.name = "SlimeEggInfo";
            info.displayText = SlimeEggStore.InfoText(cfg.EggValue.Value);
            info.clearPreviousText = true;
            info.maxCharactersToType = 25;
            UnityEngine.Object.DontDestroyOnLoad(info);
            Items.RegisterShopItem(item, null, null, info, price);
            ShopRegistered = true;
            log.LogInfo($"[GoodForBusiness] Slime Egg in the store at {price} credits.");
        }

        private static bool IsSingleVanillaMoon(Levels.LevelTypes type)
        {
            switch (type)
            {
                case Levels.LevelTypes.None:
                case Levels.LevelTypes.All:
                case Levels.LevelTypes.Vanilla:
                case Levels.LevelTypes.Modded:
                    return false;
                default:
                    int v = (int)type;
                    return v > 0 && (v & (v - 1)) == 0;
            }
        }

        /// <summary>Swap the donor grabbable for SlimeEggItem, keeping its fields, then name and tint it.</summary>
        private static void ConvertToEgg(GameObject prefab, Item item)
        {
            var old = prefab.GetComponent<GrabbableObject>();
            var egg = prefab.AddComponent<SlimeEggItem>();
            DonorClone.CopyGrabbableFields(old, egg);
            UnityEngine.Object.DestroyImmediate(old);
            egg.grabbable = true;
            egg.itemProperties = item;

            foreach (var scan in prefab.GetComponentsInChildren<ScanNodeProperties>(true))
            {
                scan.headerText = "Slime Egg";
                scan.subText = "";
                scan.creatureScanID = -1;
            }
            // The game picks a random mesh and material variant for scrap. Clear both so no random look applies.
            item.materialVariants = new Material[0];
            item.meshVariants = new Mesh[0];

            var filter = prefab.GetComponent<MeshFilter>();
            var rootRenderer = prefab.GetComponent<MeshRenderer>();
            var mesh = filter != null ? filter.sharedMesh : null;
            var baseMat = rootRenderer != null ? rootRenderer.sharedMaterial : null;
            if (mesh == null && egg.mainObjectRenderer != null)
            {
                var mf = egg.mainObjectRenderer.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            if (baseMat == null && egg.mainObjectRenderer != null) baseMat = egg.mainObjectRenderer.sharedMaterial;
            if (mesh != null) FixedMesh = mesh;
            if (baseMat != null)
            {
                var m = new Material(baseMat) { name = "SlimeEggMaterial" };
                foreach (var tex in new[] { "_BaseColorMap", "_MainTex" })
                    if (m.HasProperty(tex)) m.SetTexture(tex, null);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Tint);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Tint);
                UnityEngine.Object.DontDestroyOnLoad(m);
                FixedMaterial = m;
            }
            if (filter != null && FixedMesh != null) filter.sharedMesh = FixedMesh;
            if (rootRenderer != null && FixedMaterial != null) rootRenderer.sharedMaterial = FixedMaterial;
            if (egg.mainObjectRenderer != null && FixedMaterial != null) egg.mainObjectRenderer.sharedMaterial = FixedMaterial;
        }
    }
}
