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
        /// <summary>The game day of the last Prospector return. One return per day for the whole crew. -1 means never.</summary>
        public const string ProspectorDayKey = "GfbProspectorReturnDay";

        public static int ProspectorReturnDay { get; set; } = -1;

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
                ES3.Save<int>(ProspectorDayKey, ProspectorReturnDay, GameNetworkManager.Instance.currentSaveFileName);
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not save grown slimes: {e.Message}");
            }
        }

        public static void SaveProspectorDay()
        {
            if (!IsHost()) return;
            try { ES3.Save<int>(ProspectorDayKey, ProspectorReturnDay, GameNetworkManager.Instance.currentSaveFileName); }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not save the Prospector return day: {e.Message}");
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
                ProspectorReturnDay = ES3.KeyExists(ProspectorDayKey, file) ? ES3.Load<int>(ProspectorDayKey, file, -1) : -1;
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

        public static void Clear(bool deleteKey)
        {
            Registered.Clear();
            _unspawned = new List<GrownSlimeRecord>();
            Cleared?.Invoke();
            ProspectorReturnDay = -1;
            if (!deleteKey || !IsHost()) return;
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (ES3.KeyExists(Key, file)) ES3.DeleteKey(Key, file);
                if (ES3.KeyExists(ProspectorDayKey, file)) ES3.DeleteKey(ProspectorDayKey, file);
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not clear grown slimes: {e.Message}");
            }
        }
    }
}
