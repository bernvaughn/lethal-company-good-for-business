using System;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Compat;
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

        /// <summary>One active turret and its state, as read from the game.</summary>
        public struct TurretInfo
        {
            public Turret Turret;
            public Vector3 Origin;
            public Vector3 Aim;
            public Vector3 AimForward;
            public (float x, float z) Facing;
            public float RotationRange;
            public TurretState State;
            public DangerZone Zone;
            public bool HasZone;
        }

        private static readonly List<TurretInfo> Turrets = new List<TurretInfo>();
        private static readonly List<DangerZone> TurretOnly = new List<DangerZone>();
        /// <summary>One job zone per active turret (the whole sweep at fire range), and the turret behind each.</summary>
        private static readonly List<DangerZone> JobZones = new List<DangerZone>();
        private static readonly List<Turret> JobTurrets = new List<Turret>();
        private static bool _faLooked;
        private static FieldInfo? _faTarget;

        private static void FindFairAi()
        {
            if (_faLooked) return;
            _faLooked = true;
            var t = Reflect.FindType("FairAI", "FairAI.FAIR_AI");
            _faTarget = t?.GetField("targetWithRotation", Reflect.All);
        }

        private static void Refresh()
        {
            if (Time.time - _at < 0.5f && Time.time >= _at)
            {
                // A switch or despawn invalidates all views, including the cached escape zones.
                bool valid = true;
                foreach (var turret in JobTurrets)
                    if (!IsActive(turret)) { valid = false; break; }
                if (valid) return;
            }
            _at = Time.time;
            All.Clear(); NoBees.Clear(); Turrets.Clear(); TurretOnly.Clear(); JobZones.Clear(); JobTurrets.Clear();
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (cfg == null) return;
            var keep = SlimeCombat.ParseNames(cfg.MonstersToAlwaysKeepClearOf.Value);
            var notHostile = SlimeCombat.ParseNames(cfg.CreaturesNotHostileToPlayers.Value);
            float r = Mathf.Max(cfg.KeepClearMeters.Value, cfg.AlwaysKeepClearMeters.Value);
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list != null)
                foreach (var e in list)
                {
                    if (e == null || e.isEnemyDead || e is BusinessGooAI) continue;
                    var name = e.enemyType != null ? e.enemyType.enemyName : null;
                    if (!SlimeCombat.KeepsClearOf(name, SlimeType.Equipment, keep, notHostile)) continue;
                    Add(new DangerZone { Name = name!.Trim(), Pos = (e.transform.position.x, e.transform.position.z), Range = r }, name.EndsWith("Bees", System.StringComparison.OrdinalIgnoreCase));
                }
            if (keep.Contains(SlimeCombat.RedLocustBees) && !notHostile.Contains(SlimeCombat.RedLocustBees))
                foreach (var bees in UnityEngine.Object.FindObjectsOfType<RedLocustBees>())
                {
                    if (bees == null || bees.hive == null) continue;
                    var h = bees.hive.transform.position;
                    Add(new DangerZone { Name = SlimeCombat.RedLocustBees, Pos = (h.x, h.z), Range = r, Fixed = true }, true);
                }
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Turret>())
            {
                if (!IsActive(t)) continue;
                var aim = t.aimPoint != null ? t.aimPoint : t.transform;
                var facingT = t.forwardFacingPos != null ? t.forwardFacingPos : aim;
                var origin = t.centerPoint != null ? t.centerPoint.position : t.transform.position;
                var state = (TurretState)Mathf.Clamp((int)t.turretMode, 0, 3);
                var facing = (facingT.forward.x, facingT.forward.z);
                var info = new TurretInfo
                {
                    Turret = t, Origin = origin, Aim = aim.position, AimForward = aim.forward, Facing = facing,
                    RotationRange = t.rotationRange, State = state,
                };
                // Job targets keep clear of every active turret. This does not read MonstersToAlwaysKeepClearOf.
                JobZones.Add(TurretCone.JobZone((origin.x, origin.z), facing, t.rotationRange, state == TurretState.Berserk));
                JobTurrets.Add(t);
                if (keep.Contains(SlimeCombat.TurretName) && !notHostile.Contains(SlimeCombat.TurretName))
                {
                    info.Zone = TurretCone.Zone((origin.x, origin.z), facing, t.rotationRange, state);
                    info.HasZone = true;
                    Add(info.Zone, false);
                    TurretOnly.Add(info.Zone);
                }
                Turrets.Add(info);
            }
        }

        /// <summary>True when the zone belongs to this turret.</summary>
        public static bool IsZoneOf(DangerZone z, Turret? t)
        {
            if (t == null) return false;
            foreach (var info in Turrets)
                if (info.Turret == t && info.HasZone && Math.Abs(info.Zone.Pos.x - z.Pos.x) < 0.01f && Math.Abs(info.Zone.Pos.z - z.Pos.z) < 0.01f) return true;
            return false;
        }

        /// <summary>The turret that owns the zone, or null.</summary>
        public static Turret? TurretOfZone(DangerZone z)
        {
            foreach (var info in Turrets)
                if (info.HasZone && Math.Abs(info.Zone.Pos.x - z.Pos.x) < 0.01f && Math.Abs(info.Zone.Pos.z - z.Pos.z) < 0.01f) return info.Turret;
            return null;
        }

        /// <summary>The enemy that FairAI points this turret at, or null (also null without FairAI).</summary>
        public static EnemyAI? FairAiTargetOf(Turret t)
        {
            FindFairAi();
            if (_faTarget == null || t == null) return null;
            try
            {
                var comp = t.GetComponent(_faTarget.DeclaringType);
                return comp == null ? null : _faTarget.GetValue(comp) as EnemyAI;
            }
            catch (Exception e)
            {
                ModLog.WarnOnce("turret-target", $"FairAI turret target read problem: {e.Message}");
                return null;
            }
        }

        /// <summary>The turret zones only. Do not change the list.</summary>
        public static IReadOnlyList<DangerZone> TurretZones()
        {
            Refresh();
            return TurretOnly;
        }

        /// <summary>The turret zones without the one of <paramref name="skip"/>. Do not change the list.</summary>
        public static IReadOnlyList<DangerZone> TurretZonesExcept(Turret? skip)
        {
            Refresh();
            if (skip == null) return TurretOnly;
            var list = new List<DangerZone>();
            foreach (var z in TurretOnly) if (!IsZoneOf(z, skip)) list.Add(z);
            return list;
        }

        /// <summary>The aim point of the turret that owns the zone, or null.</summary>
        public static Vector3? AimOf(DangerZone z)
        {
            foreach (var t in Turrets)
                if (t.HasZone && Math.Abs(t.Zone.Pos.x - z.Pos.x) < 0.01f && Math.Abs(t.Zone.Pos.z - z.Pos.z) < 0.01f) return t.Aim;
            return null;
        }

        /// <summary>True when something solid is between the turret's aim point and the spot.</summary>
        public static bool Covered(DangerZone z, Vector3 spot, StartOfRound round)
        {
            var aim = AimOf(z);
            if (!aim.HasValue) return false;
            return Physics.Linecast(aim.Value, spot + Vector3.up * 0.5f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The active turret that FairAI points at this slime, or null (also null without FairAI).</summary>
        public static TurretInfo? TurretTargeting(EnemyAI slime)
        {
            Refresh();
            FindFairAi();
            if (_faTarget == null) return null;
            foreach (var info in Turrets)
            {
                try
                {
                    var comp = info.Turret.GetComponent(_faTarget.DeclaringType);
                    if (comp == null) continue;
                    if (ReferenceEquals(_faTarget.GetValue(comp), slime)) return info;
                }
                catch (Exception e)
                {
                    ModLog.WarnOnce("turret-target", $"FairAI turret target read problem: {e.Message}");
                    return null;
                }
            }
            return null;
        }

        /// <summary>The turret most likely to have hit a slime at p: the one that targets it, one whose fire ray passes it, else the nearest within 32 m.</summary>
        public static bool TurretHitting(EnemyAI slime, Vector3 p, out TurretInfo hit)
        {
            Refresh();
            hit = default;
            var targeting = TurretTargeting(slime);
            if (targeting.HasValue) { hit = targeting.Value; return true; }
            bool found = false;
            float best = float.PositiveInfinity;
            foreach (var info in Turrets)
            {
                if (info.State != TurretState.Firing && info.State != TurretState.Berserk) continue;
                var dir = info.State == TurretState.Berserk ? (p - info.Aim) : Quaternion.Euler(0f, -info.RotationRange / 3f, 0f) * info.AimForward;
                if (!TurretCone.OnRay((info.Aim.x, info.Aim.z), (dir.x, dir.z), (p.x, p.z), 0f)) continue;
                float d = (info.Origin - p).sqrMagnitude;
                if (d < best && d < 32f * 32f) { best = d; hit = info; found = true; }
            }
            if (found) return true;
            foreach (var info in Turrets)
            {
                float d = (info.Origin - p).sqrMagnitude;
                if (d < best && d < 32f * 32f) { best = d; hit = info; found = true; }
            }
            return found;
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
            => TurretCovering(p) != null ? SlimeCombat.TurretName : null;

        /// <summary>The active turret whose fire covers the point, or null.</summary>
        public static Turret? TurretCovering(Vector3 p)
        {
            Refresh();
            foreach (var info in Turrets)
                if (DangerZones.Covers((info.Origin.x, info.Origin.z), (info.AimForward.x, info.AimForward.z), DangerZones.TurretRange, DangerZones.TurretHalfAngleDeg + 5f, (p.x, p.z)))
                    return info.Turret;
            return null;
        }

        /// <summary>
        /// The active turret whose whole sweep covers the point at fire range, or null. The one check that every job target uses.
        /// It does not depend on where the turret aims now.
        /// </summary>
        public static Turret? TurretFireAt(Vector3 p, float bodyR = 0f)
        {
            Refresh();
            int i = TurretCone.CoveringIndex(JobZones, (p.x, p.z), bodyR);
            return i >= 0 ? JobTurrets[i] : null;
        }

        /// <summary>True when an active turret's fire covers the point (see <see cref="TurretFireAt"/>).</summary>
        public static bool ActiveTurretCovers(Vector3 p) => TurretFireAt(p) != null;

        /// <summary>True when the turret is still in the world and active.</summary>
        public static bool IsActive(Turret? t) => t != null && t.NetworkObject != null
            && TurretCone.Active(t.IsSpawned, t.turretActive, TurretAuraHold.IsHeld(t));

        /// <summary>True when the turret is in the world, whether it fires, is switched off or is held. A Porter may eat it then.</summary>
        public static bool IsTrapPresent(Turret? t) => t != null && t.NetworkObject != null && t.IsSpawned;

        /// <summary>The position of the nearest active turret that covers the point, for a hit source.</summary>
        public static bool TryTurretAt(Vector3 p, out Vector3 turretPos)
        {
            Refresh();
            turretPos = default;
            float best = float.PositiveInfinity;
            foreach (var info in Turrets)
            {
                var pos = info.Origin;
                var fwd = info.AimForward;
                if (!DangerZones.Covers((pos.x, pos.z), (fwd.x, fwd.z), DangerZones.TurretRange, DangerZones.TurretHalfAngleDeg + 5f, (p.x, p.z))) continue;
                float d = (pos - p).sqrMagnitude;
                if (d < best) { best = d; turretPos = pos; }
            }
            return best < float.PositiveInfinity;
        }

        public static void Reset() { _at = -10f; All.Clear(); NoBees.Clear(); Turrets.Clear(); TurretOnly.Clear(); JobZones.Clear(); JobTurrets.Clear(); }
    }
}
