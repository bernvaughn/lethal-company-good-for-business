using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Egg
{
    /// <summary>Builds the slime egg item and prefab in code and registers it as scrap.</summary>
    public static class SlimeEggRegistration
    {
        private const string PrefabName = "GoodForBusiness_SlimeEgg";
        private static readonly string[] DonorNames = { "Toy cube", "Rubber Ducky", "Pill bottle" };

        private static Item? _item;
        private static GameObject? _prefab;
        private static MeshRenderer? _meshRenderer;
        private static bool _completed;

        public static void Register()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var log = GoodForBusinessPlugin.Log;

            var item = ScriptableObject.CreateInstance<Item>();
            item.name = "Slime Egg";
            item.itemName = "Slime Egg";
            item.isScrap = true;
            item.twoHanded = false;
            item.weight = 1.05f; // about 5 lb
            item.saveItemVariable = true;
            item.itemSpawnsOnGround = true;
            item.allowDroppingAheadOfPlayer = true;
            item.canBeGrabbedBeforeGameStart = true;
            item.toolTips = new string[0];
            item.spawnPositionTypes = new List<ItemGroup>();
            // The game multiplies the random value by RoundManager.scrapValueMultiplier (0.4 vanilla),
            // so store the raw value that shows about the wanted value.
            int raw = EggKinds.RawScrapValue(cfg.EggValue.Value);
            item.minValue = raw;
            item.maxValue = raw;

            var prefab = BuildPrefab(item);
            item.spawnPrefab = prefab;
            _item = item;
            _prefab = prefab;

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

            Items.RegisterScrap(item, levelRarities, customRarities);
            log.LogInfo($"[GoodForBusiness] Registered Slime Egg as scrap (rarity {cfg.EggRarity.Value}, {customRarities.Count + levelRarities.Count - 1} overrides).");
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

        private static GameObject BuildPrefab(Item item)
        {
            var prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(PrefabName);
            prefab.tag = "PhysicsProp";
            prefab.layer = LayerMask.NameToLayer("Props");

            var box = prefab.AddComponent<BoxCollider>();
            box.size = new Vector3(0.44f, 0.6f, 0.44f);
            prefab.AddComponent<AudioSource>();

            var egg = prefab.AddComponent<SlimeEggItem>();
            egg.grabbable = true;
            egg.itemProperties = item;

            var mesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mesh.name = "Mesh";
            var meshCollider = mesh.GetComponent<Collider>();
            if (meshCollider != null) UnityEngine.Object.DestroyImmediate(meshCollider);
            mesh.transform.SetParent(prefab.transform, false);
            mesh.transform.localScale = new Vector3(0.22f, 0.3f, 0.22f);
            _meshRenderer = mesh.GetComponent<MeshRenderer>();
            egg.mainObjectRenderer = _meshRenderer;

            var scanObj = new GameObject("ScanNode");
            scanObj.layer = LayerMask.NameToLayer("ScanNode");
            scanObj.transform.SetParent(prefab.transform, false);
            var scanBox = scanObj.AddComponent<BoxCollider>();
            scanBox.size = new Vector3(0.5f, 0.6f, 0.5f);
            scanBox.isTrigger = true;
            var scan = scanObj.AddComponent<ScanNodeProperties>();
            scan.headerText = "Slime Egg";
            scan.subText = "";
            scan.nodeType = 2;
            scan.minRange = 1;
            scan.maxRange = 13;
            scan.requiresLineOfSight = true;
            scan.creatureScanID = -1;

            Utilities.FixMixerGroups(prefab);
            return prefab;
        }

        /// <summary>Copy sounds, icon, offsets and a material from a vanilla scrap item. Runs once.</summary>
        public static void CompleteFromVanilla()
        {
            if (_completed || _item == null || StartOfRound.Instance == null) return;
            var list = StartOfRound.Instance.allItemsList?.itemsList;
            if (list == null) return;

            Item? donor = null;
            foreach (var n in DonorNames)
            {
                donor = list.FirstOrDefault(i => i != null && i != _item && i.itemName == n);
                if (donor != null) break;
            }
            if (donor == null)
                donor = list.FirstOrDefault(i => i != null && i != _item && i.isScrap && !i.twoHanded && i.spawnPrefab != null);
            if (donor == null)
            {
                GoodForBusinessPlugin.Log.LogError("[GoodForBusiness] No vanilla scrap item found to copy sounds from. The egg keeps defaults.");
                return;
            }
            _completed = true;

            _item.grabSFX = donor.grabSFX;
            _item.dropSFX = donor.dropSFX;
            _item.pocketSFX = donor.pocketSFX;
            _item.throwSFX = donor.throwSFX;
            _item.itemIcon = donor.itemIcon;
            if (!string.IsNullOrEmpty(donor.grabAnim)) _item.grabAnim = donor.grabAnim;
            if (!string.IsNullOrEmpty(donor.pocketAnim)) _item.pocketAnim = donor.pocketAnim;
            _item.verticalOffset = donor.verticalOffset;
            _item.floorYOffset = donor.floorYOffset;
            _item.restingRotation = donor.restingRotation;
            _item.rotationOffset = donor.rotationOffset;
            _item.positionOffset = donor.positionOffset;
            _item.spawnPositionTypes = donor.spawnPositionTypes != null
                ? new List<ItemGroup>(donor.spawnPositionTypes)
                : new List<ItemGroup>();

            var donorRenderer = donor.spawnPrefab != null ? donor.spawnPrefab.GetComponent<GrabbableObject>()?.mainObjectRenderer : null;
            if (_meshRenderer != null && donorRenderer != null && donorRenderer.sharedMaterial != null)
            {
                var mat = new Material(donorRenderer.sharedMaterial);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.7f, 0.95f, 0.6f));
                _meshRenderer.sharedMaterial = mat;
            }
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime Egg copied sounds and look from '{donor.itemName}'.");
        }
    }
}
