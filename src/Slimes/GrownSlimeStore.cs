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
        private static List<GrownSlimeRecord> _unspawned = new List<GrownSlimeRecord>();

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
                var records = Registered.Select(s => s.ToRecord()).Concat(_unspawned).ToList();
                ES3.Save<string>(Key, GrownSlimeSave.Write(records), GameNetworkManager.Instance.currentSaveFileName);
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not save grown slimes: {e.Message}");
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

        public static void Load()
        {
            if (!IsHost()) return;
            Registered.Clear();
            _unspawned = new List<GrownSlimeRecord>();
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (!ES3.KeyExists(Key, file)) return;
                var read = GrownSlimeSave.Read(ES3.Load<string>(Key, file, ""));
                if (read.Warning != null)
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] {read.Warning}");
                foreach (var name in read.Removed)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {RemovedKinds.LogLine(name)}");
                var spawned = 0;
                var changed = false;
                var index = 0;
                foreach (var record in read.Records)
                {
                    if (KindConverter.TryConvertRecord(record, index++)) changed = true;
                    if (RefreshStage(record)) changed = true;
                    var ok = false;
                    try { ok = Spawner != null && Spawner(record); }
                    catch (Exception e)
                    {
                        GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not spawn a grown slime: {e.Message}");
                    }
                    if (ok) spawned++;
                    else _unspawned.Add(record);
                }
                if (changed) Save();
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Loaded {read.Records.Length} grown slime(s) ({spawned} spawned).");
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not load grown slimes: {e.Message}");
            }
        }

        /// <summary>Gives a loaded slime the stage its fed total earns under the current costs. Returns true when it changed.</summary>
        private static bool RefreshStage(GrownSlimeRecord record)
        {
            if (!SlimeKinds.TryParse(record.Kind, out var kind)) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            int stage = SizeStages.StageFor(record.Fed, cfg.GrowthCostFor(kind), SizeConfig.CostsFor(kind));
            if (stage == record.SizeStage) return false;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] A {record.Kind} slime changed from size stage {record.SizeStage + 1} to {stage + 1} to match its fed total of {record.Fed}.");
            record.SizeStage = stage;
            return true;
        }

        public static void Clear(bool deleteKey)
        {
            Registered.Clear();
            _unspawned = new List<GrownSlimeRecord>();
            Cleared?.Invoke();
            if (!deleteKey || !IsHost()) return;
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (ES3.KeyExists(Key, file)) ES3.DeleteKey(Key, file);
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not clear grown slimes: {e.Message}");
            }
        }
    }
}
