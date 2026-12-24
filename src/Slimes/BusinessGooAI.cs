using System;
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
    /// A grown slime. It is an EnemyAI so other mods see a normal enemy, but it has no attack,
    /// it blocks nothing and it never spawns from a moon list. The host decides everything.
    /// </summary>
    public class BusinessGooAI : EnemyAI, ISavedGrownSlime
    {
        public readonly NetworkVariable<int> SizeStage = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private SlimeNetworkSync? _sync;
        public SlimeType Kind => _sync != null ? _sync.SlimeKind : SlimeType.Equipment;
        public SlimeNetworkSync? Sync => _sync;
        private int _pendingStage;
        private int _pendingHealth;
        private bool _wasMoving;
        private float _nextScan;
        private float _fleeUntil;
        private float _nextFightBack;
        private EnemyAI? _pendingAttacker;
        private SlimeHopper? _hopper;
        private HangarShipDoor? _door;
        private readonly System.Random _rng = new System.Random();

        private enum Mode { Idle, Out, Returning }
        private Mode _mode = Mode.Idle;
        private float _nextRoll;
        private float _cooldownUntil;
        private float _outsideUntil;
        private float _nextTarget;

        /// <summary>Host only. The slime used its daily ability. Saved with the slime, cleared when a day starts.</summary>
        public bool AbilityUsedToday { get; set; }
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
            _hopper = GetComponent<SlimeHopper>();
            if (_hopper != null)
            {
                _hopper.ApplyLocal = ApplyHopLocal;
                _hopper.ExtraCanHop = CanHopNow;
            }
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null)
                transform.SetParent(round.elevatorTransform, true);
            if (!IsServer) return;
            _nextRoll = Time.time + UnityEngine.Random.Range(10f, 30f);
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
            if (round == null) return false;
            if (round.shipIsLeaving && ShipRecall.Walking) return false;
            return (!round.shipHasLanded && !round.inShipPhase) || round.shipIsLeaving;
        }

        private bool Captured => _sync != null && _sync.IsCaptured;

        /// <summary>Host only. The API took hold of this slime. Stop walking and forget any plan.</summary>
        internal void HoldForCapture()
        {
            _mode = Mode.Idle;
            _fleeUntil = 0f;
            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh) agent.ResetPath();
                agent.enabled = false;
            }
        }

        /// <summary>Host only. After a release, puts the slime at a world point and lets it resume.</summary>
        internal void PlaceAfterRelease(Vector3 world)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return;
            TeleportClientRpc(round.elevatorTransform.InverseTransformPoint(world));
        }

        /// <summary>Host only. A captured slime left outside at take-off. It is gone, like a death with no message.</summary>
        internal void RemoveLeftBehind()
        {
            GrownSlimeStore.Unregister(this);
            GooSpawner.Live.Remove(this);
            GrownSlimeStore.Save();
            if (NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        /// <summary>Host only. The API hurts this slime through the normal hit path.</summary>
        internal void ApiHit(int damage)
        {
            if (!IsServer || isEnemyDead) return;
            HitEnemyOnLocalClient(damage);
        }

        public override void Update()
        {
            if (Captured)
            {
                // The captor moves this slime. Nothing here may fight it.
                if (agent != null && agent.enabled) agent.enabled = false;
                _wasMoving = true;
                return;
            }
            if (IsServer) RecallTick();
            if (_hopper != null && _hopper.IsHopping)
            {
                // The hop arc moves the body. Keep the agent off so it does not fight the arc.
                if (agent != null && agent.enabled) agent.enabled = false;
                _wasMoving = true;
                return;
            }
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

        // ---- Wander (host) ----

        private HangarShipDoor? Door => _door != null ? _door : (_door = FindObjectOfType<HangarShipDoor>());

        private static bool InShip(StartOfRound round, Vector3 p) =>
            round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(p);

        private bool CanHopNow()
        {
            var round = StartOfRound.Instance;
            return !Captured && _mode == Mode.Idle && round != null && InShip(round, transform.position);
        }

        private void ApplyHopLocal(Vector3 local)
        {
            transform.localPosition = local;
            serverPosition = transform.position;
        }

        /// <summary>The point just inside the ship door, on the nav mesh when it can be found.</summary>
        private Vector3 InsideDoorPoint(StartOfRound round)
        {
            var door = Door;
            Vector3 p = door != null ? door.transform.position : transform.position;
            if (round.shipInnerRoomBounds != null)
            {
                var toCenter = round.shipInnerRoomBounds.bounds.center - p;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 0.01f) p += toCenter.normalized * 2.5f;
            }
            return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }

        private float NearestMonster()
        {
            float best = float.PositiveInfinity;
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return best;
            foreach (var e in list)
            {
                if (e == null || e.isEnemyDead || e is BusinessGooAI) continue;
                float d = Vector3.Distance(e.transform.position, transform.position);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>Runs from Update, so it still works while the ship animation freezes the slime.</summary>
        private void RecallTick()
        {
            if (!ShipRecall.Active || isEnemyDead) return;
            var round = StartOfRound.Instance;
            if (round == null || ShipRecall.Walking || InShip(round, transform.position)) return;
            TeleportToShipIfOutside();
        }

        /// <summary>Host only. Puts the slime at the ship doorway when it is not aboard.</summary>
        public void TeleportToShipIfOutside()
        {
            var round = StartOfRound.Instance;
            if (!IsServer || isEnemyDead || Captured || round == null || round.elevatorTransform == null) return;
            if (InShip(round, transform.position)) return;
            var local = round.elevatorTransform.InverseTransformPoint(InsideDoorPoint(round));
            TeleportClientRpc(local);
        }

        [ClientRpc]
        private void TeleportClientRpc(Vector3 elevatorLocal)
        {
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            transform.localPosition = elevatorLocal;
            serverPosition = transform.position;
            _mode = Mode.Idle;
            if (IsServer && agent != null)
            {
                if (agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.Warp(transform.position); }
                else if (agent.enabled) agent.enabled = false; // Update turns it back on at the new spot
            }
        }

        public override void DoAIInterval()
        {
            if (!IsServer || isEnemyDead || Captured) return;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + SlimeCombat.ScanSeconds;
                try { SlimeDangers.Scan(this); }
                catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Goo danger scan problem: {e.Message}"); }
                if (isEnemyDead) return;
            }
            if (_fleeUntil > 0f)
            {
                if (Time.time < _fleeUntil) return;
                _fleeUntil = 0f;
                _sync?.ClearEmotion(SlimeEmotion.Scared);
                if (agent != null) agent.speed = 1.5f;
            }
            if (IsAway || agent == null || !agent.isOnNavMesh) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null) return;
            if (_hopper != null && _hopper.IsHopping) return;

            var cfg = GoodForBusinessPlugin.ModConfig;
            int stage = SizeStage.Value;
            float factor = _sync != null ? _sync.PersonalSize : 1f;
            var rangeTable = WanderTable.ParseRange(cfg.WanderRangePerSizeStage.Value);
            var turnTable = WanderTable.ParseTurnBack(cfg.TurnBackDistancePerSizeStage.Value);
            float turnBack = SlimeWander.TurnBackDistanceFor(turnTable, stage, factor);
            float monster = NearestMonster();

            bool inShip = InShip(round, transform.position);
            var door = Door;
            float fromRamp = 0f;
            if (!inShip && door != null && door.outsideDoorPoint != null)
            {
                var d = transform.position - door.outsideDoorPoint.position;
                d.y = 0f;
                fromRamp = d.magnitude;
            }
            bool monsterNear = monster < turnBack;
            if (monsterNear && !ShipRecall.Active) _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);

            var action = SlimeWander.Decide(new WanderInput
            {
                Enabled = cfg.SlimesWander.Value,
                OnCompanyMoon = round.currentLevel.sceneName == SlimeWander.CompanySceneName,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                RecallSecondsLeft = ShipRecall.SecondsLeft,
                IsAboard = inShip && _mode != Mode.Out,
                DistanceFromRamp = fromRamp,
                Range = SlimeWander.RangeFor(rangeTable, stage, factor),
                NearestMonsterDistance = monster,
                TurnBackDistance = turnBack,
                OutsideSecondsLeft = _outsideUntil - Time.time,
                RollDue = Time.time >= _nextRoll,
                CooldownActive = Time.time < _cooldownUntil,
            });

            switch (action)
            {
                case WanderAction.Stay:
                    if (_mode != Mode.Idle)
                    {
                        _mode = Mode.Idle;
                        agent.ResetPath();
                    }
                    break;
                case WanderAction.GoOut:
                    _mode = Mode.Out;
                    _outsideUntil = Time.time + UnityEngine.Random.Range(40f, 90f);
                    _nextRoll = Time.time + UnityEngine.Random.Range(30f, 90f);
                    _nextTarget = 0f;
                    WalkToNewSpot(round, rangeTable, stage, factor);
                    break;
                case WanderAction.KeepWandering:
                    if (Time.time >= _nextTarget && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.5f)
                        WalkToNewSpot(round, rangeTable, stage, factor);
                    break;
                case WanderAction.Return:
                    if (_mode != Mode.Returning || !agent.hasPath)
                    {
                        _mode = Mode.Returning;
                        SetDestinationToPosition(InsideDoorPoint(round));
                    }
                    break;
                case WanderAction.Teleport:
                    TeleportToShipIfOutside();
                    break;
            }
        }

        private void WalkToNewSpot(StartOfRound round, float[] rangeTable, int stage, float factor)
        {
            var door = Door;
            if (door == null || door.outsideDoorPoint == null) return;
            float range = SlimeWander.RangeFor(rangeTable, stage, factor);
            var ramp = door.outsideDoorPoint.position;
            _nextTarget = Time.time + UnityEngine.Random.Range(2f, 6f);
            // Other mods may block some spots. Try a few picks, then wait for the next interval.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var (x, z) = SlimeWander.PickTarget((ramp.x, ramp.z), range, _rng);
                if (!NavMesh.SamplePosition(new Vector3(x, ramp.y, z), out var hit, 3f, NavMesh.AllAreas)) return;
                if (GoodForBusinessAPI.IsWanderBlocked(hit.position)) continue;
                SetDestinationToPosition(hit.position);
                return;
            }
        }

        /// <summary>It never hurts a player.</summary>
        public override void OnCollideWithPlayer(Collider other) { }

        /// <summary>A slime never starts a fight with another enemy.</summary>
        public override void OnCollideWithEnemy(Collider other, EnemyAI? collidedEnemy = null) { }

        /// <summary>Host only. A monster hits this slime. Damage goes through the vanilla hit path so every peer sees the same HP.</summary>
        public void TakeHit(int force, EnemyAI attacker)
        {
            if (!IsServer || isEnemyDead) return;
            _pendingAttacker = attacker;
            try { HitEnemyOnLocalClient(force); }
            finally { _pendingAttacker = null; }
        }

        public override void HitEnemy(int force = 1, PlayerControllerB? playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            if (isEnemyDead) return;
            enemyHP -= force;
            GoodForBusinessAPI.RaiseHurt(gameObject, force);
            if (IsServer && _sync != null) _sync.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            if (enemyHP <= 0)
            {
                if (IsOwner) KillEnemyOnOwnerClient();
                return;
            }
            if (IsServer) React(playerWhoHit);
        }

        private void React(PlayerControllerB? playerWhoHit)
        {
            EnemyAI? attacker = null;
            if (playerWhoHit == null) attacker = _pendingAttacker ?? NearestMonster(3f);
            var kind = _sync != null ? _sync.SlimeKind : SlimeType.Equipment;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var settings = new CombatSettings
            {
                FightBackMinStage = cfg.FightBackMinStage.Value,
                FightBackDamage = cfg.FightBackDamage.Value,
                FightBackKinds = SlimeCombat.ParseKinds(cfg.FightBackKinds.Value),
            };
            switch (SlimeCombat.React(SizeStage.Value, kind, attacker != null, settings))
            {
                case HitReaction.FightBack:
                    if (attacker != null && Time.time >= _nextFightBack && attacker.enemyType != null && attacker.enemyType.canDie)
                    {
                        _nextFightBack = Time.time + SlimeCombat.FightBackCooldownSeconds;
                        attacker.HitEnemyOnLocalClient(settings.FightBackDamage);
                    }
                    break;
                case HitReaction.Flee:
                    Flee(attacker != null ? attacker.transform.position : transform.position);
                    break;
            }
        }

        private EnemyAI? NearestMonster(float range)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return null;
            EnemyAI? best = null;
            float bestSqr = range * range;
            foreach (var e in round.SpawnedEnemies)
            {
                if (e == null || e == this || e.isEnemyDead || e is BusinessGooAI) continue;
                float d = (e.transform.position - transform.position).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = e; }
            }
            return best;
        }

        /// <summary>Host only. Run away from a point, toward the ship. Shows the scared face until it stops.</summary>
        private void Flee(Vector3 from)
        {
            _fleeUntil = Time.time + SlimeCombat.FleeSeconds;
            _mode = Mode.Idle;
            _nextRoll = Mathf.Max(_nextRoll, _fleeUntil);
            _sync?.SetEmotion(SlimeEmotion.Scared);
            if (agent == null || !agent.isOnNavMesh) return;
            var round = StartOfRound.Instance;
            Vector3 best = transform.position;
            float bestDist = -1f;
            for (int i = 0; i < 8; i++)
            {
                var around = transform.position + UnityEngine.Random.insideUnitSphere * 6f;
                if (!NavMesh.SamplePosition(around, out var hit, 2f, NavMesh.AllAreas)) continue;
                if (round != null && round.shipInnerRoomBounds != null && !round.shipInnerRoomBounds.bounds.Contains(hit.position)) continue;
                float d = (hit.position - from).sqrMagnitude;
                if (d > bestDist) { bestDist = d; best = hit.position; }
            }
            if (bestDist < 0f && round != null && round.shipInnerRoomBounds != null
                && NavMesh.SamplePosition(round.shipInnerRoomBounds.bounds.center, out var home, 4f, NavMesh.AllAreas))
                best = home.position;
            SetDestinationToPosition(best);
            agent.speed = 3.5f;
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
            GoodForBusinessAPI.RaiseDied(gameObject, GoodForBusinessAPI.ToApi((SlimeType)kind));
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
