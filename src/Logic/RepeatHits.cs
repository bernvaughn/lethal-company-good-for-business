using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Remembers the last hits on one slime. The second hit from the same source within the window is a repeat.</summary>
    public sealed class RepeatHits
    {
        public const float WindowSeconds = 5f;
        private readonly List<(string key, float at)> _hits = new List<(string, float)>();

        /// <summary>Notes a hit. True when the same source hit the slime before within the window.</summary>
        public bool Note(string key, float now)
        {
            _hits.RemoveAll(h => now - h.at > WindowSeconds);
            bool repeat = false;
            foreach (var h in _hits) if (h.key == key) { repeat = true; break; }
            _hits.Add((key, now));
            return repeat;
        }

        public void Clear() => _hits.Clear();
    }

    /// <summary>Names the source of a hit that did not come through a slime-aware path. Pure string rules.</summary>
    public static class HitSource
    {
        public const string Unknown = "unknown";
        /// <summary>A hit record is fresh for this long.</summary>
        public const float FreshSeconds = 1.5f;

        /// <summary>"name (Type)", or just one of them, or "unknown" when both are empty.</summary>
        public static string Name(string? objectName, string? typeName)
        {
            bool o = !string.IsNullOrWhiteSpace(objectName), t = !string.IsNullOrWhiteSpace(typeName);
            if (o && t) return objectName!.Replace("(Clone)", "").Trim() + " (" + typeName + ")";
            if (t) return typeName!;
            if (o) return objectName!.Replace("(Clone)", "").Trim();
            return Unknown;
        }

        private static readonly string[] SkipPrefixes =
        {
            "GoodForBusiness.", "UnityEngine.", "Unity.", "System.", "HarmonyLib.", "MonoMod.", "Mono.", "BepInEx.", "DMD<",
        };

        /// <summary>
        /// The first stack frame type that is not ours, Unity, Netcode, Harmony, System or the EnemyAI base.
        /// The frames come in call order, the nearest caller first.
        /// </summary>
        public static string? FromStack(IReadOnlyList<string> declaringTypes)
        {
            if (declaringTypes == null) return null;
            foreach (var t in declaringTypes)
            {
                if (string.IsNullOrEmpty(t)) continue;
                if (t == "EnemyAI" || t.StartsWith("Dummy", StringComparison.Ordinal) || t.Contains("__rpc_")) continue;
                bool skip = false;
                foreach (var p in SkipPrefixes) if (t.StartsWith(p, StringComparison.Ordinal)) { skip = true; break; }
                if (skip) continue;
                if (t.StartsWith("Netcode", StringComparison.Ordinal) || t.StartsWith("NetworkBehaviour", StringComparison.Ordinal)) continue;
                if (t == "RoundManager" || t == "StartOfRound") continue;
                return t;
            }
            return null;
        }
    }
}
