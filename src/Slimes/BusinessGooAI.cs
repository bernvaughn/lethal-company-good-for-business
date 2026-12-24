using System;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A grown slime. It is an EnemyAI so other mods see a normal enemy, but it has no attack,
    /// it blocks nothing and it never spawns from a moon list. The host decides everything.
    /// </summary>
    public class BusinessGooAI : EnemyAI, ISavedGrownSlime
    {
        public readonly NetworkVariable<int> SizeStage = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private SlimeNetworkSync? _sync;
        private int _pendingStage;
        private int _pendingHealth;
        private float _nextWander;
        private bool _wasMoving;

        /// <summary>Host only. The slime used its daily ability. Saved with the slime, cleared when a day starts.</summary>
        public bool AbilityUsedToday;
        /// <summary>The slime is out on a trip and does not wander.</summary>
        public bool IsAway;
        private bool _pendingUsed;

        /// <summary>Host only. Call before Spawn().</summary>
        public void Prepare(int sizeStage, int health, bool abilityUsed = false)
        {
            _pendingUsed = abilityUsed;
            _pendingStage = Math.Max(0, sizeStage);
            _pendingHealth = health;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _sync = GetComponent<SlimeNetworkSync>();
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null)
                transform.SetParent(round.elevatorTransform, true);
            if (!IsServer) return;
            SizeStage.Value = _pendingStage;
            AbilityUsedToday = _pendingUsed;
            var table = SlimeHealth.Parse(GoodForBusinessPlugin.ModConfig.GrownSlimeHealthPerSizeStage.Value);
            enemyHP = _pendingHealth > 0 ? _pendingHealth : SlimeHealth.ForStage(table, _pendingStage);
            GooSpawner.Live.Add(this);
            GrownSlimeStore.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            GooSpawner.Live.Remove(this);
            GrownSlimeStore.Unregister(this);
            base.OnNetworkDespawn();
        }

        public override void Start()
        {
            try { base.Start(); }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Goo start problem: {e.Message}");
            }
        }

        private bool ShipMoving()
        {
            var round = StartOfRound.Instance;
            return round != null && ((!round.shipHasLanded && !round.inShipPhase) || round.shipIsLeaving);
        }

        public override void Update()
        {
            bool moving = ShipMoving();
            // Only the owner needs a nav mesh. A client must still run base.Update to follow serverPosition.
            bool needsMesh = IsOwner;
            bool onMesh = agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
            if (moving || (needsMesh && !onMesh && !TryEnableAgent()))
            {
                // Keep the local pose while the ship moves or no nav mesh is there.
                if (agent != null && agent.enabled && !onMesh) agent.enabled = false;
                _wasMoving = true;
                return;
            }
            if (_wasMoving)
            {
                _wasMoving = false;
                serverPosition = transform.position;
            }
            try { base.Update(); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Goo update problem: {e.Message}"); }
        }

        private bool TryEnableAgent()
        {
            if (agent == null || !IsServer) return false;
            if (!NavMesh.SamplePosition(transform.position, out var hit, 1.5f, NavMesh.AllAreas)) return false;
            if (!agent.enabled) agent.enabled = true;
            return agent.isOnNavMesh || agent.Warp(hit.position);
        }

        public override void DoAIInterval()
        {
            if (!IsServer || IsAway || isEnemyDead || agent == null || !agent.isOnNavMesh) return;
            if (Time.time < _nextWander) return;
            _nextWander = Time.time + UnityEngine.Random.Range(8f, 15f);
            var around = transform.position + UnityEngine.Random.insideUnitSphere * 3f;
            if (!NavMesh.SamplePosition(around, out var hit, 2f, NavMesh.AllAreas)) return;
            var round = StartOfRound.Instance;
            if (round != null && round.shipInnerRoomBounds != null && !round.shipInnerRoomBounds.bounds.Contains(hit.position)) return;
            SetDestinationToPosition(hit.position);
        }

        /// <summary>It never hurts a player.</summary>
        public override void OnCollideWithPlayer(Collider other) { }

        public override void HitEnemy(int force = 1, PlayerControllerB? playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            if (isEnemyDead) return;
            enemyHP -= force;
            if (IsServer && _sync != null) _sync.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            if (enemyHP <= 0 && IsOwner) KillEnemyOnOwnerClient();
        }

        public override void KillEnemy(bool destroy = false)
        {
            if (isEnemyDead) return;
            isEnemyDead = true;
            if (!IsServer) return;
            var kind = _sync != null ? _sync.SlimeKind : SlimeType.Equipment;
            DiedClientRpc((int)kind);
            GrownSlimeStore.Unregister(this);
            GooSpawner.Live.Remove(this);
            GrownSlimeStore.Save();
            if (NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        [ClientRpc]
        public void DiedClientRpc(int kind)
        {
            if (HUDManager.Instance != null)
                HUDManager.Instance.DisplayTip("Slime died", Growth.DeathMessage((SlimeType)kind), true);
        }

        public GrownSlimeRecord ToRecord()
        {
            var round = StartOfRound.Instance;
            var local = round != null && round.elevatorTransform != null
                ? round.elevatorTransform.InverseTransformPoint(transform.position)
                : transform.position;
            return new GrownSlimeRecord
            {
                Kind = SlimeKinds.Name(_sync != null ? _sync.SlimeKind : SlimeType.Equipment),
                X = local.x, Y = local.y, Z = local.z,
                Fed = _sync != null ? _sync.Fed.Value : 0,
                Health = enemyHP,
                SizeStage = SizeStage.Value,
                SizeFactor = _sync != null ? _sync.PersonalSize : 1f,
                AbilityUsedToday = AbilityUsedToday,
            };
        }
    }
}
