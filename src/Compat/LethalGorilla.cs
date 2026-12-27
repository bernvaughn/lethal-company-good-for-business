using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to Lethal Gorilla 1.4.1 (Gorilla.src.GorillaAI). Reflection only, so there is no hard dependency.
    /// A gorilla takes a monster as target through its own EnemyAggro state (5). Any missing member turns targeting off.
    /// </summary>
    internal static class LethalGorilla
    {
        public const string Guid = "bcs4313_Gorilla";
        private const float DefaultAlertRange = 55f;
        private static bool? _loaded;
        private static bool _resolved;
        private static string? _broken;
        private static Type? _type;
        private static MethodInfo? _enter;
        private static FieldInfo? _target, _anger, _grappling, _treeHop, _friendly, _alertRange;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>Plugin Awake: resolve once and log exactly one line.</summary>
        public static void Init()
        {
            if (!Loaded) { GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Lethal Gorilla not installed; gorilla targeting off."); return; }
            Resolve();
            if (_broken == null) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Distraction Slimes can draw Lethal Gorilla gorillas.");
            else GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Lethal Gorilla gorilla targeting off: " + _broken);
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _type = Reflect.FindTypeAnywhere("Gorilla.src.GorillaAI");
                if (_type == null) { _broken = "Gorilla.src.GorillaAI not found"; return; }
                _enter = _type.GetMethod("EnterEnemyAggro", Reflect.All, null, new[] { typeof(EnemyAI) }, null);
                _target = _type.GetField("enemyAggroTarget", Reflect.All);
                _anger = _type.GetField("anger", Reflect.All);
                _grappling = _type.GetField("grappling", Reflect.All);
                _treeHop = _type.GetField("treeHopActive", Reflect.All);
                _friendly = _type.GetField("isFriendly", Reflect.All);
                _alertRange = _type.GetField("allyAlertRange", Reflect.All);
                string? missing = _enter == null ? "EnterEnemyAggro" : _target == null ? "enemyAggroTarget" : _anger == null ? "anger"
                    : _grappling == null ? "grappling" : _treeHop == null ? "treeHopActive" : _friendly == null ? "isFriendly" : null;
                if (missing != null) _broken = missing + " not found";
            }
            catch (Exception e) { _broken = e.Message; }
        }

        public static bool IsGorilla(EnemyAI? m)
        {
            if (m == null || !Loaded) return false;
            Resolve();
            return _type != null && _type.IsInstanceOfType(m);
        }

        private static bool Flag(FieldInfo? f, EnemyAI g) => f != null && f.GetValue(g) is true;

        public static bool ChasesPlayer(EnemyAI g) => IsGorilla(g) && Logic.GorillaDraw.ChasesPlayer(g.currentBehaviourStateIndex);

        public static bool TargetsSlime(EnemyAI g, EnemyAI slime)
        {
            try { return IsGorilla(g) && _target != null && g.currentBehaviourStateIndex == (int)Logic.GorillaState.EnemyAggro && ReferenceEquals(_target.GetValue(g), slime); }
            catch { return false; }
        }

        /// <summary>Host only. Puts the gorilla into its EnemyAggro state with the slime as target.</summary>
        public static bool TakeTarget(EnemyAI g, EnemyAI slime, out string? why)
        {
            why = null;
            try
            {
                Resolve();
                if (_broken != null) { why = _broken; return false; }
                if (TargetsSlime(g, slime)) return true;
                why = Logic.GorillaDraw.WhyNotSettable(g.currentBehaviourStateIndex, Flag(_grappling, g), Flag(_treeHop, g), Flag(_friendly, g));
                if (why != null) return false;
                _enter!.Invoke(g, new object[] { slime });
                if (TargetsSlime(g, slime)) return true;
                why = $"the gorilla did not switch (state {g.currentBehaviourStateIndex})";
                return false;
            }
            catch (Exception e) { why = e.InnerException?.Message ?? e.Message; return false; }
        }

        /// <summary>Keeps the slime as target: the gorilla leaves EnemyAggro when its anger falls to 20.</summary>
        public static void KeepTarget(EnemyAI g, EnemyAI slime)
        {
            try { if (TargetsSlime(g, slime) && _anger != null) _anger.SetValue(g, 120f); }
            catch { }
        }

        /// <summary>The other live gorillas within the mod's own pack alert range of the leader.</summary>
        public static List<EnemyAI> Pack(EnemyAI leader)
        {
            var list = new List<EnemyAI>();
            try
            {
                var enemies = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                if (enemies == null) return list;
                float range = _alertRange?.GetValue(null) is float r && r > 0f ? r : DefaultAlertRange;
                var others = new List<EnemyAI>();
                var spots = new List<(float x, float z)>();
                foreach (var e in enemies)
                {
                    if (e == null || e == leader || e.isEnemyDead || !IsGorilla(e)) continue;
                    others.Add(e);
                    spots.Add((e.transform.position.x, e.transform.position.z));
                }
                foreach (int i in Logic.GorillaDraw.PackMembers((leader.transform.position.x, leader.transform.position.z), spots, range)) list.Add(others[i]);
            }
            catch { }
            return list;
        }
    }
}
