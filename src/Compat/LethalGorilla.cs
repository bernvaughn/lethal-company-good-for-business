using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Lethal Gorilla (bcs4313). Everything is by reflection: no compile-time reference, so this mod loads
    /// and runs without it. A gorilla attacks once its "anger" reaches 100. A calm gorilla gets anger 0 on the host
    /// and no new anger, so its own code leaves the attack states. The mod's own tame (isFriendly) is not used.
    /// Any failure turns the calm off and leaves the gorilla vanilla.
    /// </summary>
    internal static class LethalGorilla
    {
        public const string Guid = "bcs4313_Gorilla";
        private const string AiTypeName = "Gorilla.src.GorillaAI";
        private const string PluginTypeName = "Gorilla.Plugin";

        private static Type? _aiType;
        private static FieldInfo? _anger;
        private static FieldInfo? _friendly;
        private static bool _broken;
        private static Item? _banana;
        private static bool _bananaLooked;
        // Gorillas we saw calm on the last AI tick. A new anger value on one of these came from outside: a hit.
        private static readonly HashSet<ulong> SeenCalm = new HashSet<ulong>();

        public static bool Loaded => Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>True when the calm hooks are in place.</summary>
        public static bool CalmWorks => _aiType != null && !_broken;

        public static bool IsGorilla(EnemyAI? enemy) => enemy != null && _aiType != null && _aiType.IsInstanceOfType(enemy);

        public static bool IsTamed(EnemyAI enemy) => _friendly != null && _friendly.GetValue(enemy) is bool b && b;

        public static void Break(string why)
        {
            if (_broken) return;
            _broken = true;
            GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Banana Slime calm is off: {why}. Gorillas stay vanilla.");
        }

        public static void TryPatch(Harmony harmony)
        {
            if (!Loaded) return;
            try
            {
                _aiType = FindType(AiTypeName);
                if (_aiType == null) throw new MissingMemberException(AiTypeName);
                _anger = _aiType.GetField("anger", Reflect.All);
                if (_anger == null || _anger.FieldType != typeof(float)) throw new MissingFieldException(AiTypeName, "anger");
                _friendly = _aiType.GetField("isFriendly", Reflect.All);
                Hook(harmony, "DoAIInterval", nameof(DoAiPrefix));
                Hook(harmony, "AddAngerFromDist", nameof(SkipWhenCalm));
                Hook(harmony, "DetectNoise", nameof(SkipWhenCalm));
                Hook(harmony, "OnCollideWithPlayer", nameof(SkipWhenCalm));
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Banana Slimes can calm Lethal Gorilla gorillas.");
            }
            catch (Exception e)
            {
                _aiType = null;
                Break($"{e.GetType().Name}: {e.Message}");
            }
        }

        private static void Hook(Harmony harmony, string method, string prefix)
        {
            var target = _aiType!.GetMethod(method, Reflect.All | BindingFlags.DeclaredOnly);
            if (target == null) throw new MissingMethodException(AiTypeName, method);
            var pre = typeof(LethalGorilla).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic);
            harmony.Patch(target, prefix: new HarmonyMethod(pre));
        }

        private static Type? FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch (Exception) { /* a dynamic assembly may refuse */ }
            }
            return null;
        }

        /// <summary>The gorilla mod's banana item, or null. Read from its plugin field, then from the item list by name.</summary>
        public static Item? BananaItem()
        {
            if (_banana != null) return _banana;
            if (!Loaded) return null;
            try
            {
                var plugin = FindType(PluginTypeName);
                var field = plugin?.GetField("bananaItem", Reflect.All);
                _banana = field?.GetValue(null) as Item;
                if (_banana == null && StartOfRound.Instance != null)
                    _banana = StartOfRound.Instance.allItemsList?.itemsList?.FirstOrDefault(i =>
                        i != null && i.spawnPrefab != null && i.itemName != null && i.itemName.ToLowerInvariant().Contains("banana")
                        && i.itemName != Logic.BananaRules.SlimeBananaName);
            }
            catch (Exception e)
            {
                if (!_bananaLooked)
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not find the Lethal Gorilla banana ({e.GetType().Name}: {e.Message}). The Slime Banana is used.");
            }
            _bananaLooked = true;
            return _banana;
        }

        /// <summary>Every live gorilla in the round.</summary>
        public static List<EnemyAI> Gorillas()
        {
            var list = new List<EnemyAI>();
            var round = RoundManager.Instance;
            if (!CalmWorks || round == null) return list;
            foreach (var e in round.SpawnedEnemies)
                if (e != null && !e.isEnemyDead && IsGorilla(e) && e.NetworkObject != null && e.NetworkObject.IsSpawned) list.Add(e);
            return list;
        }

        // Harmony prefix. Host only. A calm gorilla gets anger 0, so its own code returns to patrol.
        private static void DoAiPrefix(EnemyAI __instance)
        {
            try
            {
                if (_broken || _anger == null || !GorillaCalm.IsHost || !__instance.IsOwner) return;
                ulong id = __instance.NetworkObjectId;
                if (IsTamed(__instance) || !GorillaCalm.IsCalm(id))
                {
                    SeenCalm.Remove(id);
                    return;
                }
                float anger = (float)_anger.GetValue(__instance)!;
                // Our patches stop all anger for a calm gorilla. Anger that is still there came from a hit.
                if (SeenCalm.Contains(id) && anger >= 1f)
                {
                    SeenCalm.Remove(id);
                    GorillaCalm.OnHit(id);
                    return;
                }
                SeenCalm.Add(id);
                if (anger != 0f) _anger.SetValue(__instance, 0f);
            }
            catch (Exception e)
            {
                Break($"{e.GetType().Name}: {e.Message}");
            }
        }

        // Harmony prefix. False skips the gorilla's own method.
        private static bool SkipWhenCalm(EnemyAI __instance)
        {
            try
            {
                if (_broken || !GorillaCalm.IsHost || !__instance.IsOwner) return true;
                return !(GorillaCalm.IsCalm(__instance.NetworkObjectId) && !IsTamed(__instance));
            }
            catch (Exception e)
            {
                Break($"{e.GetType().Name}: {e.Message}");
                return true;
            }
        }
    }
}
