using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The Distraction Slime. The host picks a listed outdoor monster near the crew, hops away from the crew and the ship,
    /// and draws the monster after it with a siren. A too-big slime is held by the monster, never killed.
    /// </summary>
    public partial class BusinessGooAI
    {
        private static AudioClip? _siren;
        // Host: the monster being led, and when the next lure and siren go out.
        private EnemyAI? _dTarget;
        private float _dNextLure;
        private float _dNextSiren;
        // Hold. Every peer pins the slime to the monster's mouth or hand until _holdEnd. The host also keeps _holdHost.
        private EnemyAI? _holdMonster;
        private Transform? _holdPoint;
        private float _holdEnd;
        private bool _holdHost;
        private float _noGrabUntil;

        private bool DistractDebug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        /// <summary>Host only. True while this slime leads a monster.</summary>
        internal bool DistractActive => _dTarget != null;

        private static (float x, float z) Flat2(Vector3 v) => (v.x, v.z);

        private static string NameOf(EnemyAI m) => m.enemyType != null ? m.enemyType.enemyName : m.name;

        private void EndDistraction(string why)
        {
            if (_dTarget == null) return;
            if (DistractDebug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Distraction Slime stops leading {NameOf(_dTarget)}: {why}.");
            _dTarget = null;
            if (_mode == Mode.Out) _plan.Rest(1f);
        }

        private static List<(float x, float z)> PlayerSpots()
        {
            var list = new List<(float x, float z)>();
            var round = StartOfRound.Instance;
            if (round == null) return list;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && !p.isInsideFactory)
                    list.Add(Flat2(p.transform.position));
            return list;
        }

        /// <summary>Host only. Returns true while the job runs, so the normal wander and roam rules skip this tick.</summary>
        private bool RunDistraction(StartOfRound round)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool can = cfg.SlimesWander.Value && round.shipHasLanded && !round.hangarDoorsClosed && !ShipRecall.Active
                && !InFacility && !IsAway && Errand == null && !TooBigCompany(round) && round.elevatorTransform != null;
            if (!can) { EndDistraction("the ship is not open and landed"); return false; }
            var list = SlimeCombat.ParseNames(cfg.DistractionDistracts.Value);
            if (_dTarget != null)
            {
                if (_dTarget.isEnemyDead || !_dTarget.isOutside || !SlimeCombat.CanAttack(NameOf(_dTarget), list))
                {
                    EndDistraction("the monster is gone");
                    return false;
                }
            }
            else
            {
                var enemies = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                if (enemies == null || enemies.Count == 0) return false;
                var ms = new List<DistractMonster>(enemies.Count);
                foreach (var e in enemies)
                    ms.Add(new DistractMonster { Name = e != null && e.enemyType != null ? e.enemyType.enemyName : null, Alive = e != null && !e.isEnemyDead, Outside = e != null && e.isOutside, Pos = e != null ? Flat2(e.transform.position) : default });
                int i = DistractRoute.PickTarget(ms, PlayerSpots(), Flat2(round.elevatorTransform.position), cfg.DistractionNoticeMeters.Value, list);
                if (i < 0) return false;
                _dTarget = enemies[i];
                _dNextLure = 0f;
                _dNextSiren = 0f;
                _mode = Mode.Out;
                _plan.Rest(0f);
                if (DistractDebug)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Distraction Slime ({(IsTooBig ? "too big" : "grown")}) starts leading {NameOf(_dTarget)}, {DistractRoute.Dist(Flat2(transform.position), Flat2(_dTarget.transform.position)):0} m away.");
            }
            // Quiet while the slime is near the crew or the ship, or the monster would pass a player to reach it.
            if (Time.time >= _dNextLure && _dTarget.NetworkObject != null
                && DistractRoute.CanLure(Flat2(transform.position), Flat2(_dTarget.transform.position), PlayerSpots(), Flat2(round.elevatorTransform.position), DistractRoute.SafeMeters))
            {
                bool siren = Time.time >= _dNextSiren;
                _dNextLure = Time.time + 1f;
                if (siren) _dNextSiren = Time.time + 2.5f;
                LureClientRpc(new NetworkObjectReference(_dTarget.NetworkObject), transform.position, siren, cfg.DistractionNoticeMeters.Value);
            }
            if (_mode != Mode.Out && !_holdHost) _mode = Mode.Out;
            return true;
        }

        /// <summary>Host only. Picks the next hop goal. It is never nearer a player or the ship. With no safe goal the slime holds still.</summary>
        private void PickDistractGoal(StartOfRound round)
        {
            var door = Door;
            bool aboard = IsAboard(round);
            Vector3 anchor = aboard && door != null && door.outsideDoorPoint != null ? door.outsideDoorPoint.position : transform.position;
            var players = PlayerSpots();
            var ship = Flat2(round.elevatorTransform.position);
            var cands = new List<(float x, float z)>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2f / 12f;
                var p = anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * DistractRoute.HopRing;
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(hit.position)) continue;
                if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(hit.position)) continue;
                cands.Add(Flat2(hit.position));
            }
            (float x, float z)? monster = _dTarget != null ? Flat2(_dTarget.transform.position) : ((float, float)?)null;
            if (DistractRoute.PickAwayHop(Flat2(anchor), monster, players, ship, cands, DistractRoute.SafeMeters, out var spot))
                _plan.SetGoal(spot, false);
            else
            {
                if (DistractDebug) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Distraction Slime has no safe hop away from the crew. It holds still and stays quiet.");
                _plan.Rest(1f);
            }
        }

        /// <summary>Every peer. The siren plays on the slime. The monster hears a noise, and its owner steers it when it has no player target.</summary>
        [ClientRpc]
        private void LureClientRpc(NetworkObjectReference monsterRef, Vector3 pos, bool siren, float meters)
        {
            if (siren) PlaySiren();
            try
            {
                var round = RoundManager.Instance;
                if (round != null) round.PlayAudibleNoise(pos, meters, 0.9f, 0, false, 41871);
                if (!monsterRef.TryGet(out var obj)) return;
                var monster = obj.GetComponent<EnemyAI>();
                if (monster == null || monster.isEnemyDead || !monster.IsOwner) return;
                if (monster is MouthDogAI dog)
                {
                    if (dog.targetPlayer == null) dog.EnrageDogOnLocalClient(pos, 0f, false, false);
                }
                else if (monster is ForestGiantAI giant && giant.chasingPlayer == null)
                {
                    giant.investigating = true;
                    giant.hasBegunInvestigating = false;
                    giant.investigatePosition = pos;
                }
            }
            catch (System.Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Lure problem: {e.Message}"); }
        }

        private void PlaySiren()
        {
            if (_siren == null)
            {
                var data = DistractSiren.Samples();
                _siren = AudioClip.Create("GfbDistractSiren", data.Length, 1, DistractSiren.SampleRate, false);
                _siren.SetData(data, 0);
            }
            if (creatureSFX != null) creatureSFX.PlayOneShot(_siren, DistractSiren.Volume);
        }

        // ---- Hold: a too-big slime is carried in the mouth or hand of a monster that cannot kill it ----

        private static Transform? AttachPoint(EnemyAI monster)
        {
            if (monster is MouthDogAI dog) return dog.mouthGrip;
            if (monster is ForestGiantAI giant) return giant.holdPlayerPoint;
            return null;
        }

        /// <summary>Host only. A monster that distracts this slime grabs it. Returns true when a hold or a knock-back started.</summary>
        internal bool BeginHold(EnemyAI monster)
        {
            if (!IsServer || isEnemyDead || !IsTooBig || _holdHost || Captured || Time.time < _noGrabUntil) return false;
            var round = StartOfRound.Instance;
            if (round == null || monster == null || monster.NetworkObject == null) return false;
            string name = NameOf(monster);
            var point = AttachPoint(monster);
            if (point == null)
            {
                KnockBack(monster);
                return true;
            }
            float secs = DistractRoute.HoldSeconds(name);
            _holdHost = true;
            _holdMonster = monster;
            _holdEnd = Time.time + secs;
            _plan.Rest(secs + 0.5f);
            if (DistractDebug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Too-big Distraction Slime is held by {name} for {secs:0.0} s.");
            HoldClientRpc(new NetworkObjectReference(monster.NetworkObject), secs);
            return true;
        }

        [ClientRpc]
        private void HoldClientRpc(NetworkObjectReference monsterRef, float seconds)
        {
            if (!monsterRef.TryGet(out var obj)) return;
            var monster = obj.GetComponent<EnemyAI>();
            var point = monster != null ? AttachPoint(monster) : null;
            if (point == null) return;
            _holdMonster = monster;
            _holdPoint = point;
            _holdEnd = Time.time + seconds;
            _hopper?.CancelForCapture();
        }

        private void LateUpdate()
        {
            OrbitDrive();
            if (_holdPoint == null) return;
            if (Time.time >= _holdEnd || _holdMonster == null || _holdMonster.isEnemyDead) { _holdPoint = null; return; }
            transform.position = _holdPoint.position;
        }

        /// <summary>Host only, from Update. Ends the hold when its time is up. Returns true while held.</summary>
        private bool HoldTick()
        {
            if (!_holdHost) return false;
            bool over = Time.time >= _holdEnd || _holdMonster == null || _holdMonster.isEnemyDead;
            if (!over) return true;
            _holdHost = false;
            var monster = _holdMonster;
            _holdMonster = null;
            var from = monster != null ? monster.transform.position : transform.position;
            DropNear(from);
            return false;
        }

        /// <summary>Host only. Puts the slime on the ground a few metres from a point, away from the crew, with the hurt face.</summary>
        private void DropNear(Vector3 from, Vector3? awayFrom = null)
        {
            var players = PlayerSpots();
            Vector3 dir = Vector3.zero;
            foreach (var p in players) dir += new Vector3(from.x - p.x, 0f, from.z - p.z);
            if (awayFrom.HasValue) dir = new Vector3(from.x - awayFrom.Value.x, 0f, from.z - awayFrom.Value.z);
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.y = 0f;
            dir.Normalize();
            var spot = from + dir * DistractRoute.KnockBackMeters;
            if (NavMesh.SamplePosition(spot, out var hit, 4f, NavMesh.AllAreas)) spot = hit.position;
            else if (NavMesh.SamplePosition(from, out hit, 6f, NavMesh.AllAreas)) spot = hit.position;
            _noGrabUntil = Time.time + DistractRoute.GraceSeconds;
            _sync?.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            if (DistractDebug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Distraction Slime is let go at {spot}.");
            PlaceAfterRelease(spot);
        }

        /// <summary>Host only. No attach point on this monster: the slime is knocked a few metres away instead.</summary>
        private void KnockBack(EnemyAI monster)
        {
            if (DistractDebug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Too-big Distraction Slime is knocked away by {NameOf(monster)}.");
            DropNear(transform.position, monster.transform.position);
        }

        /// <summary>True when a monster that this too-big Distraction Slime distracts hit it. Such a hit does no harm.</summary>
        private bool IgnoreDistractHit(PlayerControllerB? playerWhoHit)
        {
            if (!IsTooBig || Kind != SlimeType.Distraction || playerWhoHit != null || _apiHitting) return false;
            var attacker = _pendingAttacker ?? (_explosionHitting ? null : NearestMonster(3f));
            if (attacker == null || attacker.enemyType == null) return false;
            return SlimeCombat.CanAttack(attacker.enemyType.enemyName, SlimeCombat.ParseNames(GoodForBusinessPlugin.ModConfig.DistractionDistracts.Value));
        }
    }
}
