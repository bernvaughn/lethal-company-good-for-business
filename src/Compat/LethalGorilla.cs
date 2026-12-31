using System;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Logic.SoftMods;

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
        private static readonly SoftLink Link = SoftMods.For(ModSpecs.Gorilla);
        private static bool _resolved;
        private static Type? _type;
        private static MethodInfo? _enter;
        private static FieldInfo? _target, _anger, _grappling, _treeHop, _friendly, _alertRange;

        /// <summary>True when Lethal Gorilla is installed and every member this mod reads was found.</summary>
        public static bool Loaded => Link.Ready;

        /// <summary>Plugin Awake: resolve once. The link logs exactly one line.</summary>
        public static void Init() => Resolve();

        private static void Resolve()
        {
            if (_resolved || !Link.Ready) return;
            _resolved = true;
            _type = Link.TypeOf(ModSpecs.GorillaType);
            _enter = Link.Member(ModSpecs.GorillaType, "EnterEnemyAggro") as MethodInfo;
            _target = Link.Member(ModSpecs.GorillaType, "enemyAggroTarget") as FieldInfo;
            _anger = Link.Member(ModSpecs.GorillaType, "anger") as FieldInfo;
            _grappling = Link.Member(ModSpecs.GorillaType, "grappling") as FieldInfo;
            _treeHop = Link.Member(ModSpecs.GorillaType, "treeHopActive") as FieldInfo;
            _friendly = Link.Member(ModSpecs.GorillaType, "isFriendly") as FieldInfo;
            _alertRange = Link.Member(ModSpecs.GorillaType, "allyAlertRange") as FieldInfo;
        }

        public static bool IsGorilla(EnemyAI? m)
        {
            if (m == null || !Link.Ready) return false;
            Resolve();
            return _type != null && _type.IsInstanceOfType(m);
        }

        private static bool Flag(FieldInfo? f, EnemyAI g) => f != null && f.GetValue(g) is true;

        public static bool ChasesPlayer(EnemyAI g) => IsGorilla(g) && Logic.GorillaDraw.ChasesPlayer(g.currentBehaviourStateIndex);

        public static bool TargetsSlime(EnemyAI g, EnemyAI slime)
        {
            if (!IsGorilla(g) || _target == null) return false;
            return Link.Guard(() => g.currentBehaviourStateIndex == (int)Logic.GorillaState.EnemyAggro && ReferenceEquals(_target.GetValue(g), slime), false, "reading enemyAggroTarget");
        }

        /// <summary>Host only. Puts the gorilla into its EnemyAggro state with the slime as target.</summary>
        public static bool TakeTarget(EnemyAI g, EnemyAI slime, out string? why)
        {
            why = null;
            try
            {
                Resolve();
                if (!Link.Ready) { why = "Lethal Gorilla link is off"; return false; }
                if (TargetsSlime(g, slime)) return true;
                why = Logic.GorillaDraw.WhyNotSettable(g.currentBehaviourStateIndex, Flag(_grappling, g), Flag(_treeHop, g), Flag(_friendly, g));
                if (why != null) return false;
                _enter!.Invoke(g, new object[] { slime });
                if (TargetsSlime(g, slime)) return true;
                why = $"the gorilla did not switch (state {g.currentBehaviourStateIndex})";
                return false;
            }
            catch (Exception e) { why = e.InnerException?.Message ?? e.Message; Link.Fail("EnterEnemyAggro failed (" + why + ")"); return false; }
        }

        /// <summary>Keeps the slime as target: the gorilla leaves EnemyAggro when its anger falls to 20.</summary>
        public static void KeepTarget(EnemyAI g, EnemyAI slime)
        {
            if (_anger != null && TargetsSlime(g, slime)) Link.Guard(() => { _anger.SetValue(g, 120f); return true; }, false, "setting anger");
        }

        /// <summary>The other live gorillas within the mod's own pack alert range of the leader.</summary>
        public static List<EnemyAI> Pack(EnemyAI leader)
        {
            var list = new List<EnemyAI>();
            try
            {
                var enemies = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                if (enemies == null) return list;
                float range = _alertRange is { IsStatic: true } && _alertRange.GetValue(null) is float r && r > 0f ? r : DefaultAlertRange;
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
            catch (Exception e) { Link.Fail("pack lookup failed (" + e.Message + ")"); }
            return list;
        }
    }
}
