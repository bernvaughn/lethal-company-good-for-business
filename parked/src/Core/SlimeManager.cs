using System;
using System.Collections.Generic;
using System.IO;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using GoodForBusiness.Stubs.Game;
using LethalLib.Modules;
using UnityEngine;
using Unity.Netcode;

namespace GoodForBusiness.Core
{
    public class SlimeManager : MonoBehaviour
    {
        public static SlimeManager Instance { get; private set; } = null!;

        private readonly List<SlimeAI> _activeSlimes = new List<SlimeAI>();
        private SlimeSaveData[]? _pendingSaveData;
        private string _saveFilePath = "";

        public IReadOnlyList<SlimeAI> ActiveSlimes => _activeSlimes;

        private new void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _saveFilePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Lethal Company",
                "BepInEx",
                "config",
                "GoodForBusiness_slimes.json"
            );

            // Load persisted slime data on startup
            LoadFromDisk();
        }

        private new void OnDestroy()
        {
            if (Instance == this)
                Instance = null!;
        }

        public void RegisterSlime(SlimeAI slime)
        {
            if (!_activeSlimes.Contains(slime))
            {
                _activeSlimes.Add(slime);
                // Only save on host to avoid conflicts
                if (NetworkManager.Singleton == null || NetworkManager.Singleton.IsHost)
                    SaveToDisk();
            }
        }

        public void UnregisterSlime(SlimeAI slime)
        {
            if (_activeSlimes.Remove(slime))
            {
                if (NetworkManager.Singleton == null || NetworkManager.Singleton.IsHost)
                    SaveToDisk();
            }
        }

        public void OnNewDay()
        {
            // Only host should trigger daily abilities
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsHost)
                return;

            // Trigger daily abilities for all active slimes
            foreach (var slime in _activeSlimes)
            {
                slime.ExecuteDailyAbility();
            }
            SaveToDisk();
        }

        public bool TryFeedSlime(SlimeAI slime, int scrapValue)
        {
            if (scrapValue <= 0)
                return false;
            slime.OnFedScrap(scrapValue);
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.IsHost)
                SaveToDisk();
            return true;
        }

        public SlimeSaveData[] GetSaveData()
        {
            var data = new SlimeSaveData[_activeSlimes.Count];
            for (int i = 0; i < _activeSlimes.Count; i++)
            {
                var slime = _activeSlimes[i];
                data[i] = new SlimeSaveData(
                    slime.SlimeType,
                    slime.transform.position,
                    slime.GrowthProgress,
                    slime.IsGrown,
                    slime.OwnerPlayerId
                );
            }
            return data;
        }

        public void LoadSaveData(SlimeSaveData[] data)
        {
            if (data == null || data.Length == 0)
                return;

            // Store pending data to restore after level loads
            _pendingSaveData = data;
        }

        /// <summary>
        /// Call this after level is loaded to restore slimes from save data.
        /// </summary>
        public void RestoreSlimesFromSave()
        {
            if (_pendingSaveData == null || _pendingSaveData.Length == 0)
                return;

            var slimeEnemyType = Enemies.GetEnemyType("Slime");
            if (slimeEnemyType == null || slimeEnemyType.enemyPrefab == null)
            {
                UnityEngine.Debug.LogWarning("[GoodForBusiness] Slime enemy type not registered, cannot restore slimes.");
                _pendingSaveData = null;
                return;
            }

            foreach (var saveData in _pendingSaveData)
            {
                // Only restore if the slime type is enabled in config
                var config = GoodForBusinessPlugin.Instance?.Config;
                if (config != null)
                {
                    bool enabled = saveData.Type switch
                    {
                        SlimeType.Equipment => config.EnableEquipmentSlime.Value,
                        SlimeType.BeeLover => config.EnableBeeLoverSlime.Value,
                        _ => false
                    };
                    if (!enabled) continue;
                }

                var slimeObj = UnityEngine.Object.Instantiate(slimeEnemyType.enemyPrefab, saveData.Position, Quaternion.identity);
                var slimeAI = slimeObj.GetComponent<SlimeAI>();
                if (slimeAI == null)
                {
                    slimeAI = slimeObj.AddComponent<SlimeAI>();
                }

                slimeAI.SlimeType = saveData.Type;
                slimeAI.GrowthProgress = saveData.GrowthProgress;
                slimeAI.IsGrown = saveData.IsGrown;
                slimeAI.OwnerPlayerId = saveData.OwnerPlayerId;
                slimeAI.InitializeVariant();

                RegisterSlime(slimeAI);

                // Network spawn if host (clients receive via NetworkObject.Spawn())
                var networkObj = slimeObj.GetComponent<NetworkObject>();
                if (networkObj != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
                {
                    networkObj.Spawn();
                }
            }

            _pendingSaveData = null;
        }

        /// <summary>
        /// Saves all active slimes to disk as JSON.
        /// Only runs on host to avoid conflicts.
        /// </summary>
        public void SaveToDisk()
        {
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsHost)
                return;

            try
            {
                var dir = Path.GetDirectoryName(_saveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var data = GetSaveData();
                var json = SlimeSaveDataArrayToJson(data);
                File.WriteAllText(_saveFilePath, json);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GoodForBusiness] Failed to save slime data: {ex.Message}");
            }
        }

        /// <summary>
        /// Loads slime data from disk if a save file exists.
        /// </summary>
        public void LoadFromDisk()
        {
            try
            {
                if (!File.Exists(_saveFilePath))
                    return;

                var json = File.ReadAllText(_saveFilePath);
                var data = SlimeSaveDataArrayFromJson(json);
                if (data != null && data.Length > 0)
                {
                    LoadSaveData(data);
                    // Restore immediately - slimes will be recreated on next level load
                    // via RestoreSlimesFromSave() if _pendingSaveData is set
                    UnityEngine.Debug.Log($"[GoodForBusiness] Loaded {data.Length} slime(s) from disk.");
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GoodForBusiness] Failed to load slime data: {ex.Message}");
            }
        }

        private static string SlimeSaveDataArrayToJson(SlimeSaveData[] data)
        {
            var records = new List<SlimeSaveRecord>();
            foreach (var d in data)
            {
                records.Add(new SlimeSaveRecord
                {
                    Type = d.Type,
                    X = d.Position.x,
                    Y = d.Position.y,
                    Z = d.Position.z,
                    GrowthProgress = d.GrowthProgress,
                    IsGrown = d.IsGrown,
                    OwnerPlayerId = d.OwnerPlayerId,
                });
            }
            return SlimeSaveSerializer.ToJson(records);
        }

        private static SlimeSaveData[] SlimeSaveDataArrayFromJson(string json)
        {
            var records = SlimeSaveSerializer.FromJson(json);
            var result = new SlimeSaveData[records.Length];
            for (int i = 0; i < records.Length; i++)
            {
                var r = records[i];
                result[i] = new SlimeSaveData(r.Type, new Vector3(r.X, r.Y, r.Z), r.GrowthProgress, r.IsGrown, r.OwnerPlayerId);
            }
            return result;
        }
    }
}
