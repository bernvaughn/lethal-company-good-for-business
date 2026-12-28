using System.Collections.Generic;
using System.Text;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Logs, once per change, what Hung to Dry reports for wrapped players and why each Rescue Slime does or does
    /// not go. When no Rescue Slime goes to a wrapped player, one summary line says why for each slime.
    /// </summary>
    internal static class RescueWatch
    {
        private struct Report { public float At; public bool Goes; public string Text; public string Name; }

        private static readonly Dictionary<int, Report> Reports = new Dictionary<int, Report>();
        private static readonly Dictionary<int, string> Seen = new Dictionary<int, string>();
        private static readonly List<PlayerControllerB> Players = new List<PlayerControllerB>();
        private static float _next;
        private static float _firstWrapped = -1f;
        private static string _lastSummary = "";

        /// <summary>Anyone is wrapped or hung now (as of the last tick).</summary>
        internal static bool AnyWrapped { get; private set; }

        /// <summary>At bind: the Hung to Dry version and API version.</summary>
        internal static void LogVersion(System.Type? api)
        {
            string version = "unknown";
            try { if (Chainloader.PluginInfos.TryGetValue(HungToDry.Guid, out var info)) version = info.Metadata.Version.ToString(); } catch { }
            string apiVersion = "unknown";
            try { apiVersion = api?.GetField("ApiVersion", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetRawConstantValue()?.ToString() ?? "unknown"; } catch { }
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Hung to Dry version {version}, API version {apiVersion}.");
        }

        /// <summary>A Rescue Slime tells why it does or does not go. The slime has no reasons to give when nobody is wrapped.</summary>
        internal static void Note(BusinessGooAI slime, bool goes, string text)
        {
            Reports[slime.GetInstanceID()] = new Report { At = Time.time, Goes = goes, Text = text, Name = slime.IsTooBig ? "too big" : "grown" };
        }

        /// <summary>A slime logs a line only when its text differs from the last it logged. Returns true when it should log.</summary>
        internal static bool Changed(BusinessGooAI slime, string key)
        {
            int id = slime.GetInstanceID();
            if (Seen.TryGetValue(id, out var old) && old == key) return false;
            Seen[id] = key;
            return true;
        }

        /// <summary>Once a second: log wrap starts and ends, and the summary when no Rescue Slime goes.</summary>
        internal static void Tick(StartOfRound round)
        {
            if (Time.time < _next) return;
            _next = Time.time + 1f;
            if (!HungToDryApi.TryGetWrapped(Players)) { AnyWrapped = false; return; }
            var now = new Dictionary<int, string>();
            foreach (var p in Players)
            {
                if (p == null) continue;
                int index = System.Array.IndexOf(round.allPlayerScripts, p);
                if (index < 0) continue;
                var cocoon = HungToDryApi.CocoonPosition(p);
                now[index] = $"{p.playerUsername}: wrapped={HungToDryApi.IsWrapped(p)} hung={HungToDryApi.IsHung(p)} ground={HungToDryApi.IsOnGround(p)} buried={HungToDryApi.IsBuried(p)} dormant={HungToDryApi.IsDormant(p)} dead={p.isPlayerDead} {(p.isInsideFactory ? "inside" : "outside")} cocoon={(cocoon.HasValue ? cocoon.Value.ToString("0") : "none")}";
            }
            foreach (var kv in now)
                if (!_wrapState.TryGetValue(kv.Key, out var old) || Flags(old) != Flags(kv.Value))
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Hung to Dry reports {(old == null ? "a wrapped player" : "a change")}: {kv.Value}");
            foreach (var kv in _wrapState)
                if (!now.ContainsKey(kv.Key)) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Hung to Dry reports the player is no longer wrapped: {kv.Value.Split(':')[0]}");
            _wrapState.Clear();
            foreach (var kv in now) _wrapState[kv.Key] = kv.Value;

            AnyWrapped = now.Count > 0;
            if (!AnyWrapped) { _firstWrapped = -1f; _lastSummary = ""; Reports.Clear(); return; }
            if (_firstWrapped < 0f) _firstWrapped = Time.time;
            bool anyGoes = false;
            var sb = new StringBuilder();
            foreach (var r in Reports.Values)
            {
                if (Time.time - r.At > 3f) continue;
                if (r.Goes) anyGoes = true;
                sb.Append(r.Name).Append(" slime ").Append(r.Text).Append("; ");
            }
            if (anyGoes || Time.time - _firstWrapped < 2f) return;
            string summary = sb.Length == 0 ? "no Rescue Slime is running the rescue (none exists, or all are away, at home or stopped)" : sb.ToString();
            if (summary == _lastSummary) return;
            _lastSummary = summary;
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] No Rescue Slime goes to a wrapped player: " + summary);
        }

        private static readonly Dictionary<int, string> _wrapState = new Dictionary<int, string>();

        private static string Flags(string s) { int i = s.IndexOf(" cocoon=", System.StringComparison.Ordinal); return i < 0 ? s : s.Substring(0, i); }
    }
}
