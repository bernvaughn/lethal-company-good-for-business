using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    public interface ISavedGrownSlime
    {
        GrownSlimeRecord ToRecord();
        /// <summary>Host only. True once the slime used its daily ability.</summary>
        bool AbilityUsedToday { get; set; }
    }

    /// <summary>
    /// Host-side save layer for grown slimes. One JSON string lives under an ES3 key in the
    /// current save slot, so vanilla without the mod ignores it.
    /// The story "Grown slimes are real creatures" sets <see cref="Spawner"/>, registers each
    /// creature, and listens to <see cref="Cleared"/>.
    /// </summary>
    public static class GrownSlimeStore
    {
        public const string Key = "GoodForBusiness_GrownSlimes";
        private static readonly List<ISavedGrownSlime> Registered = new List<ISavedGrownSlime>();
        public const string BackupKey = "GoodForBusiness_GrownSlimes_Unreadable";
        private static List<GrownSlimeRecord> _unspawned = new List<GrownSlimeRecord>();
        /// <summary>Entries of a kind this build does not know. Written back untouched.</summary>
        private static List<string> _kept = new List<string>();
        /// <summary>True when the stored data is from a newer build. Save leaves the key alone.</summary>
        private static bool _newer;
        private static int? _storedFormat;

        /// <summary>Spawns one slime from a record. Returns false if it could not.</summary>
        public static Func<GrownSlimeRecord, bool>? Spawner { get; set; }
        public static event Action? Cleared;

        public static void Register(ISavedGrownSlime slime)
        {
            if (!Registered.Contains(slime)) Registered.Add(slime);
        }

        public static void Unregister(ISavedGrownSlime slime) => Registered.Remove(slime);

        private static bool IsHost()
        {
            var net = GameNetworkManager.Instance;
            return net != null && net.isHostingGame;
        }

        public static void Save()
        {
            if (!IsHost()) return;
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (_newer) return; // the data belongs to a newer build: never overwrite it
                var records = Registered.Select(s => s.ToRecord()).Concat(_unspawned).ToList();
                ES3.Save<string>(Key, GrownSlimeSave.Write(records, _kept), file);
                ES3.Save<int>(SaveFormat.Key, SaveFormat.ToWrite(_storedFormat), file);
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not save grown slimes: {e.Message}");
            }
        }

        /// <summary>Host only. A new day starts: every slime may use its ability again. Saves at once.</summary>
        public static void StartNewDay()
        {
            if (!IsHost()) return;
            foreach (var s in Registered) s.AbilityUsedToday = false;
            foreach (var r in _unspawned) r.AbilityUsedToday = false;
            Save();
        }

        /// <summary>Reads the format number. A newer one logs one warning.</summary>
        public static void CheckFormat()
        {
            _storedFormat = null;
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (ES3.KeyExists(SaveFormat.Key, file)) _storedFormat = ES3.Load<int>(SaveFormat.Key, file, 1);
                if (SaveFormat.IsNewer(_storedFormat))
                    ModLog.Warn($"This save was written by a newer version of the mod (save format {_storedFormat}, this build reads {SaveFormat.Current}). Mod data stays untouched.");
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not read the mod save format: {e.Message}");
            }
        }

        public static void Load()
        {
            if (!IsHost()) return;
            Registered.Clear();
            _unspawned = new List<GrownSlimeRecord>();
            _kept = new List<string>();
            _newer = false;
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (!ES3.KeyExists(Key, file)) return;
                string raw;
                try { raw = ES3.Load<string>(Key, file, ""); }
                catch (Exception e)
                {
                    ModLog.Warn($"Could not read grown slime save data: {e.Message}");
                    BackUp(file, null);
                    return;
                }
                var read = GrownSlimeSave.Read(raw);
                if (read.Warning != null)
                    ModLog.Warn(read.Warning);
                if (read.Status == GrownLoadStatus.Unreadable) { BackUp(file, raw); return; }
                if (read.Status == GrownLoadStatus.Newer) { _newer = true; return; }
                _kept = read.Kept.ToList();
                foreach (var name in read.Removed)
                    ModLog.Info(RemovedKinds.LogLine(name));
                var spawned = 0;
                var changed = false;
                var index = 0;
                foreach (var record in read.Records)
                {
                    var ok = false;
                    try
                    {
                        if (KindConverter.TryConvertRecord(record, index++)) changed = true;
                        if (RefreshStage(record)) changed = true;
                        ok = Spawner != null && Spawner(record);
                    }
                    catch (Exception e)
                    {
                        ModLog.Warn($"Could not spawn a grown slime ({record.Kind}): {e.Message}");
                    }
                    if (ok) spawned++;
                    else _unspawned.Add(record);
                }
                if (changed) Save();
                ModLog.Info($"Loaded {read.Records.Length} grown slime(s) ({spawned} spawned).");
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not load grown slimes: {e.Message}");
            }
        }

        /// <summary>Copies unreadable save data to a backup key once, before any save can overwrite it.</summary>
        private static void BackUp(string file, string? raw)
        {
            try
            {
                if (raw != null && !ES3.KeyExists(BackupKey, file)) ES3.Save<string>(BackupKey, raw, file);
                ModLog.Warn($"Unreadable grown slime data is kept under the save key {BackupKey}.");
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not back up unreadable grown slime data: {e.Message}");
            }
        }

        /// <summary>Gives a loaded slime the stage its fed total earns under the current costs. Returns true when it changed.</summary>
        private static bool RefreshStage(GrownSlimeRecord record)
        {
            if (!SlimeKinds.TryParse(record.Kind, out var kind)) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            int stage = SizeStages.StageFor(record.Fed, cfg.GrowthCostFor(kind), SizeConfig.CostsFor(kind));
            if (stage == record.SizeStage) return false;
            ModLog.Debug($"A {record.Kind} slime changed from size stage {record.SizeStage + 1} to {stage + 1} to match its fed total of {record.Fed}.");
            record.SizeStage = stage;
            return true;
        }

        public static void Clear(bool deleteKey)
        {
            Registered.Clear();
            _unspawned = new List<GrownSlimeRecord>();
            _kept = new List<string>();
            _newer = false;
            Cleared?.Invoke();
            if (!deleteKey || !IsHost()) return;
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (ES3.KeyExists(Key, file)) ES3.DeleteKey(Key, file);
                if (ES3.KeyExists(BackupKey, file)) ES3.DeleteKey(BackupKey, file);
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not clear grown slimes: {e.Message}");
            }
        }
    }
}
