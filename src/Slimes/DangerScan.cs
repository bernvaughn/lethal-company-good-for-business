using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. One shared list of the places slimes keep clear of: listed monsters, bee hives and active turrets.
    /// It refreshes at most once a second. The idle check, the landing plan, the detour and the Porter read it.
    /// </summary>
    public static class DangerScan
    {
        private static float _at = -10f;
        private static readonly List<DangerZone> All = new List<DangerZone>();
        private static readonly List<DangerZone> NoBees = new List<DangerZone>();
        private static readonly List<(Vector3 pos, Vector3 fwd)> Fire = new List<(Vector3, Vector3)>();

        private static void Refresh()
        {
            if (Time.time - _at < 1f && Time.time >= _at) return;
            _at = Time.time;
            All.Clear(); NoBees.Clear(); Fire.Clear();
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (cfg == null) return;
            var keep = SlimeCombat.ParseNames(cfg.MonstersToAlwaysKeepClearOf.Value);
            var ignored = SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value);
            var harmless = SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value);
            float r = Mathf.Max(cfg.KeepClearMeters.Value, cfg.AlwaysKeepClearMeters.Value);
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list != null)
                foreach (var e in list)
                {
                    if (e == null || e.isEnemyDead || e is BusinessGooAI) continue;
                    var name = e.enemyType != null ? e.enemyType.enemyName : null;
                    if (!SlimeCombat.KeepsClearOf(name, SlimeType.Equipment, false, keep, ignored, ignored, harmless)) continue;
                    Add(new DangerZone { Name = name!.Trim(), Pos = (e.transform.position.x, e.transform.position.z), Range = r }, name.EndsWith("Bees", System.StringComparison.OrdinalIgnoreCase));
                }
            if (keep.Contains(SlimeCombat.RedLocustBees) && !ignored.Contains(SlimeCombat.RedLocustBees) && !harmless.Contains(SlimeCombat.RedLocustBees))
                foreach (var bees in Object.FindObjectsOfType<RedLocustBees>())
                {
                    if (bees == null || bees.hive == null) continue;
                    var h = bees.hive.transform.position;
                    Add(new DangerZone { Name = SlimeCombat.RedLocustBees, Pos = (h.x, h.z), Range = r, Fixed = true }, true);
                }
            foreach (var t in Object.FindObjectsOfType<Turret>())
            {
                if (t == null || !t.turretActive) continue;
                var aim = t.aimPoint != null ? t.aimPoint : t.transform;
                var origin = t.centerPoint != null ? t.centerPoint.position : t.transform.position;
                Fire.Add((origin, aim.forward));
                if (!keep.Contains(SlimeCombat.TurretName) || ignored.Contains(SlimeCombat.TurretName)) continue;
                Add(new DangerZone
                {
                    Name = SlimeCombat.TurretName, Pos = (origin.x, origin.z), Forward = (aim.forward.x, aim.forward.z),
                    Range = Mathf.Max(r, 1f), HalfAngleDeg = DangerZones.TurretHalfAngleDeg + DangerZones.TurretMarginDeg, Fixed = true,
                }, false);
            }
        }

        private static void Add(DangerZone z, bool bees)
        {
            All.Add(z);
            if (!bees) NoBees.Add(z);
        }

        /// <summary>The zones for a slime of this kind. A Bee Lover Slime does not keep clear of bees. Do not change the list.</summary>
        public static IReadOnlyList<DangerZone> Zones(SlimeType kind)
        {
            Refresh();
            return kind == SlimeType.BeeLover ? NoBees : All;
        }

        /// <summary>The name of an active turret whose fire covers the point (within the real fire range), or null.</summary>
        public static string? FiringTurretCovering(Vector3 p)
        {
            Refresh();
            foreach (var (pos, fwd) in Fire)
                if (DangerZones.Covers((pos.x, pos.z), (fwd.x, fwd.z), DangerZones.TurretRange, DangerZones.TurretHalfAngleDeg + 5f, (p.x, p.z)))
                    return SlimeCombat.TurretName;
            return null;
        }

        /// <summary>True when an active turret's fire covers the point.</summary>
        public static bool ActiveTurretCovers(Vector3 p) => FiringTurretCovering(p) != null;

        /// <summary>The position of the nearest active turret that covers the point, for a hit source.</summary>
        public static bool TryTurretAt(Vector3 p, out Vector3 turretPos)
        {
            Refresh();
            turretPos = default;
            float best = float.PositiveInfinity;
            foreach (var (pos, fwd) in Fire)
            {
                if (!DangerZones.Covers((pos.x, pos.z), (fwd.x, fwd.z), DangerZones.TurretRange, DangerZones.TurretHalfAngleDeg + 5f, (p.x, p.z))) continue;
                float d = (pos - p).sqrMagnitude;
                if (d < best) { best = d; turretPos = pos; }
            }
            return best < float.PositiveInfinity;
        }

        public static void Reset() { _at = -10f; All.Clear(); NoBees.Clear(); Fire.Clear(); }
    }
}
