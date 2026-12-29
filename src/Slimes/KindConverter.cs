using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host side of the unavailable-kind conversion. One snapshot of kind availability lasts from a load
    /// to the next load, so a setting changed mid-session counts at the next load only.
    /// </summary>
    internal static class KindConverter
    {
        private static bool _ready;
        private static bool _enabled;
        private static string? _saveFile;
        private static Dictionary<SlimeType, KindState> _states = new Dictionary<SlimeType, KindState>();
        private static Dictionary<SlimeType, int> _costs = new Dictionary<SlimeType, int>();
        private static IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> _table
            = new List<(SlimeType, bool, int)>();
        private static Dictionary<SlimeType, int[]> _extras = new Dictionary<SlimeType, int[]>();
        private static readonly Dictionary<SlimeType, int> Counts = new Dictionary<SlimeType, int>();

        public static void BeginLoad()
        {
            Take();
            Counts.Clear();
        }

        private static void Take()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            _enabled = cfg.ConvertUnavailableKinds.Value;
            _saveFile = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.currentSaveFileName : "";
            _states = new Dictionary<SlimeType, KindState>();
            _costs = new Dictionary<SlimeType, int>();
            _extras = new Dictionary<SlimeType, int[]>();
            foreach (var def in SlimeKindTable.All)
            {
                _states[def.Kind] = cfg.KindStateOf(def);
                _costs[def.Kind] = cfg.GrowthCostFor(def.Kind);
                _extras[def.Kind] = SizeConfig.CostsFor(def.Kind);
            }
            var rows = new List<(SlimeType, bool, int)>();
            foreach (var r in cfg.EggKindTable())
                rows.Add((r.Kind, _states.TryGetValue(r.Kind, out var s) && s == KindState.On, r.Weight));
            _table = rows;
            _ready = true;
        }

        private static int CostOf(SlimeType kind) => _costs.TryGetValue(kind, out var c) ? c : GrowthCostRules.DefaultGrowthCost;

        private static int[] ExtraOf(SlimeType kind) => _extras.TryGetValue(kind, out var e) ? e : SizeConfig.Costs;

        private static bool Unavailable(SlimeType kind, out KindState why)
        {
            if (!_ready) Take();
            why = KindState.On;
            if (!_enabled || kind == SlimeType.None) return false;
            if (!_states.TryGetValue(kind, out why)) return false;
            return KindConversion.IsUnavailable(why);
        }

        private static bool Pick(SlimeType from, string what, int raw, float x, float y, float z, out SlimeType to)
        {
            to = KindConversion.PickReplacement(_table, KindConversion.Seed(_saveFile, what, raw, x, y, z));
            return to != SlimeType.None && to != from;
        }

        private static void Note(SlimeType from, KindState why, SlimeType to, string form)
        {
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {KindConversion.LogLine(from, why, to, form)}");
            Counts[from] = (Counts.TryGetValue(from, out var n) ? n : 0) + 1;
        }

        public static bool TryConvertEgg(ref SlimeType kind, int raw, Vector3 pos)
        {
            if (!Unavailable(kind, out var why)) return false;
            if (!Pick(kind, "egg", raw, pos.x, pos.y, pos.z, out var to)) return false;
            Note(kind, why, to, "egg");
            kind = to;
            return true;
        }

        public static bool TryConvertBaby(ref SlimeType kind, ref int fed, bool grown, int raw, Vector3 pos)
        {
            if (!Unavailable(kind, out var why)) return false;
            if (!Pick(kind, "baby", raw, pos.x, pos.y, pos.z, out var to)) return false;
            fed = KindConversion.MapBabyFed(fed, grown, CostOf(kind), CostOf(to), ExtraOf(kind), ExtraOf(to));
            Note(kind, why, to, "baby");
            kind = to;
            return true;
        }

        public static bool TryConvertRecord(GrownSlimeRecord r, int index)
        {
            if (!SlimeKinds.TryParse(r.Kind, out var kind)) return false;
            if (!Unavailable(kind, out var why)) return false;
            if (!Pick(kind, "grown" + index, 0, r.X, r.Y, r.Z, out var to)) return false;
            KindConversion.Convert(r, to, CostOf(kind), CostOf(to), ExtraOf(kind), ExtraOf(to));
            Note(kind, why, to, KindConversion.StageForm(r.SizeStage));
            return true;
        }

        public static void EndLoad()
        {
            var text = KindConversion.Notice(Counts);
            Counts.Clear();
            if (text == null) return;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {text}.");
            var host = GoodForBusinessPlugin.Instance;
            if (host != null) host.StartCoroutine(ShowTip(text));
        }

        private static IEnumerator ShowTip(string text)
        {
            for (int i = 0; i < 60 && HUDManager.Instance == null; i++) yield return new WaitForSeconds(1f);
            if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Slime kinds changed", text);
        }
    }
}
