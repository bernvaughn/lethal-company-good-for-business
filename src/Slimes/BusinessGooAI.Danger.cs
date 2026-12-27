using System;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Names the source of every hit, moves an idle slime out of a danger zone, and moves a slime out of reach
    /// of a source that hit it twice within five seconds. The rules are in <see cref="DangerZones"/> and <see cref="RepeatHits"/>.
    /// </summary>
    public partial class BusinessGooAI
    {
        private struct HitNote
        {
            public string Name;
            public Vector3 Pos;
            public EnemyAI? Enemy;
            public float At;
            public bool Known => !string.IsNullOrEmpty(Name) && Name != HitSource.Unknown;
        }

        private HitNote _hitNote;
        private readonly RepeatHits _repeatHits = new RepeatHits();
        private EnemyAI? _recentHitter;
        private float _recentHitterAt = -99f;
        private float _nextIdleDanger;
        private string _movedOffKey = "";

        /// <summary>A monster that hit this slime within HitRecentSeconds (even one that does not target it), or null.</summary>
        private EnemyAI? RecentHitter()
        {
            if (_recentHitter == null || _recentHitter.isEnemyDead || Time.time - _recentHitterAt > JobCourage.HitRecentSeconds) return null;
            return _recentHitter;
        }

        private void NoteMonsterHit(EnemyAI monster)
        {
            _recentHitter = monster;
            _recentHitterAt = Time.time;
            LastMonsterHitAt = Time.time;
        }

        // ---- Hit source ----

        private static Type? Plain(Type? t)
        {
            while (t != null && t.IsNested && t.Name.IndexOf('<') >= 0) t = t.DeclaringType;
            return t;
        }

        /// <summary>
        /// Host only. Finds what hit the slime when no caller named it: the calling type on the stack and the nearest object of it,
        /// an active turret that covers the slime, a gorilla that holds it, then the nearest monster.
        /// </summary>
        private HitNote ResolveHitSource()
        {
            var here = transform.position;
            try
            {
                var frames = new System.Diagnostics.StackTrace(2, false).GetFrames();
                var names = new List<string>();
                var types = new List<Type>();
                if (frames != null)
                    foreach (var f in frames)
                    {
                        var t = Plain(f.GetMethod()?.DeclaringType);
                        if (t == null) continue;
                        names.Add(t.FullName ?? t.Name);
                        types.Add(t);
                    }
                string? src = HitSource.FromStack(names);
                if (src != null)
                {
                    var type = types[names.IndexOf(src)];
                    if (typeof(Component).IsAssignableFrom(type))
                    {
                        UnityEngine.Object? best = null;
                        float bestSqr = 40f * 40f;
                        foreach (var o in UnityEngine.Object.FindObjectsOfType(type))
                        {
                            if (!(o is Component c) || c == null) continue;
                            float d = (c.transform.position - here).sqrMagnitude;
                            if (d < bestSqr) { bestSqr = d; best = o; }
                        }
                        var comp = best as Component;
                        string nm = comp is Turret ? "Turret" : HitSource.Name(comp != null ? comp.name : null, type.Name);
                        return new HitNote { Name = nm, Pos = comp != null ? comp.transform.position : here, Enemy = comp as EnemyAI, At = Time.time };
                    }
                    return new HitNote { Name = HitSource.Name(null, type.Name), Pos = here, At = Time.time };
                }
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Hit source lookup problem: {e.Message}"); }
            if (DangerScan.TryTurretAt(here, out var tp)) return new HitNote { Name = "Turret", Pos = tp, At = Time.time };
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list != null)
            {
                foreach (var g in list)
                    if (g != null && !g.isEnemyDead && Compat.LethalGorilla.IsGorilla(g) && Compat.LethalGorilla.TargetsSlime(g, this) && (g.transform.position - here).sqrMagnitude < 10f * 10f)
                        return new HitNote { Name = NameOf(g), Pos = g.transform.position, Enemy = g, At = Time.time };
                EnemyAI? near = null;
                float nearSqr = 4f * 4f;
                foreach (var e in list)
                {
                    if (e == null || e == this || e.isEnemyDead || e is BusinessGooAI) continue;
                    float d = (e.transform.position - here).sqrMagnitude;
                    if (d < nearSqr) { nearSqr = d; near = e; }
                }
                if (near != null) return new HitNote { Name = NameOf(near), Pos = near.transform.position, Enemy = near, At = Time.time };
            }
            return new HitNote { Name = HitSource.Unknown, Pos = here, At = Time.time };
        }

        /// <summary>The cause text for a hit whose source nothing named. Stores the note for the repeat-hit rule.</summary>
        private string CauseFromSource()
        {
            _hitNote = ResolveHitSource();
            if (_hitNote.Enemy != null) NoteMonsterHit(_hitNote.Enemy);
            return _hitNote.Name;
        }

        // ---- Ring spots ----

        /// <summary>Walkable ground at rings around the slime, off the ship hull, wide enough for the body.</summary>
        private List<Vector3> RingGround(StartOfRound round, float ring)
        {
            var list = new List<Vector3>();
            var here = transform.position;
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI * 2f / 16f;
                var p = here + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring;
                if (!ProbedGround.Sample(p, 3f, out var g)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(g) || WaterSurface.TryFind(g, g.y, out _)) continue;
                if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(g)) continue;
                if (ShipHullBox.Distance(round, g) < 1f) continue;
                if (IsTooBig && (BodyBlockedAt(g) || InDoorLane(round, g, BodyRadius))) continue;
                list.Add(g);
            }
            return list;
        }

        /// <summary>
        /// Host only. Sets a goal at the nearest spot outside every danger zone, and outside <paramref name="extra"/> when given.
        /// With <paramref name="cover"/> it prefers a spot the source cannot see. Door-size slimes hop, too-big slimes use the normal move.
        /// </summary>
        private bool MoveOffDanger(StartOfRound round, string danger, Vector3 from, float extraRange, bool cover, string? reason)
        {
            var zones = new List<DangerZone>(DangerScan.Zones(Kind));
            if (extraRange > 0f) zones.Add(new DangerZone { Name = danger, Pos = Flat2(from), Range = extraRange });
            float body = BodyRadius;
            var here = Flat2(transform.position);
            float baseRing = IsTooBig ? 8f : DistractRoute.HopRing;
            foreach (float ring in new[] { baseRing, baseRing * 1.8f, baseRing * 2.8f })
            {
                var ground = RingGround(round, ring);
                var cands = new List<(float x, float z)>();
                var byPos = new Dictionary<(float, float), Vector3>();
                foreach (var g in ground) { cands.Add((g.x, g.z)); byPos[(g.x, g.z)] = g; }
                var safe = DangerZones.SafeSpots(cands, zones, body);
                if (safe.Count == 0) continue;
                (float x, float z) spot;
                var hidden = cover ? safe.FindAll(c => Physics.Linecast(from + Vector3.up * 1f, byPos[c] + Vector3.up * 0.5f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) : new List<(float x, float z)>();
                if (!DangerZones.PickNearestSafe(here, hidden.Count > 0 ? hidden : safe, zones, body, out spot)) continue;
                float d = MonsterDistance(here, Flat2(from));
                if (IsTooBig) { _mode = Mode.Out; _plan.SetGoal(spot, false); }
                else _plan.SetGoal(spot, false, fast: true);
                string key = danger + "@" + Mathf.RoundToInt(spot.x / 3f) + "," + Mathf.RoundToInt(spot.z / 3f);
                if (key != _movedOffKey)
                {
                    _movedOffKey = key;
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + DangerZones.MoveOffLine(Kind.ToString(), danger, d, reason));
                }
                return true;
            }
            return false;
        }

        // ---- Idle check ----

        /// <summary>
        /// Host only, about once a second. An idle slime inside a danger zone, or hit by a monster, moves to the nearest safe spot.
        /// Returns true when it set a goal. A slime on a route is steered by the detour, and a slime on a job by its own flee rule.
        /// </summary>
        private bool TickIdleDanger(StartOfRound round)
        {
            if (Time.time < _nextIdleDanger) return false;
            _nextIdleDanger = Time.time + 1f;
            if (!IsServer || isEnemyDead || Captured || IsAway || IsFloating || InFacility || IsAboard(round) || ShipRecall.Active) return false;
            if (IsTooBig && AtDeck(round)) return false;
            if (_dTarget != null || Errand != null || _hold.Active || _jf.Active || _gh.Active || (_hopper != null && _hopper.IsHopping)) return false;
            if ((Porter != null && Porter.Active) || (Scav != null && Scav.Active)) return false;
            if (_plan.Mode != TravelMode.Resting) return false;
            var zones = DangerScan.Zones(Kind);
            var me = Flat2(transform.position);
            if (DangerZones.Nearest(zones, me, BodyRadius, out int idx, out float dist))
                return MoveOffDanger(round, zones[idx].Name, new Vector3(zones[idx].Pos.x, transform.position.y, zones[idx].Pos.z), 0f, false, null);
            var hitter = RecentHitter();
            if (hitter != null)
            {
                float fleeR = GoodForBusinessPlugin.ModConfig.FleeMeters.Value;
                return MoveOffDanger(round, NameOf(hitter), hitter.transform.position, fleeR + SlimeCombat.Reach(hitter.enemyType != null ? hitter.enemyType.enemyName : null), true, null);
            }
            return false;
        }

        /// <summary>
        /// Host only. A hit from a source that already hit this slime within five seconds: move out of its reach or sight.
        /// Skipped for a player, a slime on a job, a Distraction Slime that holds a monster, and a slime that is not outdoors.
        /// </summary>
        private void MoveOffRepeat(string key, string name, Vector3 from, bool turret)
        {
            if (!IsServer || isEnemyDead || Captured || IsAway || IsFloating || InFacility || _dTarget != null) return;
            var round = StartOfRound.Instance;
            if (round == null || IsAboard(round) || (IsTooBig && AtDeck(round))) return;
            if ((Porter != null && Porter.Active) || (Scav != null && Scav.Active) || _jf.Active) return;
            float reach = GoodForBusinessPlugin.ModConfig.FleeMeters.Value + SlimeCombat.Reach(name);
            MoveOffDanger(round, name, from, turret ? GoodForBusinessPlugin.ModConfig.FleeMeters.Value : reach, true, "hit twice");
        }
    }
}
