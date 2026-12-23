using GoodForBusiness.Core;
using GoodForBusiness.Configuration;
using GoodForBusiness.Items;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes.Variants;
using GoodForBusiness.Stubs.Game;
using LethalLib.Modules;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

namespace GoodForBusiness.Slimes
{
    public class EquipmentSlimeVariant : MonoBehaviour, ISlimeVariant
    {
        public SlimeType Type => SlimeType.Equipment;
        public Color SlimeColor => Color.blue;

        private PluginConfig? _config;
        private List<(Item item, int weight)> _dropTable = new();
        private SlimeAI? _slimeAI;

        public int GrowthCost
        {
            get => _config?.EquipmentSlimeGrowthCost.Value ?? 300;
        }

        private void Awake()
        {
            _config = GoodForBusinessPlugin.Instance?.Config;
            _slimeAI = GetComponent<SlimeAI>();
            ParseDropTable();
            // Register this variant
            SlimeVariantRegistry.Register(this);
        }

        private void ParseDropTable()
        {
            _dropTable.Clear();
            if (_config == null) return;

            foreach (var entry in DropTable.ParseOrDefault(_config.EquipmentDropTable.Value))
            {
                var item = LethalLib.Modules.Items.FindItemByName(entry.Item);
                if (item != null)
                    _dropTable.Add((item, entry.Weight));
            }
        }

        public void OnFedScrap(int scrapValue)
        {
            // Growth handled by SlimeAI
        }

        public void ExecuteDailyAbility(SlimeAI slime)
        {
            if (_dropTable.Count == 0 || StartOfRound.Instance == null || _slimeAI == null)
                return;

            var entries = _dropTable.ConvertAll(d => new DropEntry(d.item.name, d.weight));
            var pickedName = DropTable.Pick(entries, n => Random.Range(0, n));
            Item? selectedItem = _dropTable.Find(d => d.item.name == pickedName).item;

            if (selectedItem == null || selectedItem.spawnPrefab == null)
                return;

            // Spawn at ship location
            Vector3 spawnPos = slime.transform.position;
            if (ShipBuildModeManager.Instance != null)
            {
                spawnPos = ShipBuildModeManager.Instance.transform.position;
            }
            else if (StartOfRound.Instance?.allPlayerScripts != null && StartOfRound.Instance.allPlayerScripts.Length > 0)
            {
                var player = StartOfRound.Instance.allPlayerScripts[0];
                if (player != null)
                {
                    spawnPos = player.transform.position;
                }
            }

            // Spawn an Equipment Crate containing the selected item (visual feedback + auto-pickup option)
            SpawnEquipmentCrate(selectedItem, spawnPos);
        }

        /// <summary>
        /// Spawns an Equipment Crate at the given position containing the specified item.
        /// The crate provides visual feedback (particle effect) and supports auto-pickup
        /// or ground spawn based on configuration.
        /// </summary>
        private void SpawnEquipmentCrate(Item item, Vector3 position)
        {
            if (_config == null || _slimeAI == null)
                return;

            // Find the Equipment Crate prefab from registered items
            var crateItem = LethalLib.Modules.Items.FindItemByName("EquipmentCrate");
            if (crateItem == null || crateItem.spawnPrefab == null)
            {
                UnityEngine.Debug.LogWarning("[GoodForBusiness] Equipment Crate item not registered. Falling back to direct item spawn.");
                _slimeAI.SpawnItemAt(item.name, position);
                return;
            }

            // Instantiate the crate prefab
            var crateObj = UnityEngine.Object.Instantiate(crateItem.spawnPrefab, position, UnityEngine.Quaternion.identity);
            var crateComponent = crateObj.GetComponent<EquipmentCrateItem>();
            if (crateComponent == null)
            {
                crateComponent = crateObj.AddComponent<EquipmentCrateItem>();
            }

            // Configure the crate
            crateComponent.ContainedItem = item;
            crateComponent.AutoPickup = _config.EquipmentCrateAutoPickup.Value;
            crateComponent.PlaySpawnEffect = _config.EquipmentCrateVisualFeedback.Value;
            crateComponent.CreditValue = item.creditsWorth;
            crateComponent.itemValue = item.creditsWorth;

            // Network spawn the crate if host (OnNetworkSpawn will handle initialization)
            var networkObj = crateObj.GetComponent<NetworkObject>();
            if (networkObj != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                networkObj.Spawn();
            }
        }

        public string GetDisplayName() => "Equipment Slime";
        public string GetDescription() => "A blue slime that produces random equipment daily.";
    }
}