using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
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
    public partial class BusinessGooAI : EnemyAI, ISavedGrownSlime
    {
        public readonly NetworkVariable<int> SizeStage = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Health with its regrow carry, so the body grows smoothly. Every peer draws the size from it.</summary>
        public readonly NetworkVariable<float> Health = new NetworkVariable<float>(
            1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Full health at the current size stage.</summary>
        public readonly NetworkVariable<int> MaxHealth = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>True when health is below full. Works on every peer.</summary>
        public bool IsHurt => Health.Value + 0.001f < MaxHealth.Value;

        private float _hpCarry;
        private float _regrowLastNorm;
        private float _regrowLastTime;
        private bool _regrowHasBase;
        private float _nextRegrowLog;

        private SlimeNetworkSync? _sync;
        public SlimeType Kind => _sync != null ? _sync.SlimeKind : SlimeType.Equipment;
        public SlimeNetworkSync? Sync => _sync;
        private int _pendingStage;
        private int _pendingHealth;
        private bool _wasMoving;
        private float _nextScan;
        private float _fleeUntil;
        internal bool Fleeing => _fleeUntil > 0f;
        private float _nextFightBack;
        private EnemyAI? _pendingAttacker;
        private bool _apiHitting;
        private bool _explosionHitting;
        private string? _pendingCause;
        private Vector3 _explosionFrom;
        private string _lastCause = "unknown";
        private bool _lastExplosive;
        private Vector3 _lastBlastFrom;
        /// <summary>Seconds a dying slime shrinks before the Dead Slime appears.</summary>
        public const float DeathSeconds = 1.5f;
        private SlimeHopper? _hopper;
        private HangarShipDoor? _door;
        private readonly System.Random _rng = new System.Random();

        private enum Mode { Idle, Out, Returning, ToDoor, Inside, ToDeck }
        /// <summary>True while a Lantern Slime is in the facility. Every peer keeps it, set by the teleport RPC.</summary>
        public bool InFacility { get; private set; }
        private float _toDoorSince = -1f;
        private float _toDeckSince;
        private ScoutLeg _leg;
        // Prospector route (host): the picked room (a DunGen tile index), and whether it is walking out.
        private int _pRoom = -1;
        private bool _pLeaving;
        private float _pLegSince;
        private static AudioClip? _sniff;
        // Rescue route (host): the player index being rescued, where it is, and since when the slime stood beside it.
        private int _rTarget = -1;
        private Vector3? _rGoal;
        private bool _rInsideTarget;
        private float _rBesideSince = -1f;
        private float _rLegSince;
        private float _rNextPick;
        private float _rHoldUntil;
        /// <summary>The rescue rules set the mode, so they must reset it when they let go.</summary>
        private bool _rActive;
        private readonly List<PlayerControllerB> _rPlayers = new List<PlayerControllerB>();
        private readonly List<RescueCandidate> _rList = new List<RescueCandidate>();
        private readonly List<int> _rIndex = new List<int>();
        /// <summary>Host only. A too-big Rescue Slime digests until this time (Time.time). Negative means it is not digesting. Not saved.</summary>
        internal float DigestUntil = -1f;
        private float _legSince;
        private Vector3? _startGoal;
        private static AudioClip? _chirp;
        private Mode _mode = Mode.Idle;
        private float _nextRoll;
        private float _cooldownUntil;
        private float _outsideUntil;
        private readonly TravelPlan _plan = new TravelPlan();
        private readonly ShipPhaseWatch _watch = new ShipPhaseWatch();
        private float _aiTimer;
        private bool _recreated;
        private readonly StuckWatch _stuck = new StuckWatch();
        private float _nextRoomCheck;
        private float _nextDoorwayCheck;
        private int _recallGen = -1;
        private Vector3? _goal3;
        private bool? _lastAboard;
        private Vector3 _movePos;
        private float _moveAt;
        private string _hopInfo = "";

        /// <summary>Host only. The slime used its daily ability. Saved with the slime, cleared when a day starts.</summary>
        public bool AbilityUsedToday { get; set; }
        /// <summary>The slime is out on a trip and does not wander.</summary>
        public bool IsAway;
        private bool _pendingUsed;
        /// <summary>Host only. Ingredients read from a save, for the Cooking Slime to take up.</summary>
        internal System.Collections.Generic.List<HeldIngredientRecord>? PendingCook { get; set; }

        /// <summary>This slime is at its size stage for being too big for the ship door.</summary>
        public bool IsTooBig => SizeConfig.IsTooBig(SizeStage.Value);

        private TooBigAbility.TooBigFace _faceShown;
        private TooBigAbility.LandingFlight _flight;
        private bool _flightFromFloat;
        private bool _comingInside;
        private float _squeezeUntil;

        /// <summary>
        /// Host only. Sets the size stage from the fed total. The stage only goes up.
        /// A rise lifts health to the new stage's value. Returns how many stages the slime gained.
        /// </summary>
        internal int SetStageFromFed()
        {
            if (!IsServer || _sync == null || !_sync.Grown.Value) return 0;
            int want = SizeStages.StageFor(_sync.Fed.Value, _sync.Cost.Value, SizeConfig.Costs);
            int now = SizeStage.Value;
            if (want <= now) return 0;
            SizeStage.Value = want;
            _nextRoomCheck = 0f; // check at once that the bigger body fits
            SetHealth(FullHealth(want), "grew");
            Celebrate(DanceReason.GrewStage);
            return want - now;
        }

        private static int FullHealth(int stage)
            => SlimeHealth.ForStage(SlimeHealth.Parse(GoodForBusinessPlugin.ModConfig.GrownSlimeHealthPerSizeStage.Value), stage);

        /// <summary>Full health at the current size stage.</summary>
        internal int FullHealthNow => FullHealth(SizeStage.Value);

        /// <summary>Host only. Sets health, keeps it in range and tells every peer. Drops the regrow carry when it is full.</summary>
        internal void SetHealth(int hp, string why)
        {
            if (!IsServer) return;
            int max = FullHealthNow;
            enemyHP = SlimeHealth.Clamp(hp, max);
            if (enemyHP >= max) _hpCarry = 0f;
            PublishHealth();
        }

        private void PublishHealth()
        {
            if (!IsServer || !IsSpawned) return;
            int max = FullHealthNow;
            if (MaxHealth.Value != max) MaxHealth.Value = max;
            float hp = Math.Max(0, enemyHP) + (enemyHP >= max ? 0f : _hpCarry);
            if (Math.Abs(Health.Value - hp) > 0.0001f) Health.Value = hp;
        }

        /// <summary>Host only. A hurt slime regains health with the day clock. Nothing regrows in orbit.</summary>
        internal void TickRegrow()
        {
            if (!IsServer || !IsSpawned) return;
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                int max = FullHealthNow;
                if (MaxHealth.Value != max) { enemyHP = SlimeHealth.Clamp(enemyHP, max); PublishHealth(); }
                float perDay = cfg.GrownSlimeRegrowPerDay.Value;
                bool eligible = _sync != null && _sync.Grown.Value && !isEnemyDead && enemyHP > 0 && enemyHP < max && perDay > 0f;
                var tod = TimeOfDay.Instance;
                var round = StartOfRound.Instance;
                if (!eligible || tod == null || round == null) { _regrowHasBase = false; _hpCarry = 0f; return; }
                float now = Time.time;
                float norm = tod.normalizedTimeOfDay;
                if (!_regrowHasBase)
                {
                    _regrowHasBase = true;
                    _regrowLastNorm = norm;
                    _regrowLastTime = now;
                    return;
                }
                float dt = now - _regrowLastTime;
                bool landed = round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
                bool clockRuns = tod.currentLevel != null && tod.currentLevel.planetHasTime && tod.currentDayTimeStarted;
                float frac = SlimeRegrow.DayFraction(landed, clockRuns, _regrowLastNorm, norm, dt,
                    tod.globalTimeSpeedMultiplier, tod.totalTime);
                _regrowLastNorm = norm;
                _regrowLastTime = now;
                int before = enemyHP;
                int after = SlimeRegrow.Step(before, max, perDay, frac, ref _hpCarry);
                enemyHP = after;
                PublishHealth();
                if (after != before && cfg.DebugLogging.Value && now >= _nextRegrowLog)
                {
                    _nextRegrowLog = now + 60f;
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {Kind} slime regrows, health {before} -> {after} / {max}.");
                }
            }
            catch (Exception e)
            {
                _regrowHasBase = false;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Slime regrow failed: " + e.Message);
            }
        }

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
                _hopper.Driven = true;
                _hopper.Landed = OnHopLanded;
            }
            _recreated = GooSpawner.Recreating;
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null)
                transform.SetParent(round.elevatorTransform, true);
            LogWhere(_recreated ? "spawned (recreated)" : "spawned");
            SlimeBounceLocal.Targets.Add(this);
            if (!IsServer) return;
            _plan.Rest(UnityEngine.Random.Range(2f, 6f));
            _nextRoll = Time.time + UnityEngine.Random.Range(10f, 30f);
            SizeStage.Value = _pendingStage;
            AbilityUsedToday = _pendingUsed;
            int full = FullHealth(_pendingStage);
            enemyHP = SlimeHealth.Clamp(_pendingHealth > 0 ? _pendingHealth : full, full);
            PublishHealth();
            GooSpawner.Live.Add(this);
            GrownSlimeStore.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && Errand != null) Errand.Abort("slime despawned");
            if (IsServer) Porter?.End("slime despawned");
            GooSpawner.Live.Remove(this);
            SlimeBounceLocal.Targets.Remove(this);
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
            // The hopper is the only mover. The agent stays off, so nothing snaps the slime to a nav mesh.
            if (agent != null) agent.enabled = false;
        }

        private bool ShipMoving()
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            if (round.shipIsLeaving && ShipRecall.Walking) return false;
            return (!round.shipHasLanded && !round.inShipPhase) || round.shipIsLeaving;
        }

        internal bool Captured => _sync != null && _sync.IsCaptured;

        /// <summary>Host only. The API took hold of this slime. Stop walking and forget any plan.</summary>
        internal void HoldForCapture()
        {
            _mode = Mode.Idle;
            _leg = ScoutLeg.None;
            _pRoom = -1;
            _pLeaving = false;
            _fleeUntil = 0f;
            ClearTripHold(true);
            _plan.Rest(1f);
        }

        /// <summary>Host only. After a release, puts the slime at a world point and lets it resume.</summary>
        internal void PlaceAfterRelease(Vector3 world)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return;
            Teleport(round.elevatorTransform.InverseTransformPoint(world), false);
        }

        /// <summary>Host only. A creature that grew off the ship. Sets inside or outside on every peer.</summary>
        internal void PlaceAtSpawn(Vector3 world, bool inside)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return;
            Teleport(round.elevatorTransform.InverseTransformPoint(world), inside);
            if (inside && IsServer) BeginGrownHome(round);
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
            if (!IsServer || isEnemyDead || IsFloating) return;
            _apiHitting = true;
            try { HitEnemyOnLocalClient(damage); }
            finally { _apiHitting = false; }
        }

        /// <summary>True while the explosion rule hurts this slime. The vanilla hit during an explosion is blocked.</summary>
        internal bool ExplosionHitting => _explosionHitting;

        /// <summary>Host only. An explosion hurts this slime once, through the normal hit path.</summary>
        internal void ExplosionHit(int damage, string cause, Vector3 from, EnemyAI? source)
        {
            if (!IsServer || isEnemyDead || IsFloating) return;
            _explosionHitting = true;
            _pendingAttacker = source;
            _pendingCause = cause;
            _explosionFrom = from;
            try { HitEnemyOnLocalClient(damage); }
            finally { _explosionHitting = false; _pendingAttacker = null; _pendingCause = null; }
        }

        public override void Update()
        {
            if (Captured)
            {
                if (IsServer && Errand != null) Errand.Abort("slime captured");
                if (IsServer && Porter != null && Porter.CarriedCount > 0) Porter.End("slime captured");
                return; // the captor moves this slime
            }
            if (SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync)) return; // flying out of the ship
            if (!IsServer) return; // clients only play the hop arcs the host sends
            MonsterAttacks.Tick();
            if (HoldTick()) return;
            if (inSpecialAnimation && !isEnemyDead) { _hopper?.CancelForCapture(); return; } // held in a gorilla's grab: it pins and moves the slime
            if (isEnemyDead) return; // shrinking away
            var round = StartOfRound.Instance;
            if (round == null) return;
            WatchShip(round);
            ShipWalkMap.Refresh(round);
            RecallTick();
            if (!isEnemyDead) { ClearDoorway(round, false); ClearOpening(round); ClearDoorTooBig(round); }
            if (isEnemyDead) return;
            ToDeckTick(round);
            LandingLaunchHost.Tick(round);
            ShipChainHost.Tick(round);
            OrbitFloatHost.Tick(round);
            MedicMealHost.Tick(round);
            LaunchTick(round);
            if (SlimeLaunch.IsLaunching(_sync)) return;
            UpdateFace();
            if (IsFloating) return; // floats in orbit: the drive poses it
            if (ShipMoving()) { _stuck.Reset(); return; }
            _aiTimer += Time.deltaTime;
            if (_aiTimer >= Mathf.Max(0.1f, AIIntervalTime))
            {
                _aiTimer = 0f;
                try { DoAIInterval(); }
                catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Goo update problem: {e.Message}"); }
            }
            HeadHomeTick(round);
            FlyHomeTick(round);
            UnderHullTick(round);
            OutsideShutDoorTick(round);
            SeparateTick(round);
            UnderMapTick(round);
            BuildingClearTick(round);
            DriveTick(Time.deltaTime);
        }

        private void WatchShip(StartOfRound round)
        {
            var edge = _watch.Update(round.inShipPhase, round.shipHasLanded, round.hangarDoorsClosed, round.shipIsLeaving);
            if (edge == ShipEdge.None) return;
            if ((edge & ShipEdge.LandingStart) != 0) LogWhere("landing start");
            if ((edge & ShipEdge.LandingEnd) != 0) LogWhere("landing end");
            if ((edge & ShipEdge.DoorOpen) != 0) LogWhere("door open");
            if ((edge & ShipEdge.TakeOff) != 0) LogWhere("take-off");
        }

        /// <summary>With DebugLogging on, one line with where this slime is and whether it is aboard.</summary>
        private void LogWhere(string moment)
        {
            if (!GoodForBusinessPlugin.ModConfig.DebugLogging.Value) return;
            var round = StartOfRound.Instance;
            var local = round != null && round.elevatorTransform != null
                ? round.elevatorTransform.InverseTransformPoint(transform.position) : transform.position;
            GoodForBusinessPlugin.Log.LogInfo(
                $"[GoodForBusiness] Slime {moment}: world {transform.position}, ship-local {local}, aboard {(round != null && IsAboard(round))}, " +
                $"parent {(transform.parent != null ? transform.parent.name : "none")}, mode {_mode}, inFacility {InFacility}.");
        }

        private void OnHopLanded()
        {
            if (Kind == SlimeType.Scout && !IsTooBig)
            {
                var chirpRound = StartOfRound.Instance;
                bool aboard = !InFacility && chirpRound != null && IsAboard(chirpRound);
                if (ScoutChirp.ShouldPlay(true, false, InFacility, aboard, GoodForBusinessPlugin.ModConfig.ScoutChirpOnShip.Value)) PlayChirp();
            }
            if (!IsServer) return;
            EmitNoise(SlimeNoise.HopLanding);
            var p = transform.position;
            NoteFloorLevel(p.y);
            bool sameLevel = !GoalIs3() || Mathf.Abs(p.y - _goal3!.Value.y) < 1f;
            _plan.HopLanded((p.x, p.z), RestSeconds(), sameLevel);
            if ((p - _movePos).sqrMagnitude > 1f) { _movePos = p; _moveAt = Time.time; }
            NoteDoorCrossing();
            _nextOpeningCheck = 0f; // leaves an opening within 1 s of a landing
        }

        private Vector3? _lastLandLocal;
        private float _outsideShutCheckAt;
        private static P3 P(Vector3 v) => new P3(v.x, v.y, v.z);

        /// <summary>
        /// Host only. In orbit or on the descent, a door-size slime found outside the hull while the door is shut is put back inside.
        /// </summary>
        private void OutsideShutDoorTick(StartOfRound round)
        {
            if (Time.time < _outsideShutCheckAt) return;
            _outsideShutCheckAt = Time.time + 1f;
            if (!IsServer || IsTooBig || InFacility || IsAway || Captured || isEnemyDead || IsFloating || round.elevatorTransform == null) return;
            if (round.shipIsLeaving || !(round.inShipPhase || !round.shipHasLanded) || !ShipDoorGate.IsShut(round)) return;
            if (transform.parent != round.elevatorTransform || SlimeLaunch.IsLaunching(_sync) || (_hopper != null && _hopper.IsHopping)) return;
            if (Porter != null && Porter.Active) return;
            if (!ShipDoorGate.OutsideDoorway(round, transform.position)) return;
            var ship = round.elevatorTransform;
            var to = InsideDoorPoint(round);
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {DoorGate.ReturnLine(P(ship.InverseTransformPoint(transform.position)), P(ship.InverseTransformPoint(to)))} ({Kind})");
            _stuck.Reset();
            Teleport(ship.InverseTransformPoint(to), false);
        }

        /// <summary>Logs a doorway crossing by this cause (with DebugLogging) and remembers where the slime now stands, ship-local.</summary>
        private void NoteMove(Vector3 fromWorld, Vector3 toWorld, DoorCross cause)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null || InFacility) return;
            ShipDoorGate.Note(round, fromWorld, toWorld, cause);
            _lastLandLocal = round.elevatorTransform.InverseTransformPoint(toWorld);
        }

        /// <summary>With DebugLogging on, one line when this slime crosses the ship door, in either direction. A hop names its cause.</summary>
        private void NoteDoorCrossing()
        {
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && !InFacility && !IsTooBig)
            {
                var now3 = transform.position;
                var from3 = _lastLandLocal.HasValue ? round.elevatorTransform.TransformPoint(_lastLandLocal.Value) : now3;
                NoteMove(from3, now3, _hopper != null && _hopper.LastHopSqueezed ? DoorCross.Squeeze : DoorCross.Hop);
            }
            if (round == null || InFacility || IsTooBig) return;
            bool now = IsAboard(round);
            bool? before = _lastAboard;
            _lastAboard = now;
            if (before.HasValue && before.Value != now && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                LogWhere(now ? "crossed the ship door inward" : "crossed the ship door outward");
        }

        private void SetGoal3(Vector3 world, bool returning, bool fast = false)
        {
            _plan.SetGoal((world.x, world.z), returning, fast);
            _goal3 = world;
        }

        /// <summary>The goal has a height (a ship spot on some deck), and it is the current plan goal.</summary>
        private bool GoalIs3() =>
            _goal3.HasValue && Mathf.Abs(_goal3.Value.x - _plan.Goal.x) < 1e-3f && Mathf.Abs(_goal3.Value.z - _plan.Goal.z) < 1e-3f;

        /// <summary>Every peer plays this on a hop landing off the ship, so a Scout is easy to hear.</summary>
        private void PlayChirp()
        {
            if (creatureSFX == null) return;
            if (_chirp == null)
            {
                var data = ScoutChirp.Samples();
                _chirp = AudioClip.Create("GfbScoutChirp", data.Length, 1, ScoutChirp.SampleRate, false);
                _chirp.SetData(data, 0);
            }
            creatureSFX.PlayOneShot(_chirp, ScoutChirp.Volume);
        }

        /// <summary>
        /// True while the slime is on its way somewhere: to the door, home, to a deck, on an ability trip or a flee,
        /// or on a Distraction hop. Idle wandering (ship spots, moon spots, the too-big roam) keeps the idle rhythm.
        /// </summary>
        private bool IsTravelPace() =>
            _medicPlayer != null || _dTarget != null || _fleeUntil > 0f || Errand != null || (Porter != null && Porter.Active) || (Scav != null && Scav.Active)
            || _mode == Mode.Returning || _mode == Mode.ToDoor || _mode == Mode.ToDeck
            || (Kind == SlimeType.Rescue && _rGoal.HasValue) || (Kind == SlimeType.Prospector && (_pRoom >= 0 || _pLeaving))
            || (Kind == SlimeType.Scout && _leg != ScoutLeg.None);

        private float RestSeconds()
        {
            if (_dTarget != null) return 0.3f * _plan.PauseScale;
            var c = GoodForBusinessPlugin.ModConfig;
            float lo = Mathf.Min(c.IdleMinSeconds.Value, c.IdleMaxSeconds.Value), hi = Mathf.Max(c.IdleMinSeconds.Value, c.IdleMaxSeconds.Value);
            if (Kind == SlimeType.Scout && InFacility && _fleeUntil <= 0f) return StageBonus.ScoutPause(c.ScoutHopPauseSeconds.Value, StageBonusConfig.ScoutSpeed(SizeStage.Value)) * _plan.PauseScale;
            return _fleeUntil > 0f ? 0f : UnityEngine.Random.Range(lo, hi) * _plan.PauseScale;
        }

        /// <summary>Host only. Rests, picks a spot, then sends one hop at a time toward it.</summary>
        private void DriveTick(float dt)
        {
            if (IsAway || _hopper == null || _hopper.IsHopping || !GoodForBusinessPlugin.ModConfig.SlimesHop.Value) return;
            var round = StartOfRound.Instance;
            if (round == null || !CanHopNow()) return;
            // A baby-sized loop does not apply here: a grown slime always travels.
            _plan.PauseScale = TravelPace.PauseScale(IsTravelPace(), GoodForBusinessPlugin.ModConfig.TravelPauseMultiplier.Value);
            var ev = _plan.Tick(dt);
            if (ev == TravelEvent.None) return;
            if (!IsAboard(round) || InFacility || _mode == Mode.Out || IsTooBig) _stuck.Reset();
            else _stuck.NoteWant(Time.time);
            if (ev == TravelEvent.NeedDestination) PickDestination(round);
            else TryNextHop(round);
        }

        /// <summary>Host only. The Equipment Slime errand to Self Sorting Storage, or null.</summary>
        internal StorageErrand? Errand;

        internal bool Hopping => (_hopper != null && _hopper.IsHopping) || (_travelJump && Time.time < _travelUntil);
        internal float ProbeHeight => TargetProbe;
        internal bool AboardNow(StartOfRound round) => IsAboard(round);

        /// <summary>Host only. Starts hopping toward the errand goal now.</summary>
        internal void BeginErrand(StorageErrand errand)
        {
            Errand = errand;
            SetGoal3(errand.Goal, false);
        }

        private void PickDestination(StartOfRound round)
        {
            var pos = transform.position;
            if (_mode == Mode.ToDeck)
            {
                SetGoal3(InsideDoorPoint(round), false);
                return;
            }
            if (Errand != null)
            {
                SetGoal3(Errand.Goal, false);
                return;
            }
            if (FleaComeTick()) return;
            if (MedicMealTick()) return;
            if (Porter != null && Porter.Active && Porter.GoalPoint.HasValue)
            {
                SetGoal3(Porter.GoalPoint.Value, Porter.Returning);
                return;
            }
            if (Scav != null && Scav.Active)
            {
                if (Scav.Waiting) { _plan.Rest(1f); return; }
                SetGoal3(Scav.Carrying && !InFacility ? HomePoint(round) : Scav.Goal, Scav.Carrying && !InFacility);
                return;
            }
            if (Casino != null && Casino.Active)
            {
                if (Casino.Waiting) { _plan.Rest(1f); return; }
                SetGoal3(Casino.Goal, false);
                return;
            }
            if (Kind == SlimeType.Rescue && _rGoal.HasValue && (_mode == Mode.Out || _mode == Mode.Inside))
            {
                var g = _rGoal.Value;
                if (Flat(pos, g) > RescueRoute.ArriveRadius + TargetRadius) _plan.SetGoal((g.x, g.z), false);
                else _plan.Rest(RestSeconds());
                return;
            }
            if (_medicPlayer != null && _mode == Mode.Out) { MedicGoal(); return; }
            if (_dTarget != null && _mode == Mode.Out)
            {
                if (_dApproach) { if (_dApproachSpot.HasValue) _plan.SetGoal((_dApproachSpot.Value.x, _dApproachSpot.Value.z), false); else _plan.Rest(1f); }
                else PickDistractGoal(round);
                return;
            }
            if (_mode == Mode.Out)
            {
                if (IsTooBig ? TryPickRoamSpot(out var spot) : TryPickMoonSpot(out spot)) _plan.SetGoal((spot.x, spot.z), false);
                else _plan.Rest(RestSeconds());
                return;
            }
            if (_mode == Mode.ToDoor)
            {
                var outDoor = TripOutDoor();
                if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                else { _mode = Mode.Idle; _plan.Rest(RestSeconds()); }
                return;
            }
            if (GrownHomeInside)
            {
                // A slime that grew inside walks to its door. It never picks a random inside spot.
                if (TryEntrance(_gh.Door, out var ghDoor)) SetGoal3(_gh.Waypoint ?? ghDoor.inside, false);
                else _plan.Rest(1f);
                return;
            }
            if (_mode == Mode.Inside && Kind == SlimeType.Prospector && (_pRoom >= 0 || _pLeaving))
            {
                var g = _pLeaving ? _doorIn : ProspectorRoomMap.GoalIn(_pRoom, pos);
                if (g.HasValue && Flat(pos, g.Value) > ProspectorRoute.ArriveRadius) _plan.SetGoal((g.Value.x, g.Value.z), false);
                else _plan.Rest(RestSeconds());
                return;
            }
            if (_mode == Mode.Inside && Kind == SlimeType.Scout && _leg != ScoutLeg.None)
            {
                var g = _leg == ScoutLeg.Waiting ? null : ScoutGoal(_leg);
                if (g.HasValue) _plan.SetGoal((g.Value.x, g.Value.z), false);
                else _plan.Rest(RestSeconds());
                return;
            }
            if (_mode == Mode.Inside)
            {
                if (TryPickInsideNode(out var node)) _plan.SetGoal((node.x, node.z), false);
                else _plan.Rest(RestSeconds());
                return;
            }
            if (_mode == Mode.Returning)
            {
                var d = HomeGoal(round);
                _plan.SetGoal((d.x, d.z), true);
                return;
            }
            if (IsTooBig)
            {
                _plan.Rest(RestSeconds()); // it rests on the deck. Facing and bob still run.
                return;
            }
            var b = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : new Bounds(pos, Vector3.one * 6f);
            if (ShipClearance.DoorZone(pos, BodyRadius))
            {
                // Never rest in the doorway. Go to the middle of the ship.
                _plan.SetGoal((b.center.x, b.center.z), false);
                return;
            }
            bool hasThr = ShipExit.TryThresholdWorld(round, out var thrAt);
            (float, float)? doorPos = hasThr ? (thrAt.x, thrAt.z) : ((float, float)?)null;
            if (ShipWalkMap.Ready)
            {
                // An idle slime keeps its floor. About one goal in six is on another floor, so the stairs still get used.
                var doorAt = hasThr ? thrAt : (Vector3?)null;
                bool other = FloorJump.WantsOtherFloor(_rng.NextDouble());
                if (ShipWalkMap.TryPickSpot(pos, 1.5f, doorAt, 2f, _rng, out var deckSpot, false, other ? FloorPick.Other : FloorPick.Own, BodyRadius)
                    || ShipWalkMap.TryPickSpot(pos, 1.5f, doorAt, 2f, _rng, out deckSpot, false, other ? FloorPick.Own : FloorPick.Other, BodyRadius))
                {
                    SetGoal3(deckSpot, false);
                    return;
                }
            }
            if (SlimeTravel.PickShipSpot((pos.x, pos.z), (b.min.x, b.min.z), (b.max.x, b.max.z), 0.6f, 1.5f, doorPos, 2f, _rng, out var s)
                && !(ShipWalkMap.Ready && ShipWalkMap.OverlapsOpening(new Vector3(s.Item1, pos.y, s.Item2), BodyRadius)))
                _plan.SetGoal(s, false);
            else _plan.Rest(RestSeconds());
        }

        private void TryNextHop(StartOfRound round)
        {
            var pos = transform.position;
            bool aboard = IsAboard(round);
            bool onGround = ShipWalkMap.OnMap(pos, out var floorKind) && floorKind == FloorKind.Ground;
            bool outside = InFacility || !aboard || onGround;
            float maxHop = HopLength.Range(SizeConfig.StageScale(SizeStage.Value), GoodForBusinessPlugin.ModConfig.HopLengthMultiplier.Value).max;
            if (TrySuperJumpTravel(round, pos)) return;
            var rules = IsTooBig ? new HopRules { Outside = true, KeepOutOfRoom = _mode == Mode.Out } : HopRules.Default(outside);
            Vector3 hopGoal;
            var leg = MapLeg(pos, aboard, onGround, out var legRules);
            var floorTarget = FloorTarget(round, pos, aboard, ref leg, ref legRules);
            if (floorTarget.HasValue) { if (TryFloorTarget(round, pos, floorTarget.Value)) return; }
            else _stall.Reset();
            if (leg != null)
            {
                var c3 = new System.Collections.Generic.List<(float x, float y, float z)>();
                foreach (var c in leg) c3.Add((c.x, c.y, c.z));
                if (!SlimeTravel.NextHopPoint3((pos.x, pos.y, pos.z), c3, maxHop, out var n3)) { NoHop(pos); return; }
                hopGoal = new Vector3(n3.x, n3.y, n3.z);
                rules = legRules;
                // One hop climbs or drops one map edge at most (the map joins nodes within 0.55 m), whatever the rise to the far point.
                if (Mathf.Abs(n3.y - pos.y) > 0.12f) rules.MaxRise = 0.7f;
            }
            else
            {
                var to = GoalIs3() ? _goal3!.Value : new Vector3(_plan.Goal.x, pos.y, _plan.Goal.z);
                // Coming home from afar: walk to the foot of the way in, then follow the map.
                // A slime on a job never flies in (FlyHomeTick skips it), so it walks to the foot of the ramp like any other walker.
                bool flyHome = WillFlyHome();
                if (HomeWalk.AimsAtRampFoot(_mode == Mode.Returning, aboard, flyHome, ShipWalkMap.HasRoute, IsTooBig && ShipWalkMap.OnMap(pos, out _))) to = ShipWalkMap.GroundEnd;
                var bridge = BridgeStep(pos, to, maxHop, ref rules, out var bridgeGoal);
                if (bridge == BridgeStepResult.Handled) return;
                if (bridge == BridgeStepResult.None && !IsTooBig && TryLadderJump(round, pos, to, false)) return;
                _ladderGoal = to;
                var corners = PathCorners(pos, to);
                if (!aboard && !InFacility) corners = KeepOffHull(round, corners);
                if (outside) corners = AvoidMonsters(round, corners, to);
                if (bridge == BridgeStepResult.Use) hopGoal = bridgeGoal;
                else
                {
                    if (!SlimeTravel.NextHopPoint((pos.x, pos.z), corners, maxHop, out var next)) { NoHop(pos); return; }
                    hopGoal = new Vector3(next.x, pos.y, next.z);
                }
            }
            if (IsTooBig && !rules.Leg && rules.Outside) rules.BuildingClearance = Mathf.Max(0.01f, BuildingProbe.Clearance);
            _hopInfo = $"goal ({_plan.Goal.x:0.0}, {_plan.Goal.z:0.0}), next point {hopGoal}, {Flat(pos, new Vector3(_plan.Goal.x, pos.y, _plan.Goal.z)):0.0} m to goal, {Flat(pos, hopGoal):0.0} m to next point, " +
                $"{(leg != null ? "map leg" : "nav mesh")}, rules box {rules.KeepInBox} door {rules.KeepFromDoor} rise {rules.MaxRise:0.00} outside {rules.Outside}, {HopTargets.CandidateCount} candidates";
            if (leg != null && ShareNode(pos, ref hopGoal)) return;
            rules.NoExitDoorSqueeze = IsTooBig;
            _lastNarrow = 0f;
            rules.Carrier = CarryingHome;
            bool hopped = _hopper != null && _hopper.TryHopToward(hopGoal, rules);
            if (!hopped && rules.Carrier && _hopper != null && _hopper.LastRefusal == HopRefusal.OtherSlime) MakeWayForCarrier();
            if (!hopped && rules.Strip == null && _hopper != null && (_hopper.LastRefusal == HopRefusal.BodyBlocked || _hopper.LastRefusal == HopRefusal.PathBlocked))
            {
                // The next point can sit inside a doorway, where the whole body never fits. Aim past it, onto the far side.
                var dir = hopGoal - pos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    var far = hopGoal + dir.normalized * (2f * _hopper.Radius + 0.5f);
                    float narrow = _hopper.LastNarrowOpening;
                    var farRules = rules;
                    farRules.Leg = true; // the goal is only a heading and a reach, not a place to arrive at
                    hopped = _hopper.TryHopToward(far, farRules);
                    if (!hopped) { _lastNarrow = Mathf.Max(narrow, _hopper.LastNarrowOpening); }
                }
            }
            if (hopped)
            {
                _stuck.NoteHop(Time.time);
                NoteBridgeHop(pos, Flat(pos, hopGoal));
                _stripStall.Reset();
                _noFloor.NoteHop();
                _noSpotLogged = false;
                _plan.HopStarted();
                return;
            }
            var why = _hopper != null ? _hopper.LastRefusal : HopRefusal.None;
            _stuck.NoteRefusal(why, Time.time);
            LogBlocked(round, why);
            if (rules.Strip == null && Time.time > _bridgeLegUntil) NoteNoFloor(round, why, pos); // the rescue would move a slime off the deck
            if (rules.Strip != null && StripHopRefused(pos)) return;
            if (leg == null && rules.Strip == null)
            {
                _ladderStall.Note(why, (pos.x, pos.z));
                if (_ladderStall.Due && GrownHomeInside) { GrownHomeStalled(pos); return; }
                if (_ladderStall.Due && OnLadderTrip())
                {
                    // Five refusals in a row at one place never lead to a sixth identical try. A too big slime never jumps: it goes to the fallback.
                    bool onJob = Errand != null || JobBusy || (Porter != null && Porter.Active);
                    if (!IsTooBig && TryLadderJump(round, pos, _ladderGoal, true)) return;
                    if (IsTooBig && onJob && LadderFailed(round, new Climb { Foot = (pos.x, pos.y, pos.z), Top = (_ladderGoal.x, _ladderGoal.y, _ladderGoal.z) }, LadderRefusal.NoLanding, true)) return;
                }
            }
            bool givingUp = _plan.FailedHops + 1 >= SlimeTravel.MaxFailedHops;
            if (givingUp && IsTooBig && _mode == Mode.Out && AtDeck(round))
            {
                // It could not get off the deck. Rest on the deck and try again later.
                _mode = Mode.Idle;
                _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
            }
            else if (givingUp && aboard && !outside && !IsTooBig && GoalOutside(round) && LeaveShipWhy(round) == null
                     && LeaveByLaunchNow(round, LeaveReason.StuckLeaving, why.ToString()) is var launchFail)
            {
                // It has a goal outside and could not walk out: leave by launch. Never rest at the door with a job.
                if (launchFail != null)
                {
                    _mode = Mode.Idle;
                    _toDoorSince = -1f;
                    _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
                    if (Porter != null && Porter.Active) Porter.CannotLeave(launchFail);
                }
                _plan.Rest(1f);
                return;
            }
            else if (givingUp && (_mode == Mode.Out || _mode == Mode.ToDoor) && aboard && !outside)
            {
                // It could not leave. Stay in, and do not try again at once. Never wait at the sill.
                _mode = Mode.Idle;
                _toDoorSince = -1f;
                _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
                _nextRoll = Mathf.Max(_nextRoll, _cooldownUntil);
                if (ShipClearance.DoorZone(pos, BodyRadius))
                {
                    var centre = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds.center : pos;
                    if (RescueNear(centre, "gave up leaving the ship", true)) return;
                }
            }
            _plan.HopFailed(RestSeconds());
        }

        private float _lastNarrow;

        private void NoHop(Vector3 pos)
        {
            _stuck.NoteHop(Time.time);
            _plan.HopLanded((pos.x, pos.z), RestSeconds());
        }

        /// <summary>
        /// Host only. The corners of this tick's walk on the ship walk map, with the hop rules that fit it.
        /// Null when the map does not apply, and the nav mesh path is used instead.
        /// </summary>
        private System.Collections.Generic.List<Vector3>? MapLeg(Vector3 pos, bool aboard, bool onGround, out HopRules rules)
        {
            rules = default;
            // A too-big slime uses the map only to walk down or up the ramp (going out, or returning to the deck).
            if (!ShipWalkMap.Ready || InFacility || (IsTooBig && _mode != Mode.Out && _mode != Mode.Returning && _mode != Mode.ToDeck)) return null;
            System.Collections.Generic.List<Vector3> corners;
            if (_mode == Mode.Out || _mode == Mode.ToDoor)
            {
                // Out through the door while aboard. Once on the ground the nav mesh takes over.
                if (!aboard || onGround || !ShipWalkMap.TryRouteOut(pos, out corners)) return null;
                rules = new HopRules { Outside = true, Leg = true };
                return corners;
            }
            var goal = new Vector3(_plan.Goal.x, GoalIs3() ? _goal3!.Value.y : pos.y, _plan.Goal.z);
            if (_mode == Mode.ToDeck)
            {
                // A too-big slime in the room walks the ship map to the inside door point. From upstairs it takes the floor change.
                if (!ShipWalkMap.OnMap(pos, out var kind) || kind == FloorKind.Ground) return null;
                if (!ShipWalkMap.TryPath(pos, goal, out corners, BodyRadius)) return null;
                rules = new HopRules { Outside = true, Leg = true };
                return corners;
            }
            if (_mode == Mode.Returning)
            {
                // In through the door from the ground, or across the deck to the home point.
                if (!ShipWalkMap.OnMap(pos, out _)) return null;
                if (ShipClearance.FloorAt(goal, null, out float gy, out _)) goal.y = gy;
                if (!ShipWalkMap.TryPath(pos, goal, out corners, BodyRadius)) return null;
                rules = new HopRules { Outside = true, Leg = true };
                return corners;
            }
            if (!aboard || onGround || !ShipWalkMap.TryPath(pos, goal, out corners, BodyRadius)) return null;
            rules = new HopRules { KeepFromDoor = true, Leg = true };
            return corners;
        }

        /// <summary>The nav mesh is only a path query. With no path the goal is a straight line, which the hopper checks per hop.</summary>
        private static System.Collections.Generic.List<(float x, float z)> PathCorners(Vector3 from, Vector3 to)
        {
            var list = new System.Collections.Generic.List<(float x, float z)>();
            var path = new NavMeshPath();
            if (NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out var b, 2f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete)
            {
                foreach (var c in path.corners) list.Add((c.x, c.z));
                list.Add((to.x, to.z));
            }
            else if (ProbedGround.TryPath(from, to, out var probed)) return probed;
            else list.Add((to.x, to.z));
            return list;
        }

        private static float WanderRange(StartOfRound round, IReadOnlyList<float> table, int stage, float factor)
        {
            bool company = round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            return SlimeWander.EffectiveRange(SlimeWander.RangeFor(table, stage, factor), company, GoodForBusinessPlugin.ModConfig.CompanyMoonRangeMultiplier.Value);
        }

        private bool TryPickMoonSpot(out Vector3 spot)
        {
            spot = default;
            var round = StartOfRound.Instance;
            if (!ShipExit.TryOutsideWorld(round, out var ramp) || round == null) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            float range = WanderRange(round, WanderTable.ParseRange(cfg.WanderRangePerSizeStage.Value), SizeStage.Value, _sync != null ? _sync.PersonalSize : 1f);
            // A launched slime wanders around where it landed. Nothing under the hull or on the outer deck.
            var center = LaunchEnabled && _launchAnchor.HasValue ? _launchAnchor.Value : ramp;
            bool hull = ShipHullBox.TryGet(round, out var hmin, out var hmax);
            for (int i = 0; i < 6; i++)
            {
                var (x, z) = SlimeWander.PickTarget((center.x, center.z), range, _rng);
                if (!ProbedGround.Sample(new Vector3(x, ramp.y, z), 3f, out var hit)) return false;
                if (GoodForBusinessAPI.IsWanderBlocked(hit)) continue;
                if (hull && round.elevatorTransform != null)
                {
                    var l = round.elevatorTransform.InverseTransformPoint(hit);
                    if (HullKeepOut.Inside((l.x, l.z), hmin, hmax, BodyRadius + HullMargin)) continue;
                }
                if (IsShipBelow(round, hit)) continue;
                if (InKeepClearCircle(hit)) continue;
                spot = hit;
                return true;
            }
            return false;
        }

        private bool TooBigCompany(StartOfRound round) => round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;

        private float RoamRange(StartOfRound round) =>
            TooBigRoam.Range(TooBigRoam.ParseRange(GoodForBusinessPlugin.ModConfig.TooBigRoamMetersPerSizeStage.Value), SizeStage.Value,
                _sync != null ? _sync.PersonalSize : 1f, TooBigCompany(round), GoodForBusinessPlugin.ModConfig.CompanyMoonRangeMultiplier.Value);

        /// <summary>Host only. A ground spot near the ship ramp, clear of the ramp, the door, the ship room and other roaming slimes.</summary>
        private bool TryPickRoamSpot(out Vector3 spot)
        {
            spot = default;
            var round = StartOfRound.Instance;
            if (!ShipExit.TryOutsideWorld(round, out var ramp) || round == null) return false;
            if (LaunchEnabled && !AtDeck(round))
                return TryPickLaunchedSpot(round, LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip || _nearSet, out spot);
            float radius = BodyRadius;
            float keep = TooBigRoam.KeepOutMeters + radius;
            var others = new List<(float x, float z, float r)>();
            foreach (var o in GooSpawner.Live)
            {
                if (o == null || o == this || o.isEnemyDead || !o.IsTooBig || o.AtDeck(round)) continue;
                float r = o._hopper != null ? o._hopper.Radius : SlimeBody.BaseRadius;
                others.Add((o.transform.position.x, o.transform.position.z, r));
                others.Add((o._plan.Goal.x, o._plan.Goal.z, r));
            }
            ShipExit.TryThresholdWorld(round, out var doorPos);
            for (int i = 0; i < 6; i++)
            {
                if (!TooBigRoam.PickSpot((ramp.x, ramp.z), (doorPos.x, doorPos.z), RoamRange(round), keep, keep, others, radius, _rng, out var p)) return false;
                if (!ProbedGround.Sample(new Vector3(p.x, ramp.y, p.z), 3f, out var hit)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(hit)) continue;
                if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(hit)) continue;
                if (BodyBlockedAt(hit)) continue; // the whole body must fit, not only the centre
                if (InKeepClearCircle(hit)) continue;
                spot = hit;
                return true;
            }
            return false;
        }

        /// <summary>Host only. A too-big slime roams near the ship while landed. The rules are in TooBigRoam.</summary>
        private bool _loggedRoam;

        private void RunTooBig(StartOfRound round, float monster, float turnBack)
        {
            if (!round.shipHasLanded) _loggedRoam = false; // log again after the next landing
            if (RunLaunchedTooBig(round, monster, turnBack)) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool atDeck = AtDeck(round);
            float fromRamp = 0f;
            if (!atDeck && ShipExit.TryOutsideWorld(round, out var rampPoint))
            {
                var d = transform.position - rampPoint;
                d.y = 0f;
                fromRamp = d.magnitude;
            }
            var action = TooBigRoam.Decide(new RoamInput
            {
                Enabled = cfg.SlimesWander.Value,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                RecallSecondsLeft = ShipRecall.SecondsLeft,
                AtDeck = atDeck || AtRest(round),
                DistanceFromAnchor = fromRamp,
                Range = RoamRange(round),
                NearestMonsterDistance = monster,
                TurnBackDistance = turnBack,
                CooldownActive = Time.time < _cooldownUntil,
            });
            switch (action)
            {
                case RoamAction.Stay:
                    if (_mode != Mode.Idle) { _mode = Mode.Idle; _plan.Rest(1f); }
                    break;
                case RoamAction.GoOut:
                    _mode = Mode.Out;
                    if (TryPickRoamSpot(out var spot))
                    {
                        if (!_loggedRoam) { _loggedRoam = true; LogWhere("leaving the deck to roam"); }
                        _plan.SetGoal((spot.x, spot.z), false);
                    }
                    else
                    {
                        _mode = Mode.Idle;
                        _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
                        _plan.Rest(RestSeconds());
                    }
                    break;
                case RoamAction.KeepRoaming:
                    break; // the travel plan picks the next spot when its rest ends
                case RoamAction.ToDeck:
                    if (_mode != Mode.Returning || _plan.Mode == TravelMode.Resting)
                    {
                        if (_mode != Mode.Returning) LogWhere("returning to the deck");
                        _mode = Mode.Returning;
                        var d = HomePoint(round);
                        _plan.SetGoal((d.x, d.z), true);
                    }
                    break;
                case RoamAction.Teleport:
                    TeleportToShipIfOutside();
                    break;
            }
        }

        /// <summary>Where the deck is, in the world. The Bee Lover hive goes here when the slime is out.</summary>
        internal Vector3 DeckPoint(StartOfRound round) => DeckWorld(round);

        /// <summary>True when the slime stands on the deck. Needs a live round.</summary>
        internal bool OnDeck(StartOfRound round) => AtDeck(round);

        // ---- Scavenger hooks (host) ----

        /// <summary>The Scavenger trip runner, made on first use.</summary>
        internal ScavengerRunner? Scav;

        // ---- Casino visit hooks (host) ----

        /// <summary>The casino visit runner, made on first use.</summary>
        internal CasinoRunner? Casino;

        /// <summary>A job runner owns this slime: a Scavenger trip or a casino visit.</summary>
        internal bool JobBusy => (Scav != null && Scav.Active) || (Casino != null && Casino.Active);

        /// <summary>A job or a Porter run owns this slime.</summary>
        internal bool BusyNow => JobBusy || (_porter != null && _porter.Active);

        /// <summary>This slime carries a load to the ship now (Scavenger, Porter or Forager).</summary>
        internal bool CarryingHome => (Scav != null && Scav.Carrying) || (_porter != null && _porter.CarryingToShip);

        private float _makeWayAt = -99f;

        /// <summary>Host only. An idle slime near a carrier moves aside so the carrier gets through. One ask per second.</summary>
        internal void MakeWayForCarrier()
        {
            if (!IsServer || Time.time - _makeWayAt < 1f) return;
            _makeWayAt = Time.time;
            SlimeHopper? best = null;
            float bestD = 4f;
            foreach (var h in SlimeHopper.All)
            {
                if (h == null || h.transform == transform) continue;
                var other = h.GetComponent<BusinessGooAI>();
                if (other == null || other.BusyNow || other.CarryingHome || h.IsHopping) continue;
                float d = Flat(transform.position, h.transform.position);
                if (d < bestD) { bestD = d; best = h; }
            }
            if (best == null) return;
            var slime = best.GetComponent<BusinessGooAI>();
            if (slime != null && slime.RescueNear(slime.transform.position, "moved aside for a carrying slime", true))
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime moved aside for a carrying {Kind}.");
        }

        /// <summary>The slime flies in along an arc when it gets home. A slime on a job walks the ramp instead.</summary>
        private bool WillFlyHome() => HomeWalk.WillFlyHome(LaunchEnabled, IsTooBig, _mode == Mode.Returning, InFacility, BusyNow);

        internal int PlanFailedHops => _plan.FailedHops;

        private bool RunCasino(StartOfRound round, float monster, float turnBack)
        {
            if (!IsServer) return false;
            Casino ??= new CasinoRunner(this);
            return Casino.Tick(round, monster, turnBack);
        }

        private bool RunScavenger(StartOfRound round, float monster, float turnBack)
        {
            if (!IsServer) return false;
            Scav ??= new ScavengerRunner(this);
            return Scav.Tick(round, monster, turnBack);
        }

        internal float BodyReach => EquipmentDrop.BodyRadius(this);
        internal bool ScavAboard(StartOfRound round) => IsAboard(round);
        /// <summary>Where a Scavenger takes its load. A too-big slime stands in front of the ship doorway to spit it in.</summary>
        internal Vector3 ScavHome(StartOfRound round) =>
            IsTooBig && CargoDoor.TryGet(this, round, out var door) ? door.Stand : HomePoint(round);
        internal bool ScavAtHome(StartOfRound round)
        {
            if (IsTooBig)
                return CargoDoor.TryGet(this, round, out var door) ? Flat(transform.position, door.Stand) <= CargoStandReach : AtDeck(round);
            return IsAboard(round) && Flat(transform.position, HomePoint(round)) <= 2.5f;
        }

        /// <summary>How close to the stand point counts as in front of the doorway.</summary>
        internal float CargoStandReach => 1.2f + EquipmentDrop.BodyRadius(this) * 0.5f;

        /// <summary>The slime stops where it is, to spit its cargo.</summary>
        internal void HaltForSpit() => ScavHalt();

        /// <summary>The main entrance outside point, or null when the moon has none.</summary>
        internal Vector3? ScavMainDoor(StartOfRound round)
        {
            RefreshDoors(round, true);
            return _tripDoorSwap && _hasFire ? _fireOut : _doorOut;
        }

        /// <summary>Where the ship ramp meets the ground, for route checks.</summary>
        internal Vector3? ScavRamp()
        {
            return ShipExit.TryOutsideWorld(StartOfRound.Instance, out var p) ? p : (Vector3?)null;
        }

        /// <summary>Sets the travel goal for a trip. Heading out uses the out mode. Carrying uses the return mode.</summary>
        internal void ScavGoal(Vector3 world, bool carrying)
        {
            var m = InFacility ? Mode.Inside : carrying ? Mode.Returning : Mode.Out;
            if (InFacility) carrying = false;
            if (_mode == m && _goal3.HasValue && Flat(_goal3.Value, world) < 1.5f) return; // same goal: the plan goes on
            _mode = m;
            SetGoal3(world, carrying);
        }

        internal void ScavHalt()
        {
            _mode = Mode.Idle;
            _plan.Rest(1f);
        }

        /// <summary>The trip ended. A slime that is out walks home. One that is aboard just stops.</summary>
        internal void ScavHeadHome(StartOfRound round)
        {
            if (InFacility && !isEnemyDead) return; // the runner walks it out
            if (isEnemyDead || IsAboard(round)) { ScavHalt(); return; }
            _mode = Mode.Returning;
            var h = HomePoint(round);
            _plan.SetGoal((h.x, h.z), true);
        }

        internal bool ScavInFacility => InFacility;
        internal bool ScavPlayerNearby => PlayerNearby(LanternTrip.WatchDistance);

        /// <summary>Every entrance of the level: id, inside point, outside point.</summary>
        internal IReadOnlyList<(int id, Vector3 inside, Vector3 outside)> ScavEntrances(StartOfRound round)
        {
            RefreshDoors(round, true);
            return _entrances;
        }

        /// <summary>Goes in by an entrance: lands on its inside point.</summary>
        internal void ScavEnter(StartOfRound round, Vector3 inside)
        {
            NoteDoorReached();
            ClearTripHold(false);
            Teleport(round.elevatorTransform.InverseTransformPoint(inside), true);
            _mode = Mode.Inside;
            _plan.Rest(0.5f);
        }

        /// <summary>Goes out by an entrance: lands on its outside point.</summary>
        internal void ScavExit(StartOfRound round, Vector3 outside)
        {
            ClearTripHold(false);
            NoteLeftDoor(LabelAtOutside(outside));
            Teleport(round.elevatorTransform.InverseTransformPoint(outside), false);
            _mode = Mode.Returning;
            _plan.Rest(0.5f);
        }

        private static string LabelAtOutside(Vector3 outside)
        {
            foreach (var e in _entrances) if (Flat(e.outside, outside) < 2f) return DoorLanding.Label(e.id);
            return DoorLanding.Label(0);
        }

        /// <summary>The stuck fallback: lands on a point inside the facility.</summary>
        internal void ScavTeleportInside(StartOfRound round, Vector3 world)
        {
            Teleport(round.elevatorTransform.InverseTransformPoint(world), true);
            _mode = Mode.Inside;
            _plan.Rest(0.5f);
        }

        // ---- Lantern trip (host) ----

        /// <summary>The point of the main entrance, outside (true) or inside (false). Null when the level has none.</summary>
        private static Vector3? MainDoor(bool outside) => outside ? _doorOut : _doorIn;

        private static readonly DoorLookup DoorCache = new DoorLookup();
        private static Vector3? _doorOut, _doorIn;
        /// <summary>The fire exit points, outside and inside. Both are the main entrance points when the moon has no fire exit.</summary>
        private static Vector3? _fireOut, _fireIn;
        private static bool _hasFire;
        private static int _fireId;
        private static Vector3? _doorOutFwd, _fireOutFwd;

        /// <summary>
        /// Host only. Asks the game for the main entrance once per landing. The game logs an error when there is none,
        /// so this never runs in orbit or on the Company moon, and a miss waits before it tries again.
        /// </summary>
        private static void RefreshDoors(StartOfRound round, bool wanted)
        {
            bool landed = wanted && round.shipHasLanded && !round.inShipPhase && RoundManager.Instance != null;
            if (!DoorCache.ShouldLookup(landed, Time.time))
            {
                if (!landed) { _doorOut = null; _doorIn = null; _fireOut = null; _fireIn = null; _hasFire = false; _entrances.Clear(); ResetDoorState(); }
                return;
            }
            var o = RoundManager.FindMainEntranceScript(true);
            var i = RoundManager.FindMainEntranceScript(false);
            _doorOut = o != null && o.entrancePoint != null ? o.entrancePoint.position : (Vector3?)null;
            _doorIn = i != null && i.entrancePoint != null ? i.entrancePoint.position : (Vector3?)null;
            _fireOut = _doorOut; _fireIn = _doorIn; _hasFire = false; _fireId = 0;
            _doorOutFwd = o != null && o.entrancePoint != null ? o.entrancePoint.forward : (Vector3?)null;
            _fireOutFwd = _doorOutFwd;
            var all = FindObjectsOfType<EntranceTeleport>();
            var ids = new System.Collections.Generic.List<int>();
            foreach (var e in all) if (e != null) ids.Add(e.entranceId);
            _entrances.Clear();
            foreach (int id in new System.Collections.Generic.SortedSet<int>(ids))
            {
                Vector3? eo = null, ei = null;
                foreach (var e in all)
                {
                    if (e == null || e.entranceId != id || e.entrancePoint == null) continue;
                    if (e.isEntranceToBuilding) eo = e.entrancePoint.position; else ei = e.entrancePoint.position;
                }
                if (eo.HasValue && ei.HasValue) _entrances.Add((id, ei.Value, eo.Value));
            }
            int fire = ScoutRoute.PickEntrance(ids);
            if (fire >= 1)
            {
                Vector3? fo = null, fi = null;
                foreach (var e in all)
                {
                    if (e == null || e.entranceId != fire || e.entrancePoint == null) continue;
                    if (e.isEntranceToBuilding) fo = e.entrancePoint.position; else fi = e.entrancePoint.position;
                }
                if (fo.HasValue && fi.HasValue)
                {
                    _fireOut = fo; _fireIn = fi; _hasFire = true; _fireId = fire;
                    foreach (var e in all)
                        if (e != null && e.entranceId == fire && e.isEntranceToBuilding && e.entrancePoint != null) _fireOutFwd = e.entrancePoint.forward;
                }
            }
            DoorCache.Report(_doorOut.HasValue && _doorIn.HasValue, Time.time);
        }

        private bool PlayerNearby(float range)
        {
            var players = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            if (players == null) return false;
            foreach (var p in players)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                if ((p.transform.position - transform.position).sqrMagnitude < range * range) return true;
            }
            return false;
        }

        /// <summary>A random inside AI node, within 30 m of the slime when one is. Null when there are none.</summary>
        private bool TryPickInsideNode(out Vector3 node)
        {
            node = default;
            var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (nodes == null || nodes.Length == 0) return false;
            for (int i = 0; i < 6; i++)
            {
                var n = nodes[_rng.Next(nodes.Length)];
                if (n == null) continue;
                if (i < 5 && (n.transform.position - transform.position).sqrMagnitude > 30f * 30f) continue;
                node = n.transform.position;
                return true;
            }
            return false;
        }

        /// <summary>The kinds that walk into the facility by the main entrance and wait there: Lantern.</summary>
        internal static bool UsesLanternTrip(SlimeType kind) => kind == SlimeType.Lantern;

        /// <summary>The slime's goal for the wander range. Only an idle slime is held to the range.</summary>
        private WanderGoal CurrentGoal(StartOfRound round, bool homeNow)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool tripActive = (Porter != null && Porter.Active) || (Scav != null && Scav.Active);
            bool inside = cfg.SlimesWander.Value && !IsTooBig && !InFacility && !OnCompany(round);
            bool facility = inside && Kind switch
            {
                SlimeType.Lantern => cfg.LanternGoesInside.Value,
                SlimeType.Scout => cfg.ScoutGoesInside.Value,
                SlimeType.Prospector => cfg.ProspectorGoesInside.Value && !AbilityUsedToday,
                SlimeType.Rescue => cfg.RescueGoesInside.Value && HungToDryApi.Available,
                _ => false,
            };
            return SlimeWander.GoalFor(_mode == Mode.Returning, homeNow || ShipRecall.Active, tripActive, facility);
        }

        /// <summary>Host only. Returns true when the Lantern rules took over this tick. Used by the Lantern kind.</summary>
        private bool RunLantern(StartOfRound round, float monster, float turnBack, bool inShip)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            bool goesInside = cfg.LanternGoesInside.Value;
            RefreshDoors(round, goesInside && cfg.SlimesWander.Value && !company);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            float toDoor = 0f;
            if (outDoor.HasValue)
            {
                var d = transform.position - outDoor.Value;
                d.y = 0f;
                toDoor = d.magnitude;
            }
            var action = LanternTrip.Decide(new LanternInput
            {
                IsLantern = true,
                GoesInside = goesInside,
                SlimesWander = cfg.SlimesWander.Value,
                OnCompanyMoon = company,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                InFacility = InFacility,
                DoorsFound = outDoor.HasValue && inDoor.HasValue,
                CooldownActive = Time.time < _cooldownUntil,
                DistanceToDoor = toDoor,
                AboardWithRoute = inShip && ShipWalkMap.CanLeave(transform.position),
                NoProgressSeconds = Time.time - _moveAt,
                SecondsGoingToDoor = _toDoorSince >= 0f ? Time.time - _toDoorSince : 0f,
                NearestMonsterDistance = monster,
                Aboard = IsAboard(round),
                GaveUp = _holdGaveUp,
                TurnBackDistance = turnBack,
            });
            switch (action)
            {
                case LanternAction.None:
                    if (_mode == Mode.ToDoor) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
                    return false;
                case LanternAction.GoToDoor:
                    if (GaveUpLanding && _mode != Mode.ToDoor) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere("going to the main entrance");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    return true;
                case LanternAction.TeleportToDoor:
                    if (outDoor.HasValue && TryDoorJump(round, TripDoorTarget()!.Value, true))
                    {
                        _doorFallback = true;
                        _toDoorSince = Time.time;
                        _mode = Mode.ToDoor;
                        return true;
                    }
                    // Cannot walk out of the ship, and nobody is near to see it. Jump to the outside door.
                    LogWhere(IsAboard(round) ? "cannot leave the ship, jumping to the main entrance" : "cannot reach the entrance on foot, jumping to it");
                    _doorFallback = true;
                    _toDoorSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.ToDoor;
                    return true;
                case LanternAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("entering the facility");
                    NoteDoorReached();
                    _toDoorSince = -1f;
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    Celebrate(DanceReason.LanternInside);
                    return true;
                case LanternAction.Wander:
                    if (_mode != Mode.Inside) { _mode = Mode.Inside; _plan.Rest(1f); }
                    return true;
                case LanternAction.HoldBack:
                    return HoldTrip(round, turnBack, outDoor);
                case LanternAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case LanternAction.TeleportHome:
                    TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }

        private void SetLeg(ScoutLeg leg) { _leg = leg; _legSince = Time.time; }

        /// <summary>The inside point the current leg walks to. The start leg goes to the fire exit, or the far side of the facility when there is none.</summary>
        private Vector3? ScoutGoal(ScoutLeg leg)
        {
            if (leg == ScoutLeg.ToStart)
            {
                if (_hasFire) return _fireIn;
                if (!_startGoal.HasValue && _doorIn.HasValue) _startGoal = FarthestNodeFrom(_doorIn.Value);
                return _startGoal ?? _doorIn;
            }
            return _doorIn;
        }

        private static Vector3? FarthestNodeFrom(Vector3 from)
        {
            var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (nodes == null) return null;
            Vector3? best = null;
            float bestD = -1f;
            foreach (var n in nodes)
            {
                if (n == null) continue;
                float d = (n.transform.position - from).sqrMagnitude;
                if (d > bestD) { bestD = d; best = n.transform.position; }
            }
            return best;
        }

        private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }

        /// <summary>Host only. Returns true when the Scout rules took over this tick.</summary>
        private bool RunScout(StartOfRound round, float monster, float turnBack)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            RefreshDoors(round, cfg.ScoutGoesInside.Value && cfg.SlimesWander.Value && !company);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            float toDoor = outDoor.HasValue ? Flat(transform.position, outDoor.Value) : 0f;
            var goal = InFacility ? ScoutGoal(_leg == ScoutLeg.None ? ScoutLeg.ToMain : _leg) : null;
            var action = ScoutRoute.Decide(new ScoutInput
            {
                IsScout = true,
                Leg = _leg,
                DistanceToGoal = goal.HasValue ? Flat(transform.position, goal.Value) : 0f,
                SecondsInLeg = Time.time - _legSince,
                WaitSeconds = cfg.ScoutWaitSeconds.Value,
                PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                Trip = new LanternInput
                {
                    GoesInside = cfg.ScoutGoesInside.Value,
                    SlimesWander = cfg.SlimesWander.Value,
                    OnCompanyMoon = company,
                    ShipLanded = round.shipHasLanded,
                    DoorOpen = !round.hangarDoorsClosed,
                    RecallActive = ShipRecall.Active,
                    PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                    InFacility = InFacility,
                    DoorsFound = outDoor.HasValue && inDoor.HasValue && _doorIn.HasValue,
                    CooldownActive = Time.time < _cooldownUntil,
                    DistanceToDoor = toDoor,
                    AboardWithRoute = IsAboard(round) && ShipWalkMap.CanLeave(transform.position),
                    NoProgressSeconds = Time.time - _moveAt,
                    SecondsGoingToDoor = _toDoorSince >= 0f ? Time.time - _toDoorSince : 0f,
                    NearestMonsterDistance = monster,
                    Aboard = IsAboard(round),
                    GaveUp = _holdGaveUp,
                    TurnBackDistance = turnBack,
                },
            });
            switch (action)
            {
                case ScoutAction.None:
                    if (_mode == Mode.ToDoor) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
                    return false;
                case ScoutAction.GoToDoor:
                    if (GaveUpLanding && _mode != Mode.ToDoor) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere(_hasFire ? "going to the fire exit" : "going to the main entrance");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    return true;
                case ScoutAction.TeleportToDoor:
                    if (outDoor.HasValue && TryDoorJump(round, TripDoorTarget()!.Value, true))
                    {
                        _doorFallback = true;
                        _toDoorSince = Time.time;
                        _mode = Mode.ToDoor;
                        return true;
                    }
                    LogWhere(IsAboard(round) ? "cannot leave the ship, jumping to the entrance" : "cannot reach the entrance on foot, jumping to it");
                    _doorFallback = true;
                    _toDoorSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.ToDoor;
                    return true;
                case ScoutAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("entering the facility");
                    NoteDoorReached();
                    _toDoorSince = -1f;
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    SetLeg(ScoutLeg.None);
                    return true;
                case ScoutAction.GoToMain:
                    if (_leg != ScoutLeg.ToMain)
                    {
                        LogWhere("scouting to the main entrance");
                        SetLeg(ScoutLeg.ToMain);
                        _mode = Mode.Inside;
                        if (_doorIn.HasValue) _plan.SetGoal((_doorIn.Value.x, _doorIn.Value.z), false);
                    }
                    return true;
                case ScoutAction.Wait:
                    if (_leg != ScoutLeg.Waiting)
                    {
                        LogWhere("waiting at the main entrance");
                        SetLeg(ScoutLeg.Waiting);
                        _mode = Mode.Inside;
                        _plan.Rest(1f);
                        Celebrate(DanceReason.ScoutReachedMain);
                    }
                    return true;
                case ScoutAction.GoToStart:
                    if (_leg != ScoutLeg.ToStart)
                    {
                        LogWhere("scouting back to the start");
                        SetLeg(ScoutLeg.ToStart);
                        _startGoal = null;
                        _mode = Mode.Inside;
                        var g = ScoutGoal(ScoutLeg.ToStart);
                        if (g.HasValue) _plan.SetGoal((g.Value.x, g.Value.z), false);
                    }
                    return true;
                case ScoutAction.TeleportToGoal:
                    {
                        var g = ScoutGoal(_leg);
                        if (!g.HasValue) return true;
                        LogWhere("stuck, jumping to the end of the leg");
                        var leg = _leg;
                        Teleport(round.elevatorTransform.InverseTransformPoint(g.Value), true);
                        SetLeg(leg);
                    }
                    return true;
                case ScoutAction.HoldBack:
                    return HoldTrip(round, turnBack, InFacility ? goal : outDoor);
                case ScoutAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case ScoutAction.TeleportHome:
                    TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }

        // ---- Porter Slime (host decides, RPCs show it on every peer) ----

        /// <summary>Host only. The Porter run, or null for any other kind.</summary>
        internal PorterRun? Porter
        {
            get
            {
                if (Kind != SlimeType.Porter && Kind != SlimeType.Forager) return _porter;
                bool forager = Kind == SlimeType.Forager;
                if (_porter != null && _porter.Forager != forager) { _porter.End("the slime changed kind"); _porter = null; }
                return _porter ??= new PorterRun(this, forager);
            }
        }
        private PorterRun? _porter;
        private static AudioClip? _bang;
        private readonly List<Transform> _carryPoints = new List<Transform>();
        private Transform? _pushPoint;

        private bool RunPorter(StartOfRound round, float monster, float turnBack)
        {
            var run = Porter;
            if (run == null) return false;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            RefreshDoors(round, !company && GoodForBusinessPlugin.ModConfig.SlimesWander.Value);
            return run.Tick(round, monster, turnBack, company);
        }

        /// <summary>A grown Porter inside the ship must have a way out. A too-big one is outside already.</summary>
        internal bool PorterCanStart(StartOfRound round) => IsTooBig || !IsAboard(round) || ShipWalkMap.CanLeave(transform.position);

        internal Vector3? PorterEntrance(StartOfRound round) => _tripDoorSwap && _hasFire ? _fireOut : _doorOut;

        /// <summary>Where a trip ends: just inside the ship door, or the ground by the door for a too-big slime.</summary>
        internal Vector3 PorterHome(StartOfRound round)
        {
            if (IsTooBig && CargoDoor.TryGet(this, round, out var cargoDoor)) return cargoDoor.Stand;
            if (IsTooBig) return TooBigHome(round);
            return InsideDoorPoint(round);
        }

        internal void PorterGoTo(Vector3 world, bool returning)
        {
            _mode = returning ? Mode.Returning : Mode.Out;
            if (GoalIs3() && Flat(_goal3!.Value, world) < 0.4f && _plan.Mode != TravelMode.Resting) return;
            SetGoal3(world, returning);
        }

        /// <summary>Host only. The nearest monster that can hurt this Porter, and its distance. Same rule as the turn-back.</summary>
        internal float PorterThreat(out string name)
        {
            float d = NearestMonster(out var who);
            name = who != null && who.enemyType != null ? who.enemyType.enemyName : "monster";
            return d;
        }

        /// <summary>Host only. The Porter delivered, or reached home: the give-up mark goes, also for a too-big slime that is never aboard.</summary>
        internal void PorterClearGaveUp() => ClearTripHold(true);

        /// <summary>Host only. A Porter run that starts aboard with no walk route leaves by launch.</summary>
        internal string? PorterLaunchOut(StartOfRound round) => LeaveByLaunchNow(round, LeaveReason.NoWalkRoute, "no walk route");

        /// <summary>The ship state that stops a leave launch (shut door, orbit, take-off, recall), or null.</summary>
        private static string? LeaveShipWhy(StartOfRound round)
            => LeaveByLaunch.ShipWhy(round.shipHasLanded && !round.shipIsLeaving, !round.hangarDoorsClosed, round.inShipPhase, GoodForBusiness.Patches.ShipRecall.Active);

        private float _lastLeaveLaunch = -100f;
        private readonly LeaveStall _leaveStall = new LeaveStall();

        /// <summary>
        /// Host only. A slime aboard with a goal outside leaves by the door launch, the same arc as the landing launch,
        /// to a free spot near its route. Returns null when it launched, or the reason it cannot.
        /// </summary>
        internal string? LeaveByLaunchNow(StartOfRound round, LeaveReason why, string detail)
        {
            if (!LaunchEnabled) return "aboard with no way out and launch is off";
            if (_sync == null || round.elevatorTransform == null) return "aboard with no way out and no launch";
            string? shipWhy = LeaveShipWhy(round);
            if (shipWhy != null) return shipWhy;
            string busy = PorterLaunchBusy();
            if (busy.Length > 0) return "launch busy: " + busy;
            var (min, max) = LaunchBandNow(false);
            if (!TryFindLaunchSpot(round, min, max, false, out var spot, out bool usedFallback)) return "no ground it can hop from";
            BeginLaunch(round, spot, usedFallback, false, null, 0f, true);
            _lastLeaveLaunch = Time.time;
            _leaveStall.Reset();
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Slime leaves by launch (" + (why == LeaveReason.NoWalkRoute ? "no walk route" : "stuck leaving, " + detail) + "): " + Kind);
            return null;
        }

        /// <summary>Host only. The slime has a goal outside the ship: a Porter run, a job, or a walk out.</summary>
        private bool GoalOutside(StartOfRound round)
        {
            if (Porter != null && Porter.Active && Porter.GoalPoint.HasValue && ShipExit.Side(round, Porter.GoalPoint.Value) > 0f) return true;
            return JobBusy || _mode == Mode.Out || _mode == Mode.ToDoor;
        }

        /// <summary>Host only, each AI interval. A slime with a goal outside and no way to walk out, or stuck on the way, launches.</summary>
        private void LeaveTick(StartOfRound round)
        {
            if (IsTooBig || round.elevatorTransform == null) return;
            bool aboard = IsAboard(round);
            // Any mode: a Porter run with its goal outside may sit Idle at the door.
            bool leaving = aboard && GoalOutside(round);
            var pos = transform.position;
            if (!aboard || !leaving) _leaveStall.Reset();
            else if (ShipExit.TryThresholdWorld(round, out var th)) _leaveStall.Note(Time.time, Flat(pos, th));
            if (!aboard || !ShipWalkMap.Ready) return;
            var d = LeaveByLaunch.Decide(new LeaveInput
            {
                LaunchOn = LaunchEnabled && _sync != null, Aboard = aboard, TooBig = IsTooBig, GoalOutside = GoalOutside(round),
                Landed = round.shipHasLanded && !round.shipIsLeaving, DoorOpen = !round.hangarDoorsClosed,
                Leaving = leaving, InShipPhase = round.inShipPhase, Recall = GoodForBusiness.Patches.ShipRecall.Active,
                Busy = PorterLaunchBusy().Length > 0, HasWalkRoute = ShipWalkMap.CanLeave(pos),
                StalledSeconds = _leaveStall.Stalled(Time.time), GaveUpLeaving = false,
                SecondsSinceLastLeaveLaunch = Time.time - _lastLeaveLaunch,
            });
            if (d.step == LeaveStep.Launch)
            {
                string? fail = LeaveByLaunchNow(round, d.reason, _hopper != null ? _hopper.LastRefusal.ToString() : "");
                if (fail != null && Porter != null && Porter.Active) Porter.CannotLeave(fail);
            }
            else if (d.step == LeaveStep.CannotLeave && Porter != null && Porter.Active) Porter.CannotLeave(d.why);
        }

        /// <summary>Why the slime cannot launch now ("" when it can). The start rule logs it.</summary>
        internal string PorterLaunchBusy()
        {
            if (IsFloating) return "floating";
            if (Captured) return "captured";
            if (InFacility) return "in the facility";
            if (Errand != null) return "on an errand";
            if (_sync != null && SlimeLaunch.IsLaunching(_sync)) return "already launching";
            if (Hopping) return "hopping";
            return "";
        }

        internal bool PorterLaunchOn => LaunchEnabled && _sync != null;

        /// <summary>Host only. The slime is at its home spot: aboard, or (too big) near the ship door.</summary>
        internal bool PorterAtHome(StartOfRound round)
            => IsAboard(round) || (IsTooBig && Flat(transform.position, PorterHome(round)) < 15f);

        internal void PorterRunEnded()
        {
            _mode = Mode.Idle;
            _plan.Rest(1f);
        }

        private Transform CarryPoint(int slot, int count)
        {
            while (_carryPoints.Count <= slot)
            {
                var go = new GameObject("PorterCarry" + _carryPoints.Count);
                go.transform.SetParent(transform, false);
                _carryPoints.Add(go.transform);
            }
            float r = EquipmentDrop.BodyRadius(this);
            float h = EquipmentDrop.BodyHeight(this);
            var s = PorterRules.CarrySlot(slot, count);
            var t = _carryPoints[slot];
            t.position = transform.position + new Vector3(s.x * r, s.y * h, s.z * r);
            return t;
        }

        /// <summary>Every peer. The item rides in the body, the way a Hoarding Bug carries one.</summary>
        [ClientRpc]
        internal void PorterGrabClientRpc(NetworkObjectReference itemRef, int slot, int count)
        {
            if (!itemRef.TryGet(out var obj)) return;
            var item = obj.GetComponent<GrabbableObject>();
            if (item == null) return;
            item.parentObject = CarryPoint(slot, count);
            item.hasHitGround = false;
            item.GrabItemFromEnemy(this);
            item.isHeldByEnemy = true;
            item.EnablePhysics(false);
        }

        /// <summary>Every peer. The item leaves the body and lands at a spot. With credit, the ship counts it.</summary>
        [ClientRpc]
        internal void PorterDropClientRpc(NetworkObjectReference itemRef, Vector3 landingLocal, bool aboard, bool credit)
        {
            if (!itemRef.TryGet(out var obj)) return;
            var item = obj.GetComponent<GrabbableObject>();
            if (item == null) return;
            ReleaseFromBody(item);
            if (_sync != null) _sync.TossCarried(item, landingLocal, aboard);
            if (credit && aboard) PorterShipCredit.Credit(item);
        }

        /// <summary>
        /// Every peer. Let-go cargo falls to the ground with the game's own fall. No coroutine runs on the slime,
        /// so a death or a despawn cannot leave the item in the air. The item starts from where it is now.
        /// </summary>
        [ClientRpc]
        internal void PorterFallClientRpc(NetworkObjectReference itemRef, Vector3 spotLocal, bool aboard)
        {
            if (!itemRef.TryGet(out var obj)) return;
            var item = obj.GetComponent<GrabbableObject>();
            if (item == null) return;
            ReleaseFromBody(item);
            try
            {
                var round = StartOfRound.Instance;
                Transform? parent = aboard
                    ? (round != null ? round.elevatorTransform : null)
                    : (RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null);
                if (parent != null) item.transform.SetParent(parent, true);
                item.isInElevator = aboard;
                item.isInShipRoom = aboard;
                var spot = parent != null ? parent.TransformPoint(spotLocal) : spotLocal;
                var floor = item.GetItemFloorPosition(spot + Vector3.up * 0.15f);
                var startLocal = item.transform.localPosition;
                item.startFallingPosition = startLocal;
                item.targetFloorPosition = parent != null ? parent.InverseTransformPoint(floor) : floor;
                item.fallTime = 0f;
                item.hasHitGround = false;
                item.reachedFloorTarget = false;
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Porter fall failed: " + e.Message); }
        }

        /// <summary>Host only. The last hop refusal and the object that caused it, for the stuck line.</summary>
        internal void HopRefusalNow(out string refusal, out string blocker)
        {
            refusal = ""; blocker = "";
            if (_hopper != null && _hopper.LastRefusal != HopRefusal.None) { refusal = _hopper.LastRefusal.ToString(); blocker = _hopper.LastBlocker; return; }
            if (_stuck.LastRefusal != HopRefusal.None) refusal = _stuck.LastRefusal.ToString();
        }

        private void ReleaseFromBody(GrabbableObject item)
        {
            item.parentObject = null;
            try { item.DiscardItemFromEnemy(); } catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Porter release failed: " + e.Message); }
            item.isHeldByEnemy = false;
            item.EnablePhysics(true);
        }

        /// <summary>Every peer. A cart item sits in the cart as a child, the way a player puts it there.</summary>
        [ClientRpc]
        internal void PorterCartLoadClientRpc(NetworkObjectReference cartRef, NetworkObjectReference itemRef, Vector3 cartLocal)
        {
            if (!cartRef.TryGet(out var c) || !itemRef.TryGet(out var o)) return;
            var item = o.GetComponent<GrabbableObject>();
            if (item == null) return;
            item.parentObject = null;
            item.transform.SetParent(c.transform, false);
            item.transform.localPosition = cartLocal;
            item.startFallingPosition = cartLocal;
            item.targetFloorPosition = cartLocal;
            item.fallTime = 1f;
            item.hasHitGround = true;
            item.reachedFloorTarget = true;
        }

        /// <summary>Every peer. The cart rides in front of the slime, or is let go.</summary>
        [ClientRpc]
        internal void PorterPushClientRpc(NetworkObjectReference cartRef, bool on)
        {
            if (!cartRef.TryGet(out var c)) return;
            var cart = c.GetComponent<GrabbableObject>();
            if (cart == null) return;
            if (!on) { ReleaseFromBody(cart); return; }
            if (_pushPoint == null)
            {
                var go = new GameObject("PorterPush");
                go.transform.SetParent(transform, false);
                _pushPoint = go.transform;
            }
            float r = EquipmentDrop.BodyRadius(this);
            _pushPoint.position = transform.position + transform.forward * (r + 0.9f);
            cart.parentObject = _pushPoint;
            cart.hasHitGround = false;
            cart.GrabItemFromEnemy(this);
            cart.isHeldByEnemy = true;
            cart.EnablePhysics(false);
        }

        /// <summary>Every peer plays the muffled bang when a too-big Porter eats a trap.</summary>
        [ClientRpc]
        internal void PorterBangClientRpc()
        {
            if (creatureSFX == null) return;
            if (_bang == null)
            {
                var data = PorterBang.Samples();
                _bang = AudioClip.Create("GfbPorterBang", data.Length, 1, PorterBang.SampleRate, false);
                _bang.SetData(data, 0);
            }
            creatureSFX.PlayOneShot(_bang, PorterBang.Volume);
        }

        /// <summary>Every peer plays the sniff when the Prospector picks a room.</summary>
        [ClientRpc]
        private void SniffClientRpc()
        {
            if (creatureSFX == null) return;
            if (_sniff == null)
            {
                var data = ProspectorSniff.Samples();
                _sniff = AudioClip.Create("GfbProspectorSniff", data.Length, 1, ProspectorSniff.SampleRate, false);
                _sniff.SetData(data, 0);
            }
            creatureSFX.PlayOneShot(_sniff, ProspectorSniff.Volume);
        }

        /// <summary>Every peer shows the happy dance for this long.</summary>
        [ClientRpc]
        internal void DanceClientRpc(float seconds, int reason)
        {
            GetComponent<BabySlime>()?.StartDance(seconds);
            GetComponent<SlimeNetworkSync>()?.PlayCelebrateSound();
            GoodForBusinessAPI.RaiseHappyDance(gameObject, GoodForBusinessAPI.ToApi(Kind), GoodForBusinessAPI.ToApi((DanceReason)reason));
        }

        /// <summary>Host only. A short happy dance in place. No hops while it runs.</summary>
        internal bool Celebrate(DanceReason reason) => Celebrate(reason, SlimeDance.Seconds);

        internal bool Celebrate(DanceReason reason, float seconds)
        {
            if (!IsServer || !IsSpawned || _sync == null) return false;
            if (!Celebration.CanStart(_sync.HostEmotion))
            {
                if (DebugOn) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {Growth.KindName(Kind)} dance skipped ({reason}): scared or hurt.");
                return false;
            }
            BeginSpitShow(seconds);
            EmitNoise(SlimeNoise.Dance);
            _sync.HoldHappy(seconds);
            DanceClientRpc(seconds, (int)reason);
            if (DebugOn) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {Celebration.LogLine(Growth.KindName(Kind), reason, seconds)}");
            return true;
        }

        private bool DebugOn => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        /// <summary>Host only. Returns true when the Prospector rules took over this tick.</summary>
        private bool RunProspector(StartOfRound round, float monster, float turnBack)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            RefreshDoors(round, cfg.ProspectorGoesInside.Value && cfg.SlimesWander.Value && !company);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            float toDoor = outDoor.HasValue ? Flat(transform.position, outDoor.Value) : 0f;
            Vector3? goal = null;
            bool nothing = false;
            if (InFacility && !_pLeaving)
            {
                if (!ProspectorRoomMap.Refresh()) nothing = true;
                else
                {
                    if (_pRoom < 0 || !ProspectorRoomMap.HasScrap(_pRoom))
                    {
                        bool hadRoom = _pRoom >= 0;
                        int room = ProspectorRoomMap.Pick(transform.position, out float dist, out int scrap, out int blocked);
                        if (hadRoom)
                        {
                            if (DebugOn) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Prospector Slime: room {_pRoom} has no untouched scrap left.");
                            Celebrate(DanceReason.ProspectorDone);
                        }
                        _pRoom = room;
                        _pLegSince = Time.time;
                        if (room >= 0)
                        {
                            SniffClientRpc();
                            if (DebugOn) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Prospector Slime picked room {room} of {ProspectorRoomMap.RoomCount}: walking distance {dist:0.0} m, {scrap} untouched scrap, {blocked} locked doorway(s).");
                        }
                        else nothing = true;
                    }
                    if (_pRoom >= 0) goal = ProspectorRoomMap.GoalIn(_pRoom, transform.position);
                }
            }
            if (_pLeaving) goal = inDoor;
            var action = ProspectorRoute.Decide(new ProspectorInput
            {
                IsProspector = true,
                DoneToday = AbilityUsedToday,
                HasTarget = _pRoom >= 0 && !_pLeaving,
                NothingLeft = nothing || _pLeaving,
                LeavingNow = _pLeaving,
                DistanceToGoal = goal.HasValue ? Flat(transform.position, goal.Value) : 0f,
                DistanceToExit = inDoor.HasValue ? Flat(transform.position, inDoor.Value) : 0f,
                SecondsInLeg = Time.time - _pLegSince,
                PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                Trip = new LanternInput
                {
                    GoesInside = cfg.ProspectorGoesInside.Value,
                    SlimesWander = cfg.SlimesWander.Value,
                    OnCompanyMoon = company,
                    ShipLanded = round.shipHasLanded,
                    DoorOpen = !round.hangarDoorsClosed,
                    RecallActive = ShipRecall.Active,
                    PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                    InFacility = InFacility,
                    DoorsFound = outDoor.HasValue && inDoor.HasValue,
                    CooldownActive = Time.time < _cooldownUntil,
                    DistanceToDoor = toDoor,
                    AboardWithRoute = IsAboard(round) && ShipWalkMap.CanLeave(transform.position),
                    NoProgressSeconds = Time.time - _moveAt,
                    SecondsGoingToDoor = _toDoorSince >= 0f ? Time.time - _toDoorSince : 0f,
                    NearestMonsterDistance = monster,
                    Aboard = IsAboard(round),
                    GaveUp = _holdGaveUp,
                    TurnBackDistance = turnBack,
                },
            });
            switch (action)
            {
                case ProspectorAction.None:
                    if (_mode == Mode.ToDoor) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
                    return false;
                case ProspectorAction.GoToDoor:
                    if (GaveUpLanding && _mode != Mode.ToDoor) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere("going to the main entrance");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    return true;
                case ProspectorAction.TeleportToDoor:
                    if (outDoor.HasValue && TryDoorJump(round, TripDoorTarget()!.Value, true))
                    {
                        _doorFallback = true;
                        _toDoorSince = Time.time;
                        _mode = Mode.ToDoor;
                        return true;
                    }
                    LogWhere(IsAboard(round) ? "cannot leave the ship, jumping to the entrance" : "cannot reach the entrance on foot, jumping to it");
                    _doorFallback = true;
                    _toDoorSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.ToDoor;
                    return true;
                case ProspectorAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("entering the facility");
                    NoteDoorReached();
                    _toDoorSince = -1f;
                    _pRoom = -1;
                    _pLeaving = false;
                    _pLegSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    return true;
                case ProspectorAction.GoToRoom:
                    if (_mode != Mode.Inside) { _mode = Mode.Inside; _plan.Rest(1f); }
                    else if (_plan.Mode == TravelMode.Resting && goal.HasValue) _plan.SetGoal((goal.Value.x, goal.Value.z), false);
                    return true;
                case ProspectorAction.Wait:
                    _mode = Mode.Inside;
                    _sync?.SetEmotion(SlimeEmotion.Excited, 2f);
                    if (_plan.Mode != TravelMode.Resting) _plan.Rest(1f);
                    return true;
                case ProspectorAction.TeleportToGoal:
                    if (goal.HasValue)
                    {
                        LogWhere("stuck, jumping to the end of the leg");
                        Teleport(round.elevatorTransform.InverseTransformPoint(goal.Value), true);
                        _pLegSince = Time.time;
                    }
                    return true;
                case ProspectorAction.Done:
                    if (DebugOn) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Prospector Slime: no untouched scrap left. Dancing, then going back to the ship.");
                    Celebrate(DanceReason.ProspectorDone);
                    _pRoom = -1;
                    _pLeaving = true;
                    _pLegSince = Time.time;
                    _mode = Mode.Inside;
                    _plan.Rest(SlimeDance.Seconds + 0.5f);
                    return true;
                case ProspectorAction.GoToExit:
                    _mode = Mode.Inside;
                    if (_plan.Mode == TravelMode.Resting && inDoor.HasValue) _plan.SetGoal((inDoor.Value.x, inDoor.Value.z), false);
                    return true;
                case ProspectorAction.Exit:
                    if (DebugOn) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Prospector Slime is done for today and leaves the facility.");
                    AbilityUsedToday = true;
                    if (TripDoorTarget() is DoorTarget exitDoor) NoteLeftDoor(exitDoor.Label);
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.Returning;
                    _plan.Rest(1f);
                    GrownSlimeStore.Save();
                    return true;
                case ProspectorAction.HoldBack:
                    return HoldTrip(round, turnBack, InFacility ? goal : outDoor);
                case ProspectorAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case ProspectorAction.TeleportHome:
                    TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }

        // ---- Rescue (host) ----

        internal static bool NavLength(Vector3 from, Vector3 to, out float length)
        {
            length = 0f;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 4f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return true;
        }

        private float NearestMonsterTo(Vector3 point, out string? name)
        {
            name = null;
            float best = float.PositiveInfinity;
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return best;
            var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
            foreach (var e in list)
            {
                if (!IsThreat(e, sets)) continue;
                float d = Vector3.Distance(e.transform.position, point);
                if (d < best) { best = d; name = e!.enemyType != null ? e.enemyType.enemyName : "monster"; }
            }
            return best;
        }

        /// <summary>Fills the candidate list from the players Hung to Dry says are wrapped.</summary>
        private bool CanLaunchOut(StartOfRound round) => LaunchEnabled && _sync != null && LeaveShipWhy(round) == null;

        private void BuildRescueCandidates(StartOfRound round, bool company, bool aboard, Vector3? outDoor, Vector3? inDoor, bool goesInside, float turnBack)
        {
            _rList.Clear();
            _rIndex.Clear();
            if (!HungToDryApi.TryGetWrapped(_rPlayers)) return;
            var pos = transform.position;
            foreach (var p in _rPlayers)
            {
                if (p == null || p.isPlayerDead) continue; // a wrapped player has a stand-in body, so deadBody is not tested
                int index = Array.IndexOf(round.allPlayerScripts, p);
                if (index < 0) continue;
                var cocoon = HungToDryApi.CocoonPosition(p) ?? p.transform.position;
                var c = new RescueCandidate
                {
                    Id = (ulong)index,
                    Hung = HungToDryApi.IsHung(p),
                    OnGround = HungToDryApi.IsOnGround(p),
                    Buried = HungToDryApi.IsBuried(p),
                    Dormant = HungToDryApi.IsDormant(p),
                    SpiderDistance = NearestMonsterTo(cocoon, out var guard),
                    Guard = guard,
                    Straight = Flat(pos, cocoon),
                };
                bool tooBig = IsTooBig;
                if (p.isInsideFactory)
                {
                    if (tooBig) { c.RouteOk = false; c.RouteWhy = RescueRouteWhy.TooBigInside; }
                    else if (!goesInside || company || !outDoor.HasValue || !inDoor.HasValue) { c.RouteOk = false; c.RouteWhy = RescueRouteWhy.NoFacilityTrip; }
                    else if (InFacility) { c.Distance = c.Straight; c.RouteOk = true; c.RouteWhy = RescueRouteWhy.InFacility; }
                    else
                    {
                        c.Distance = Flat(pos, outDoor.Value) + Flat(inDoor.Value, cocoon);
                        bool walk = !aboard || ShipWalkMap.CanLeave(pos);
                        c.RouteOk = walk || CanLaunchOut(round);
                        c.RouteWhy = walk ? RescueRouteWhy.Walk : c.RouteOk ? RescueRouteWhy.Launch : RescueRouteWhy.NoWalkNoLaunch;
                    }
                }
                else if (InFacility) { c.RouteOk = false; c.RouteWhy = RescueRouteWhy.InFacility; }
                else if (aboard && !tooBig)
                {
                    c.Distance = c.Straight;
                    bool walk = ShipWalkMap.CanLeave(pos);
                    c.RouteOk = walk || CanLaunchOut(round);
                    c.RouteWhy = walk ? RescueRouteWhy.Walk : c.RouteOk ? RescueRouteWhy.Launch : RescueRouteWhy.NoWalkNoLaunch;
                }
                else
                {
                    // On the ground, or a too-big slime on the deck. With no nav path the straight line counts, and the stuck jump covers a bad path.
                    if (NavLength(pos, cocoon, out float len)) { c.Distance = len; c.RouteWhy = RescueRouteWhy.Nav; }
                    else { c.Distance = c.Straight; c.RouteWhy = RescueRouteWhy.StraightNoNav; }
                    c.RouteOk = true;
                }
                if (!p.isInsideFactory) c.JumpReach = JumpReach;
                _rList.Add(c);
                _rIndex.Add(index);
            }
        }

        private float _rStuckLogAt;
        private float _rTriedAt = -100f;

        /// <summary>Host only. Logs why this slime does or does not go, once per change, and shows it tried when it cannot reach a player.</summary>
        private void ReportRescue(StartOfRound round, int pick, float range, float turnBack)
        {
            if (_rList.Count == 0) { RescueWatch.Note(this, false, "sees no wrapped player it can use"); return; }
            var sb = new System.Text.StringBuilder();
            var key = new System.Text.StringBuilder();
            bool goes = false;
            int tried = -1;
            for (int i = 0; i < _rList.Count; i++)
            {
                var c = _rList[i];
                var skip = RescueRules.Explain(c, range, turnBack);
                if (skip == RescueSkip.Goes && i != pick) skip = RescueSkip.NotNearest;
                if (skip == RescueSkip.Goes) goes = true;
                if (tried < 0 && RescueRules.ShowsTried(skip)) tried = i;
                string who = round.allPlayerScripts[_rIndex[i]].playerUsername;
                string text = RescueRules.Describe(skip, c, range, turnBack, IsTooBig);
                key.Append(_rIndex[i]).Append(skip).Append(c.RouteWhy).Append((int)(c.Straight / 5f)).Append((int)(c.Distance / 5f)).Append(';');
                sb.Append(who).Append(' ').Append(text).Append("; ");
            }
            RescueWatch.Note(this, goes, sb.ToString());
            if (RescueWatch.Changed(this, key.ToString()))
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime ({(IsTooBig ? "too big" : "grown")}) {sb}");
            // Shows it tried: looks at the cocoon with a sad face, now and then, while idle.
            if (!goes && tried >= 0 && !_rActive && Time.time - _rTriedAt >= 10f && _sync != null)
            {
                var p = round.allPlayerScripts[_rIndex[tried]];
                var at = HungToDryApi.CocoonPosition(p) ?? p.transform.position;
                _rTriedAt = Time.time;
                _sync.HostCasinoFace(at, 3f);
                _sync.SetEmotion(SlimeEmotion.Sad, 3f);
            }
        }

        private void ClearRescue()
        {
            _rTarget = -1;
            _rGoal = null;
            _rBesideSince = -1f;
            if (_rActive && (_mode == Mode.Out || _mode == Mode.ToDoor)) { _mode = Mode.Idle; _toDoorSince = -1f; _plan.Rest(1f); }
            _rActive = false;
        }

        /// <summary>Host only. Returns true when the rescue rules took over this tick.</summary>
        private bool RunRescue(StartOfRound round, float monster, float turnBack)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            bool goesInside = cfg.RescueGoesInside.Value;
            RefreshDoors(round, goesInside && cfg.SlimesWander.Value && !company);
            var outDoor = TripOutDoor();
            var inDoor = TripInDoor();
            bool aboard = !IsTooBig && IsAboard(round); // a too-big slime walks off the deck, as it does for other jobs

            // Pick every second, but not while the slime stands beside its player.
            if (Time.time >= _rNextPick && _rBesideSince < 0f)
            {
                _rNextPick = Time.time + 1f;
                BuildRescueCandidates(round, company, aboard, outDoor, inDoor, goesInside, turnBack);
                float range = RescueRules.RangeFor(IsTooBig, cfg.RescueRangeMeters.Value, cfg.RescueRangeMetersTooBig.Value);
                int pick = RescueRules.PickTarget(_rList, range, turnBack);
                int want = pick >= 0 ? _rIndex[pick] : -1;
                if (want != _rTarget)
                {
                    _rTarget = want;
                    _rLegSince = Time.time;
                }
                ReportRescue(round, pick, range, turnBack);
            }
            PlayerControllerB? target = _rTarget >= 0 && _rTarget < round.allPlayerScripts.Length ? round.allPlayerScripts[_rTarget] : null;
            if (target != null && (target.isPlayerDead || !HungToDryApi.IsWrapped(target) || HungToDryApi.IsDormant(target))) { target = null; ClearRescue(); }
            if (target == null && _rTarget >= 0) ClearRescue();
            if (target != null)
            {
                _rGoal = HungToDryApi.CocoonPosition(target) ?? target.transform.position;
                _rInsideTarget = target.isInsideFactory;
            }
            else _rGoal = null;

            if (target == null && InFacility && Time.time < _rHoldUntil) return true; // let the dance finish before it goes home
            var goal = _rGoal;
            string reason = HelperJump.Reason("rescue", target != null ? target.playerUsername : "player");
            float toDoor = outDoor.HasValue ? Flat(transform.position, outDoor.Value) : 0f;
            var action = RescueRoute.Decide(new RescueInput
            {
                HasTarget = target != null,
                TargetInside = _rInsideTarget,
                Aboard = aboard,
                CanLaunch = CanLaunchOut(round),
                BodyRadius = TargetRadius,
                DistanceToGoal = goal.HasValue ? Flat(transform.position, goal.Value) : 0f,
                SecondsInLeg = Time.time - _rLegSince,
                PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                SecondsBeside = _rBesideSince >= 0f ? Time.time - _rBesideSince : 0f,
                RescueSeconds = cfg.RescueSeconds.Value,
                Trip = new LanternInput
                {
                    GoesInside = goesInside,
                    SlimesWander = cfg.SlimesWander.Value,
                    OnCompanyMoon = company,
                    ShipLanded = round.shipHasLanded,
                    DoorOpen = !round.hangarDoorsClosed,
                    RecallActive = ShipRecall.Active,
                    PlayerNearby = PlayerNearby(LanternTrip.WatchDistance),
                    InFacility = InFacility,
                    DoorsFound = outDoor.HasValue && inDoor.HasValue,
                    CooldownActive = Time.time < _cooldownUntil,
                    DistanceToDoor = toDoor,
                    AboardWithRoute = aboard && ShipWalkMap.CanLeave(transform.position),
                    NoProgressSeconds = Time.time - _moveAt,
                    SecondsGoingToDoor = _toDoorSince >= 0f ? Time.time - _toDoorSince : 0f,
                    NearestMonsterDistance = monster,
                    Aboard = aboard,
                    GaveUp = _holdGaveUp,
                    TurnBackDistance = turnBack,
                },
            });
            if (action != RescueAction.Wait && action != RescueAction.Free) _rBesideSince = -1f;
            if (action != RescueAction.None) _rActive = true;
            if (target != null && goal.HasValue && !_rInsideTarget && !InFacility
                && (action == RescueAction.GoToDoor || action == RescueAction.GoToTarget || action == RescueAction.TeleportToGoal)
                && TrySuperJump(round, goal.Value, reason, candidates: BesideAim(goal.Value)))
            {
                // The headline case: land beside the cocoon. The walk then ends at once and the cut-down runs as before.
                _mode = Mode.Out;
                _rLegSince = Time.time;
                _toDoorSince = -1f;
                return true;
            }
            switch (action)
            {
                case RescueAction.None:
                    if (_rActive) ClearRescue();
                    return false;
                case RescueAction.GoToDoor:
                    if (GaveUpLanding && _mode != Mode.ToDoor) return false;
                    if (_mode != Mode.ToDoor)
                    {
                        LogWhere("going to the main entrance to rescue");
                        _mode = Mode.ToDoor;
                        _toDoorSince = Time.time;
                        _movePos = transform.position;
                        _moveAt = Time.time;
                        if (outDoor.HasValue) SetGoal3(outDoor.Value, false);
                    }
                    return true;
                case RescueAction.TeleportToDoor:
                    if (outDoor.HasValue && TryDoorJump(round, TripDoorTarget()!.Value, true))
                    {
                        _doorFallback = true;
                        _toDoorSince = Time.time;
                        _mode = Mode.ToDoor;
                        return true;
                    }
                    LogWhere(IsAboard(round) ? "cannot leave the ship, jumping to the entrance" : "cannot reach the entrance on foot, jumping to it");
                    _doorFallback = true;
                    _toDoorSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(outDoor!.Value), false);
                    _mode = Mode.ToDoor;
                    return true;
                case RescueAction.Enter:
                    if (TripDoorTarget() is DoorTarget gate)
                    {
                        if (!DoorMayEnter(gate.Key)) { _plan.Rest(0.4f); return true; }
                        NoteDoorEntered(gate.Key);
                    }
                    LogWhere("entering the facility to rescue");
                    NoteDoorReached();
                    _toDoorSince = -1f;
                    _rLegSince = Time.time;
                    Teleport(round.elevatorTransform.InverseTransformPoint(inDoor!.Value), true);
                    return true;
                case RescueAction.GoToTarget:
                    {
                        var want = InFacility ? Mode.Inside : Mode.Out;
                        if (_mode != want) { _mode = want; _plan.Rest(1f); }
                        else if (goal.HasValue && GoFast(round, goal.Value, reason) is string stuck)
                        {
                            if (Time.time >= _rStuckLogAt) { _rStuckLogAt = Time.time + 10f; GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime cannot set off: {stuck}."); }
                        }
                    }
                    return true;
                case RescueAction.LaunchOut:
                    if (goal.HasValue && GoFast(round, goal.Value, reason) is string noLaunch)
                    {
                        if (Time.time >= _rStuckLogAt) { _rStuckLogAt = Time.time + 10f; GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime cannot leave the ship: {noLaunch}."); }
                        return false;
                    }
                    return true;
                case RescueAction.Wait:
                    _mode = InFacility ? Mode.Inside : Mode.Out;
                    if (_rBesideSince < 0f) _rBesideSince = Time.time;
                    _sync?.SetEmotion(SlimeEmotion.Excited, 2f);
                    if (_plan.Mode != TravelMode.Resting) _plan.Rest(1f);
                    return true;
                case RescueAction.Free:
                    {
                        bool still = target != null && HungToDryApi.IsWrapped(target);
                        bool sent = still && HungToDryApi.CutDown(target!);
                        if (DebugOn)
                            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Rescue Slime cut down {(target != null ? target.playerUsername : "nobody")} after {cfg.RescueSeconds.Value:0} s, {(_rInsideTarget ? "inside" : "outside")}: {(sent ? "sent" : "already free or refused")}.");
                        if (sent) Celebrate(DanceReason.Rescued);
                        _rHoldUntil = Time.time + SlimeDance.Seconds + 0.5f;
                        _rNextPick = Time.time + 2f;
                        _rTarget = -1;
                        _rGoal = null;
                        _rBesideSince = -1f;
                        _plan.Rest(SlimeDance.Seconds + 0.5f);
                    }
                    return true;
                case RescueAction.TeleportToGoal:
                    if (goal.HasValue)
                    {
                        LogWhere("stuck, jumping to the player");
                        Teleport(round.elevatorTransform.InverseTransformPoint(goal.Value), InFacility);
                        _rLegSince = Time.time;
                    }
                    return true;
                case RescueAction.HoldBack:
                    return HoldTrip(round, turnBack, _rInsideTarget && !InFacility ? outDoor : goal);
                case RescueAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case RescueAction.TeleportHome:
                    ClearRescue();
                    TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }

        // ---- Wander (host) ----

        private HangarShipDoor? Door => _door != null ? _door : (_door = FindObjectOfType<HangarShipDoor>());

        private static bool InShip(StartOfRound round, Vector3 p) =>
            round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(p);

        /// <summary>Aboard when in the room bounds, or when the floor under it is part of the ship (wider or two-storey ships).</summary>
        private bool IsAboard(StartOfRound round)
        {
            if (IsTooBig) return AtDeck(round); // a too-big slime is never inside the room
            // In the doorway the exit plane decides, so a slime on the threshold is not flipped back by the room box.
            var exit = ShipExit.Get(round);
            if (exit != null && round.elevatorTransform != null)
            {
                var l = round.elevatorTransform.InverseTransformPoint(transform.position);
                float dx = l.x - exit.Threshold.x, dz = l.z - exit.Threshold.z;
                float along = dx * exit.Normal.x + dz * exit.Normal.z;
                float across = Mathf.Abs(-dx * exit.Normal.z + dz * exit.Normal.x);
                if (Mathf.Abs(along) <= 2f && across <= exit.Width * 0.5f && Mathf.Abs(l.y - exit.Floor) < 2.5f) return along < 0f;
            }
            bool inBounds = InShip(round, transform.position);
            bool floorIsShip = false;
            if (!inBounds && round.elevatorTransform != null)
            {
                var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.5f, Vector3.down, 2f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(transform) || h.distance >= best) continue;
                    best = h.distance;
                    floorIsShip = h.collider.transform.IsChildOf(round.elevatorTransform);
                }
            }
            return ShipPresence.IsAboard(inBounds, floorIsShip);
        }

        private float _showUntil;

        /// <summary>Host only. No new hops for this long, so the slime dances in place. Fleeing still works.</summary>
        internal void BeginSpitShow(float seconds) { EmitNoise(SlimeNoise.Spit); _showUntil = Math.Max(_showUntil, Celebration.Until(Time.time, seconds)); }

        /// <summary>True while the slime is on a trip that an emote must not stop. A future hauling kind adds its state here.</summary>
        internal bool OnTrip => Errand != null || (Porter != null && Porter.Active) || IsAway || InFacility || _mode == Mode.ToDoor || _mode == Mode.Inside
            || (Kind == SlimeType.Scout && _leg != ScoutLeg.None)
            || (Kind == SlimeType.Prospector && (_pRoom >= 0 || _pLeaving))
            || _medicPlayer != null || (Kind == SlimeType.Rescue && _rTarget >= 0);

        private bool CanHopNow()
        {
            var round = StartOfRound.Instance;
            if (_sync != null && _sync.EmoteDancing.Value) return false;
            if (Time.time < _showUntil && _sync != null
                && _sync.Emotion.Value != (int)SlimeEmotion.Scared && _sync.Emotion.Value != (int)SlimeEmotion.Hurt)
                return false;
            return !Captured && round != null && transform.parent == round.elevatorTransform;
        }

        private void ApplyHopLocal(Vector3 local)
        {
            transform.localPosition = local;
            serverPosition = transform.position;
        }

        /// <summary>The point just inside the ship door, on the nav mesh when it can be found.</summary>
        private Vector3 InsideDoorPoint(StartOfRound round)
        {
            Vector3 p = ShipExit.Get(round) != null ? ShipExit.InsideWorld(round) : transform.position;
            return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }

        // ---- Room for the body (host) ----

        private float BodyRadius => _hopper != null ? _hopper.Radius : SlimeBody.BaseRadius;

        /// <summary>The radius this slime will have at its current stage, once it has finished growing.</summary>
        private float TargetRadius
        {
            get
            {
                return Mathf.Max(BodyRadius, SizeConfig.WorldRadius(SizeStage.Value, _sync != null ? _sync.PersonalSize : 1f));
            }
        }

        private float TargetProbe => SlimeBody.ProbeHeight(TargetRadius / SlimeBody.BaseRadius);

        /// <summary>This slime may be moved by a rescue, a separation or the doorway check.</summary>
        private bool Movable(StartOfRound round) =>
            IsServer && !isEnemyDead && !Captured && !IsAway && !InFacility && !IsTooBig && _hopper != null
            && round.elevatorTransform != null && transform.parent == round.elevatorTransform && IsAboard(round);

        private void LogBlocked(StartOfRound round, HopRefusal why)
        {
            if (!GoodForBusinessPlugin.ModConfig.DebugLogging.Value || !_stuck.LogDue(Time.time)) return;
            var local = round.elevatorTransform != null ? round.elevatorTransform.InverseTransformPoint(transform.position) : transform.position;
            string blocker = _hopper != null && _hopper.LastBlocker.Length > 0 ? $", blocker {_hopper.LastBlocker}" : "";
            if (why == HopRefusal.PathBlocked && _lastNarrow > 0f)
                blocker += $", opening {_lastNarrow:0.00} m (needs {GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value * 2f * (_hopper != null ? _hopper.Radius : 0f):0.00} m)";
            GoodForBusinessPlugin.Log.LogInfo(
                $"[GoodForBusiness] Slime cannot hop: ship-local {local}, size stage {SizeStage.Value}, mode {_mode}, refused by {(why == HopRefusal.None ? "no hop allowed now" : why.ToString())}{blocker}. {_hopInfo}.");
        }

        /// <summary>Host only. Moves the slime to a world point: a short scripted arc when near, else a jump.</summary>
        private bool MoveTo(Vector3 world, string reason, string logSuffix = "")
        {
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return false;
            var ship = round.elevatorTransform;
            var from = ship.InverseTransformPoint(transform.position);
            var to = ship.InverseTransformPoint(world);
            if ((to - from).magnitude < UnstickSteps.MinMove) return false; // never report or play a move that goes nowhere
            if (ShipDoorGate.Blocks(round, transform.position, world, DoorCross.Nudge)) return false; // a nudge never crosses a shut door
            NoteMove(transform.position, world, DoorCross.Nudge);
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime moved ({reason}): ship-local {from} -> {to}{logSuffix}.");
            _nextOpeningCheck = 0f;
            _stuck.Reset();
            _noFloor.Reset();
            if (GoodForBusinessPlugin.ModConfig.JumpBetweenFloors.Value && _hopper != null && !_hopper.IsHopping && FloorJump.OtherFloor(transform.position.y, world.y))
                JumpClientRpc(from, to, FloorJump.Peak(transform.position.y, world.y), FloorJump.Duration(Flat(transform.position, world), world.y - transform.position.y));
            else if (_hopper != null && !_hopper.IsHopping && (world - transform.position).magnitude <= 3f)
                SqueezeClientRpc(from, to, false, false);
            else
                Teleport(to, false);
            return true;
        }

        private bool _noSpotLogged;
        private int _offMapChecks;

        /// <summary>
        /// Host only. Moves the slime to a clear spot near "near" that differs from where it stands. Steps: a spot within 6 m,
        /// within 12 m, a safe floor point of the walk map, the inside of the door. Returns true when it moved.
        /// </summary>
        private bool RescueNear(Vector3 near, string reason, bool keepFromDoor, SpotClaims? claims = null)
        {
            float r = TargetRadius;
            float minMove = UnstickSteps.MinMoveFor(r);
            float fromDoor = keepFromDoor ? ShipClearance.DoorKeepOut + r : 0f;
            var round = StartOfRound.Instance;
            Vector3 spot = default;
            var used = UnstickSteps.Run((step, search) =>
            {
                switch (step)
                {
                    case UnstickStep.Near:
                    case UnstickStep.Wide:
                        return ShipClearance.FindClearSpot(near, r, TargetProbe, transform, claims, fromDoor, out spot, minMove, search);
                    case UnstickStep.SafePoint:
                        return ShipWalkMap.Ready && ShipWalkMap.SafePoint(near, r, minMove,
                            p => ShipClearance.IsBodyClear(p, p.y, r, TargetProbe, transform, out _) && (fromDoor <= 0f || !ShipClearance.DoorZone(p, r))
                                && !ShipDoorGate.IsOuterSpot(p) && !ShipDoorGate.Blocks(round, near, p, DoorCross.Nudge, false), out spot);
                    default:
                        if (!ShipWalkMap.Ready || round == null) return false;
                        spot = ShipWalkMap.InsideDoor(round);
                        return Flat(spot, transform.position) >= minMove || Mathf.Abs(spot.y - transform.position.y) >= minMove;
                }
            });
            if (used == null || !MoveTo(spot, reason))
            {
                if (!_noSpotLogged && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime could not be moved ({reason}): no spot found near {near}. It tries again after its next hop.");
                _noSpotLogged = true;
                return false;
            }
            claims?.Claim(spot.x, spot.z, r);
            return true;
        }

        /// <summary>Host, from the AI interval. Rescues a slime inside something solid, stuck, or inside another slime.</summary>
        private bool CheckRoom(StartOfRound round)
        {
            if (Time.time < _nextRoomCheck) return false;
            _nextRoomCheck = Time.time + 1f;
            if (!Movable(round) || _mode == Mode.Out || _mode == Mode.ToDoor || _mode == Mode.ToDeck || _hopper!.IsHopping || Time.time < _squeezeUntil) return false;
            var pos = transform.position;
            string? reason = null;
            float r = TargetRadius;
            if (ShipWalkMap.Ready && IsAboard(round) && !ShipWalkMap.OnFloor(pos, out _))
            {
                // On a rail, a ledge or the roof. Two checks in a row (about 2 s), then back to the nearest real floor.
                if (++_offMapChecks >= 2)
                {
                    _offMapChecks = 0;
                    if (ShipWalkMap.ReturnPoint(pos, r, out var back) && MoveTo(back, "off the walk map")) return true;
                }
            }
            else _offMapChecks = 0;
            if (!ShipClearance.IsBodyClear(pos, pos.y, r * 0.85f, TargetProbe, transform, out var hit))
                reason = $"overlaps {(hit != null ? hit.name + " (layer " + LayerMask.LayerToName(hit.gameObject.layer) + ")" : "something")}";
            else if (_stuck.RescueDue(Time.time))
                reason = $"no hop for {StuckWatch.RescueSeconds:0} s, last refusal {_stuck.LastRefusal}";
            else if (OverlapsOtherSlime(pos, r))
                reason = "overlaps another slime";
            return reason != null && RescueNear(pos, reason, true);
        }

        private bool OverlapsOtherSlime(Vector3 pos, float r)
        {
            foreach (var other in GooSpawner.Live.ToArray())
            {
                if (other == null || other == this || other.isEnemyDead || other.IsAway || other.InFacility || other.IsTooBig || other.Captured) continue;
                if (other._hopper != null && other._hopper.IsHopping) continue;
                var d = other.transform.position - pos;
                d.y = 0f;
                if (Separation.ShouldYield(NetworkObjectId, other.NetworkObjectId, d.magnitude, r, other.BodyRadius)) return true;
            }
            return false;
        }

        /// <summary>
        /// Host only. When the ship door is closed or the ship is leaving, a slime in or near the door frame moves well inside.
        /// With force, it runs whatever the door state (the recall start).
        /// </summary>
        internal void ClearDoorway(StartOfRound round, bool force, SpotClaims? claims = null)
        {
            if (!force)
            {
                if (!round.hangarDoorsClosed && !round.shipIsLeaving) return;
                if (Time.time < _nextDoorwayCheck) return;
                _nextDoorwayCheck = Time.time + 0.5f;
            }
            if (!Movable(round) || _hopper!.IsHopping) return;
            if (!ShipClearance.DoorZone(transform.position, BodyRadius)) return;
            RescueNear(transform.position, "cleared the doorway", true, claims);
        }

        /// <summary>Config name sets a threat check reads. Parse once per lookup.</summary>
        private readonly struct ThreatSets
        {
            public readonly ISet<string> Ignored, IgnoredTooBig, Harmless, KeepClear;
            public ThreatSets(Configuration.PluginConfig cfg)
            {
                Ignored = SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value);
                IgnoredTooBig = SlimeCombat.ParseNames(cfg.MonstersThatIgnoreTooBigSlimes.Value);
                Harmless = SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value);
                KeepClear = SlimeCombat.ParseNames(cfg.MonstersToAlwaysKeepClearOf.Value);
            }
        }

        /// <summary>
        /// True when the monster can hurt this slime, so it may make the slime turn back or flee. A dead monster, a slime,
        /// a harmless creature and a monster that ignores this slime are not threats. The Stegosaurus always is.
        /// </summary>
        private bool IsThreat(EnemyAI? e, in ThreatSets sets)
        {
            if (e == null || e == this || e.isEnemyDead || e is BusinessGooAI) return false;
            var name = e.enemyType != null ? e.enemyType.enemyName : null;
            if (!SlimeCombat.Threatens(name, Kind, IsTooBig, sets.Ignored, sets.IgnoredTooBig, sets.Harmless)) return false;
            // A too-big Distraction Slime does not flee from a monster it draws: that monster cannot hurt it.
            return !(IsTooBig && Kind == SlimeType.Distraction && DrawsMonster(e));
        }

        /// <summary>True when this slime goes around the monster whether or not it is targeted (MonstersToAlwaysKeepClearOf).</summary>
        private bool IsKeepClear(EnemyAI? e, in ThreatSets sets)
        {
            if (e == null || e == this || e.isEnemyDead || e is BusinessGooAI) return false;
            var name = e.enemyType != null ? e.enemyType.enemyName : null;
            return SlimeCombat.KeepsClearOf(name, Kind, IsTooBig, sets.KeepClear, sets.Ignored, sets.IgnoredTooBig, sets.Harmless);
        }

        /// <summary>The nearest monster that this slime keeps clear of, or infinity.</summary>
        private float NearestKeepClear(out EnemyAI? who)
        {
            who = null;
            float best = float.PositiveInfinity;
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return best;
            var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
            foreach (var e in list)
            {
                if (!IsKeepClear(e, sets)) continue;
                float d = Vector3.Distance(e!.transform.position, transform.position);
                if (d < best) { best = d; who = e; }
            }
            return best;
        }

        private float NearestMonster() => NearestMonster(out _);

        private float NearestMonster(out EnemyAI? who)
        {
            who = null;
            float best = float.PositiveInfinity;
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return best;
            var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
            foreach (var e in list)
            {
                if (!IsThreat(e, sets)) continue;
                float d = Vector3.Distance(e.transform.position, transform.position);
                if (d < best) { best = d; who = e; }
            }
            return best;
        }

        /// <summary>Runs from Update, so it still works while the ship animation freezes the slime.</summary>
        private void RecallTick()
        {
            if (!ShipRecall.Active || isEnemyDead) return;
            var round = StartOfRound.Instance;
            if (round == null) return;
            if (InFacility) { TeleportToShipIfOutside("in facility"); return; } // no walk window from inside
            if (ShipRecall.Walking || IsAboard(round)) return;
            if (_takeOffFlight && SlimeLaunch.IsLaunching(_sync)) return; // ShipRecall.Finish handles a flight that is still running
            TeleportToShipIfOutside("walk window over");
        }

        /// <summary>Host only. Puts the slime at the ship doorway when it is not aboard.</summary>
        public void TeleportToShipIfOutside(string reason = "still outside")
        {
            var round = StartOfRound.Instance;
            if (!IsServer || isEnemyDead || Captured || round == null || round.elevatorTransform == null) return;
            if (Scav != null && Scav.Active) Scav.OnRecall(round);
            Casino?.OnRecall(round);
            if (IsFloating) return; // already flying to, or floating at, its spot outside the ship
            if (IsAboard(round)) return;
            if (ShipRecall.Active && _recallGen == ShipRecall.Generation) return; // moved once in this recall
            if (IsTooBig)
            {
                // The one place where a slime is teleported aboard. A too-big slime never goes in or to the deck while the chain is on.
                var decision = TakeOffTeleport.Decide(true, InFacility, ShipChainHost.Holds(this), OnShell, ShipChainHost.Enabled, ShipRecall.Active || ShipChainHost.Busy);
                if (decision == TakeOffTeleportDecision.HandToChain)
                {
                    if (ShipChainHost.Adopt(round, this)) { ShipChainHost.LogRefusal(this, "handed to the chain"); return; }
                    ShipChainHost.LogRefusal(this, "chain cannot take it now");
                    return;
                }
                if (decision == TakeOffTeleportDecision.Skip) { ShipChainHost.LogRefusal(this, "held by the chain or in orbit"); return; }
            }
            LogWhere($"teleport ({reason}; too big {IsTooBig}, stage {SizeStage.Value}, radius {OrbitRadius:0.0} m, chain {ChainState.Value})");
            var home = HomePoint(round);
            if (!IsTooBig)
            {
                float r = TargetRadius;
                if (ShipClearance.FindClearSpot(home, r, TargetProbe, transform, ShipRecall.Active ? ShipRecall.Claims : null, ShipClearance.DoorKeepOut + r, out var spot))
                    home = spot;
            }
            if (ShipRecall.Active) _recallGen = ShipRecall.Generation;
            _launchAnchor = null;
            _takeOffFlight = false;
            Teleport(round.elevatorTransform.InverseTransformPoint(home), false);
            _gh = new GrownHomeState();
        }

        [ClientRpc]
        private void PlaceClientRpc(Vector3 elevatorLocal, bool inside)
        {
            SlimeLaunch.Cancel(_sync);
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            transform.localPosition = elevatorLocal;
            serverPosition = transform.position;
            InFacility = inside;
            SetEnemyOutside(!inside);
            _mode = inside ? Mode.Inside : Mode.Idle;
            _hold = default;
            if (!inside) { _leg = ScoutLeg.None; _pRoom = -1; _pLeaving = false; }
            if (IsServer) _plan.Rest(1f);
            LogWhere("teleported");
        }

        // ---- The deck (host decides, every peer plays) ----

        private Vector3 DeckWorld(StartOfRound round) => ShipDeck.World(round, InsideDoorPoint(round).y);

        private bool _everTooBig;

        private bool AtDeck(StartOfRound round)
        {
            var d = transform.position - DeckWorld(round);
            var flat = new Vector3(d.x, 0f, d.z);
            return flat.magnitude <= ShipDeck.Radius && Mathf.Abs(d.y) < 3f;
        }

        /// <summary>Where this slime goes when it returns to the ship: the deck when too big, else just inside the door.</summary>
        private Vector3 HomePoint(StartOfRound round)
        {
            if (IsTooBig) return TooBigHome(round);
            var home = InsideDoorPoint(round);
            return KeepRoomHome(round, home);
        }

        /// <summary>Host only. Squeezes a too-big slime out through the door, or hops a shrunk slime back in. Returns true when it started one.</summary>
        private bool TryDeckMove(StartOfRound round)
        {
            if (_hopper == null || _hopper.IsHopping || Time.time < _squeezeUntil || _mode == Mode.Out || InFacility || IsAway || ShipChainHost.Holds(this)) return false;
            var bounds = round.shipInnerRoomBounds;
            if (IsTooBig)
            {
                if (_mode == Mode.ToDeck) return true; // on its way to the door: nothing else runs
                if (!NeedsDoorSqueeze(round)) return false;
                if (GoodForBusinessPlugin.ModConfig.TooBigEjection.Value)
                {
                    // Swell, then be shot out of the door from where it stands. No walk to the door. One shot per gap.
                    if (!ShotMayStart(round)) return true;
                    BeginDoorShot(round);
                    return true;
                }
                // Walk to the door first. The squeeze plays when the slime is there, so every player sees it.
                _mode = Mode.ToDeck;
                _toDeckSince = Time.time;
                _plan.Rest(0.1f);
                SetGoal3(InsideDoorPoint(round), false);
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    LogWhere("too big for the ship, going to the door to squeeze out");
                return true;
            }
            if (AtDeck(round) && (bounds == null || !bounds.bounds.Contains(transform.position)))
            {
                var ship = round.elevatorTransform;
                LogWhere(_everTooBig ? "no longer too big, going back inside" : "on the deck, going back inside");
                _squeezeUntil = Time.time + 2f;
                SqueezeClientRpc(ship.InverseTransformPoint(transform.position), ship.InverseTransformPoint(InsideDoorPoint(round)), false, false);
                return true;
            }
            return false;
        }

        /// <summary>Host only. A too-big slime in the ship, not yet on the deck, that has to go out through the door.</summary>
        private bool NeedsDoorSqueeze(StartOfRound round)
        {
            if (IsFloating || ShipChainHost.Holds(this) || AtDeck(round) || _mode == Mode.Returning) return false;
            var bounds = round.shipInnerRoomBounds;
            if (bounds != null && bounds.bounds.Contains(transform.position)) return true;
            // Upstairs is outside the room bounds, but it is still on a ship floor.
            return ShipWalkMap.Ready && ShipWalkMap.OnMap(transform.position, out var kind) && kind == FloorKind.Ship
                && transform.parent == round.elevatorTransform;
        }

        private string? _squeezeLog;

        /// <summary>
        /// Host only, every frame. A slime on its way to the door starts the squeeze when it gets there, or the fade when
        /// it has not reached the door in 10 s. The log line is written only when that play has ended.
        /// </summary>
        private void ToDeckTick(StartOfRound round)
        {
            if (_squeezeLog != null && Time.time >= _squeezeUntil)
            {
                LogWhere(_squeezeLog);
                _squeezeLog = null;
                FinishDoorShot();
                if (_mode == Mode.ToDeck) { _mode = Mode.Idle; _plan.Rest(1f); }
                return;
            }
            if (_mode != Mode.ToDeck) return;
            if (isEnemyDead || Captured || IsAway || InFacility || IsFloating || ShipChainHost.Holds(this) || !IsTooBig || SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync))
            {
                _mode = Mode.Idle;
                _squeezeLog = null;
                return;
            }
            if (Time.time < _squeezeUntil || _hopper == null || _hopper.IsHopping || round.elevatorTransform == null) return;
            var ship = round.elevatorTransform;
            var inside = InsideDoorPoint(round);
            var deck = DeckWorld(round);
            bool reached = Flat(transform.position, inside) <= DoorSqueeze.ReachMeters && Mathf.Abs(transform.position.y - inside.y) <= 1.5f;
            if (reached)
            {
                var from = transform.localPosition;
                var to = ship.InverseTransformPoint(deck);
                var scale = DoorSqueeze.DrawnScale(_hopper.Radius * 2f, ShipExit.Width, DoorSqueeze.Margin, GoodForBusinessPlugin.ModConfig.SqueezeMinDrawnWidth.Value, GoodForBusinessPlugin.ModConfig.SqueezeMaxDrawnHeight.Value);
                _squeezeUntil = Time.time + DoorSqueeze.TotalSeconds + 0.1f;
                _squeezeLog = "squeezed out through the door";
                DoorSqueezeClientRpc(from, to, new Vector3(scale.lateral, scale.height, scale.depth));
            }
            else if (Time.time - _toDeckSince >= DoorSqueeze.ReachTimeoutSeconds)
            {
                _squeezeUntil = Time.time + DoorSqueeze.FadeTotalSeconds + 0.1f;
                _squeezeLog = "faded out to the door (could not reach it in 10 s)";
                DoorFadeClientRpc(transform.localPosition, ship.InverseTransformPoint(deck));
            }
        }

        /// <summary>Host only. The flat angle (ship-local) a drifting slime leaves along: out through the door from the deck, else away from the ring centre.</summary>
        internal float DriftYaw(StartOfRound round, Vector3 fromLocal, Vector3 centre)
        {
            if (!IsFloating && AtDeck(round))
            {
                var ship = round.elevatorTransform;
                var d = ship.InverseTransformPoint(DeckWorld(round)) - ship.InverseTransformPoint(InsideDoorPoint(round));
                if (d.x * d.x + d.z * d.z > 0.01f) return Mathf.Atan2(d.z, d.x);
            }
            return Mathf.Atan2(fromLocal.z - centre.z, fromLocal.x - centre.x);
        }

        [ClientRpc]
        private void DoorSqueezeClientRpc(Vector3 fromLocal, Vector3 toLocal, Vector3 squeezedScale)
        {
            SlimeLaunch.Cancel(_sync);
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            if (_hopper != null) _hopper.PlayDoorSqueeze(fromLocal, toLocal, squeezedScale);
        }

        [ClientRpc]
        private void DoorFadeClientRpc(Vector3 fromLocal, Vector3 toLocal)
        {
            SlimeLaunch.Cancel(_sync);
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            if (_hopper != null) _hopper.PlayDoorFade(fromLocal, toLocal);
        }

        [ClientRpc]
        private void SqueezeClientRpc(Vector3 fromLocal, Vector3 toLocal, bool squeeze, bool teleportFirst)
        {
            SlimeLaunch.Cancel(_sync);
            var round = StartOfRound.Instance;
            if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                transform.SetParent(round.elevatorTransform, true);
            if (teleportFirst) { transform.localPosition = fromLocal; serverPosition = transform.position; }
            _mode = Mode.Idle;
            if (IsServer) _plan.Rest(1f);
            if (_hopper != null) _hopper.PlayScripted(fromLocal, toLocal, squeeze);
        }

        private bool _trailActive;
        private float _trailRetryAt;
        private ScentTrailEffect? _trail;

        /// <summary>
        /// Host only. A too-big Scout cannot enter the facility. Once per landing it sends the route from the
        /// start (the fire exit, or the far side) to the main entrance, and every peer draws the motes.
        /// </summary>
        private void TickScoutTrail(StartOfRound round)
        {
            if (Kind != SlimeType.Scout) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool company = round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
            bool landed = round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
            bool want = IsTooBig && landed && !company && !isEnemyDead && !Captured;
            if (_trail == null) _trail = GetComponent<ScentTrailEffect>();
            if (!want)
            {
                if (_trailActive) { _trail?.HostStop(); _trailActive = false; }
                if (!landed) { _trailRetryAt = 0f; _trailMisses.Reset(); }
                return;
            }
            if (_trailActive || _trail == null || Time.time < _trailRetryAt) return;
            _trailRetryAt = Time.time + 10f;
            RefreshDoors(round, true);
            if (!_doorIn.HasValue || !_doorOut.HasValue)
            {
                TrailMissOnce("doors", TrailMiss.DoorsUnknown, "");
                return;
            }
            float radius = TrailStart.SampleRadius(BodyRadius);
            string rs = radius.ToString("0.#");
            var door = _doorIn.Value;
            if (!NavMesh.SamplePosition(door, out var b, radius, NavMesh.AllAreas))
            {
                TrailMissOnce("door", TrailMiss.NoMeshNearDoor, $"within {rs} m ({door.x:0.#}, {door.y:0.#}, {door.z:0.#})");
                return;
            }
            var starts = new List<(string label, Vector3 pos)>();
            foreach (var e in _entrances) if (e.id >= 1) starts.Add(("fire exit " + e.id, e.inside));
            var far = _startGoal ?? FarthestNodeFrom(door);
            if (far.HasValue) starts.Add(("far node", far.Value));
            var tries = new List<TrailTry>();
            var raw = new List<Vector3[]>();
            var startMesh = new List<Vector3>();
            foreach (var st in starts)
            {
                var t = new TrailTry { Label = st.label };
                Vector3[] cs = System.Array.Empty<Vector3>();
                if (!NavMesh.SamplePosition(st.pos, out var a, radius, NavMesh.AllAreas))
                    TrailMissOnce("start " + st.label, TrailMiss.NoMeshNearStart, $"{st.label} within {rs} m ({st.pos.x:0.#}, {st.pos.y:0.#}, {st.pos.z:0.#})");
                else
                {
                    t.Sampled = true;
                    var path = new NavMeshPath();
                    bool ok = NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                    cs = path.corners;
                    t.Corners = new List<(float, float, float)>();
                    foreach (var c in cs) t.Corners.Add((c.x, c.y, c.z));
                    if (ok && path.status == NavMeshPathStatus.PathComplete && cs.Length >= 2) t.Complete = true;
                    else if (ok && path.status == NavMeshPathStatus.PathPartial && cs.Length >= 2)
                    {
                        t.Partial = true;
                        var end = cs[cs.Length - 1];
                        TrailMissOnce("partial " + st.label, TrailMiss.PathPartial,
                            $"{st.label} partial, ends at ({end.x:0.#}, {end.y:0.#}, {end.z:0.#}), {Vector3.Distance(end, b.position):0} m short of the main entrance");
                    }
                    else TrailMissOnce("invalid " + st.label, TrailMiss.PathInvalid, st.label);
                }
                tries.Add(t);
                raw.Add(cs);
                startMesh.Add(a.position);
            }
            int pick = TrailStart.Pick(tries, (b.position.x, b.position.y, b.position.z), out bool partial);
            if (pick < 0) return;
            var corners = raw[pick];
            string how = "";
            if (partial)
            {
                how = " partial";
                var back = new NavMeshPath();
                var end = corners[corners.Length - 1];
                if (NavMesh.SamplePosition(end, out var endMesh, radius, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(b.position, endMesh.position, NavMesh.AllAreas, back) && back.corners.Length >= 1)
                {
                    var fwdL = new List<(float x, float y, float z)>();
                    foreach (var c in corners) fwdL.Add((c.x, c.y, c.z));
                    var backL = new List<(float x, float y, float z)>();
                    foreach (var c in back.corners) backL.Add((c.x, c.y, c.z));
                    var cfgJ = cfg;
                    if (TrailStart.Join(fwdL, backL, cfgJ.LadderJumpReachMeters.Value, cfgJ.LadderJumpMaxRiseMeters.Value, out var joined))
                    {
                        corners = joined.ConvertAll(j => new Vector3(j.x, j.y, j.z)).ToArray();
                        how = " joined";
                    }
                }
            }
            float lifetime = ScentTrail.Lifetime(cfg.TrailMoteSeconds.Value, SizeStage.Value, SizeConfig.DoorLimit);
            float spacing = cfg.TrailSpacingMeters.Value;
            var route = new List<(float x, float y, float z)>();
            foreach (var c in corners) route.Add((c.x, c.y, c.z));
            float length = ScentTrail.Length(route);
            int motes = ScentTrail.SpawnDistances(length, spacing).Count;
            _trail.HostStart(corners, _doorOut.Value, lifetime, spacing);
            _trailActive = true;
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Scent trail starts from {tries[pick].Label}{how}: route {length:0} m, {corners.Length} corners, {motes} motes, mote life {lifetime:0} s, spacing {spacing:0.#} m.");
        }

        private readonly TrailMissLog _trailMisses = new TrailMissLog();

        private void TrailMissOnce(string key, TrailMiss miss, string detail)
        {
            if (_trailMisses.ShouldLog(key)) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + TrailStart.MissLine(miss, detail));
        }

        /// <summary>Host only. Sad while floating outside the ship, excited on the way down, normal otherwise.</summary>
        internal void UpdateFace()
        {
            if (_sync == null) return;
            if (_flight != TooBigAbility.LandingFlight.None && !SlimeLaunch.IsLaunching(_sync)) _flight = TooBigAbility.LandingFlight.None; // the flight was cancelled
            var want = TooBigAbility.Face(IsTooBig, IsFloating, _flight, _flightFromFloat);
            if (want == _faceShown) return;
            if (_faceShown == TooBigAbility.TooBigFace.Sad) _sync.ClearEmotion(SlimeEmotion.Sad);
            else if (_faceShown == TooBigAbility.TooBigFace.Excited) _sync.ClearEmotion(SlimeEmotion.Excited);
            _faceShown = want;
            if (want == TooBigAbility.TooBigFace.Sad) _sync.SetEmotion(SlimeEmotion.Sad);
            else if (want == TooBigAbility.TooBigFace.Excited) _sync.SetEmotion(SlimeEmotion.Excited);
        }

        /// <summary>Host only. The landing arc starts: excited on the way down.</summary>
        internal void OnLaunchArcStart()
        {
            if (_flight != TooBigAbility.LandingFlight.Waiting) return;
            _flight = TooBigAbility.LandingFlight.Flying;
            UpdateFace();
        }

        /// <summary>Host only. The landing arc ends on the moon: happy face and a short dance, before the ship settles.</summary>
        internal void OnLaunchTouchdown()
        {
            if (_flight != TooBigAbility.LandingFlight.Waiting && _flight != TooBigAbility.LandingFlight.Flying) return;
            _flight = TooBigAbility.LandingFlight.Down;
            UpdateFace();
            Celebrate(DanceReason.LandedOnMoon, TooBigAbility.LandingCheerSeconds);
            if (DebugOn) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + TooBigAbility.HappyLandingLine(Kind.ToString()));
        }

        public override void DoAIInterval()
        {
            if (!IsServer || isEnemyDead || Captured || _holdHost) return;
            if (Kind == SlimeType.Porter && StartOfRound.Instance != null) Porter?.WatchDropship(StartOfRound.Instance);
            UpdateFace();
            if (StartOfRound.Instance != null) TickScoutTrail(StartOfRound.Instance);
            {
                var r = StartOfRound.Instance;
                if (r != null && r.elevatorTransform != null && TryDeckMove(r)) return;
                if (r != null && CheckRoom(r)) return;
                if (r != null) LeaveTick(r);
            }
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + SlimeCombat.ScanSeconds;
                try { SlimeDangers.Scan(this); }
                catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Goo danger scan problem: {e.Message}"); }
                if (isEnemyDead) return;
            }
            if (TickTurretEscape(StartOfRound.Instance)) return;
            if (_fleeUntil > 0f)
            {
                if (Time.time < _fleeUntil) return;
                _fleeUntil = 0f;
                _sync?.ClearEmotion(SlimeEmotion.Scared);
            }
            if (Errand != null)
            {
                Errand.Tick();
                if (Errand != null) return; // no wander roll while it runs, so the slime keeps to the errand
            }
            if (IsAway) return;
            var round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null) return;
            if (_hopper != null && _hopper.IsHopping) return;
            if (TickIdleDanger(round)) return;
            if (FleaComeTick()) return;

            var cfg = GoodForBusinessPlugin.ModConfig;
            int stage = SizeStage.Value;
            float factor = _sync != null ? _sync.PersonalSize : 1f;
            var rangeTable = WanderTable.ParseRange(cfg.WanderRangePerSizeStage.Value);
            var turnTable = WanderTable.ParseTurnBack(cfg.TurnBackDistancePerSizeStage.Value);
            float turnBack = SlimeWander.TurnBackDistanceFor(turnTable, stage, factor);
            float monster = NearestMonster(out var monsterWho);

            bool inShip = IsAboard(round);
            float fromRamp = 0f;
            // A launched slime measures from where it landed. Being launched is never out of range.
            bool launched = LaunchEnabled && !inShip && _launchAnchor.HasValue;
            if (launched)
            {
                var d = transform.position - _launchAnchor!.Value;
                d.y = 0f;
                fromRamp = d.magnitude;
            }
            else if (!inShip && ShipExit.TryOutsideWorld(round, out var rampPoint))
            {
                var d = transform.position - rampPoint;
                d.y = 0f;
                fromRamp = d.magnitude;
            }
            if (inShip && _mode != Mode.Out && _launchAnchor.HasValue) _launchAnchor = null; // aboard again: wander from the ramp
            bool homeNow = !IsTooBig && SkipJobsForHome(round);
            // A slime on its way to a goal goes around a monster. Idle wandering keeps the turn-back distance.
            float tripMonster = monster, tripTurn = turnBack;
            TripValues(round, homeNow, ref tripMonster, ref tripTurn);
            bool tripGoal = CurrentGoal(round, homeNow) != WanderGoal.Idle;
            // A slime on a job is afraid only of a monster that is after it. Any other monster is ignored (and gone around when it can).
            bool braveJob = cfg.BraveOnJobs.Value && OnJobNow(round, homeNow);
            if (braveJob)
            {
                var target = MonsterAttacks.TargetOf(this) ?? RecentHitter();
                bool hit = Time.time - LastMonsterHitAt < JobCourage.HitRecentSeconds;
                if (_jf.Active || JobCourage.Stance(true, true, target != null, hit) == ThreatStance.Flee)
                {
                    if (!_jf.Active) { BeginJobFlee(round, target); if (!_jf.Active) return; }
                    if (TickJobFlee(round, target, hit)) return;
                }
                // A hold at the edge of a keep-clear circle stays: the slime waits and retries instead of passing.
                bool keepHold = _tripGate.Valid && _tripGate.KeepClearHold && Time.time - _tripGate.At < 1.5f;
                if (_hold.Active && !keepHold) { ClearTripHold(false); _sync?.ClearEmotion(SlimeEmotion.Scared); }
                NoteIgnored(monsterWho, monster, turnBack);
                if (!keepHold) tripMonster = float.PositiveInfinity;
                tripGoal = true;
            }
            else if (_jf.Active) { _jf.Active = false; _sync?.ClearEmotion(SlimeEmotion.Scared); }
            TallyTrip(inShip);
            bool monsterNear = !tripGoal && monster < turnBack;
            if (monsterNear && !ShipRecall.Active) _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
            if (IsTooBig) _everTooBig = true;
            // The landed walk map is still being built (at most WalkMapWaitSeconds after touchdown): no route, launch or job starts yet.
            if (inShip && !IsTooBig && ShipWalkMap.Waiting) { _plan.Rest(0.5f); return; }
            if (inShip && DoorLaunchPending(round))
            {
                // A launch is due: no walk route and no job route starts until the slime launched or was skipped.
                if (_mode == Mode.Out || _mode == Mode.ToDoor) _mode = Mode.Idle;
                _plan.Rest(1f);
                return;
            }
            if (inShip && !(Porter != null && Porter.Active) && !(Scav != null && Scav.Active)) ResetJobCourage();
            if (inShip) { if (_hold.Active || _holdGaveUp || _tripDoorSwap) ClearTripHold(true); }
            else if (TickTripHold(round, tripTurn)) return;
            if (!IsTooBig && GrownHomeTick(round, tripMonster, tripTurn)) return;
            // A slime that grew inside runs no job on its way out, outdoors too.
            bool jobsOff = homeNow || _gh.Active;
            if (!jobsOff && (Kind == SlimeType.Porter || Kind == SlimeType.Forager) && RunPorter(round, tripMonster, tripTurn)) return;
            if (homeNow && Casino != null && Casino.Active) Casino.OnRecall(round);
            if (!jobsOff && Kind == SlimeType.Casino && RunCasino(round, tripMonster, tripTurn)) return;
            if (!jobsOff && Kind == SlimeType.Scavenger && RunScavenger(round, tripMonster, tripTurn)) return;
            if (!jobsOff && Kind == SlimeType.Distraction && RunDistraction(round)) return;
            if (!jobsOff && Kind == SlimeType.Scout && !IsTooBig && RunScout(round, tripMonster, tripTurn)) return;
            if (!jobsOff && Kind == SlimeType.Prospector && !IsTooBig && !AbilityUsedToday && RunProspector(round, tripMonster, tripTurn)) return;
            if (!jobsOff && UsesLanternTrip(Kind) && !IsTooBig && RunLantern(round, tripMonster, tripTurn, inShip)) return;
            if (Kind == SlimeType.Rescue)
            {
                RescueWatch.Tick(round);
                if (jobsOff || !HungToDryApi.Available) RescueWatch.Note(this, false, jobsOff ? "is off: it is going home or grew inside" : "is off: Hung to Dry is not usable");
            }
            if (Kind == SlimeType.Rescue && IsTooBig) RescueEater.Tick(this);
            if (!jobsOff && Kind == SlimeType.Rescue && HungToDryApi.Available && RunRescue(round, tripMonster, tripTurn)) return;
            if (Kind == SlimeType.Medic && RunMedicCall(round, jobsOff)) return;
            if (MedicMealTick()) return;
            if (IsTooBig) { RunTooBig(round, monster, turnBack); return; }

            bool rollDue = Time.time >= _nextRoll;
            bool noRoute = false;
            var doorPlan = LaunchRules.DoorSizePlan(Kind, OnCompany(round));
            if (LaunchEnabled && inShip && (doorPlan == DoorPlan.StayAboard || HeadHomeNow())) rollDue = false; // an on-ship kind keeps to the ship
            if (inShip && rollDue && Time.time >= _cooldownUntil && round.shipHasLanded && !round.hangarDoorsClosed)
            {
                // A slime that cannot walk out stays in, and looks again later. It never waits at the sill.
                noRoute = !ShipWalkMap.CanLeave(transform.position);
                if (noRoute)
                {
                    _nextRoll = Time.time + (ShipWalkMap.Building ? 1f : UnityEngine.Random.Range(20f, 40f)); // the map is still building: look again soon
                    rollDue = false;
                    if (cfg.DebugLogging.Value && !LaunchEnabled) LogWhere($"has no route out of the ship ({ShipWalkMap.NoRouteWhy})");
                }
            }
            var wanderIn = new WanderInput
            {
                Enabled = cfg.SlimesWander.Value,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                RecallSecondsLeft = ShipRecall.SecondsLeft,
                IsAboard = inShip && _mode != Mode.Out,
                DistanceFromAnchor = fromRamp,
                Range = WanderRange(round, rangeTable, stage, factor),
                NearestMonsterDistance = tripGoal ? tripMonster : monster,
                TurnBackDistance = tripGoal ? tripTurn : turnBack,
                OutsideSecondsLeft = LaunchEnabled && HeadHomeNow() ? 0f
                    : LaunchEnabled && doorPlan != DoorPlan.StayAboard ? 1e6f : _outsideUntil - Time.time,
                RollDue = rollDue,
                NoRouteOut = noRoute,
                CooldownActive = Time.time < _cooldownUntil,
                Launched = launched,
                HeadHomeTime = LaunchEnabled && HeadHomeNow(),
                Goal = CurrentGoal(round, homeNow),
            };
            var action = SlimeWander.Decide(wanderIn, out var turnReason);

            switch (action)
            {
                case WanderAction.Stay:
                    if (_mode != Mode.Idle)
                    {
                        _mode = Mode.Idle;
                        _plan.Rest(1f);
                    }
                    break;
                case WanderAction.GoOut:
                    _mode = Mode.Out;
                    _outsideUntil = Time.time + UnityEngine.Random.Range(40f, 90f);
                    _nextRoll = Time.time + UnityEngine.Random.Range(30f, 90f);
                    LogWhere("leaving the ship");
                    if (TryPickMoonSpot(out var spot)) _plan.SetGoal((spot.x, spot.z), false);
                    else { _mode = Mode.Idle; _plan.Rest(RestSeconds()); }
                    break;
                case WanderAction.KeepWandering:
                    break; // the travel plan picks the next spot when its rest ends
                case WanderAction.Return:
                    if (_mode != Mode.Returning || _plan.Mode == TravelMode.Resting)
                    {
                        if (_mode != Mode.Returning) LogTurnBack(turnReason, wanderIn, monsterWho);
                        _mode = Mode.Returning;
                        var d = HomeGoal(round);
                        _plan.SetGoal((d.x, d.z), true);
                    }
                    break;
                case WanderAction.Teleport:
                    TeleportToShipIfOutside();
                    break;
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
            if (isEnemyDead || IsFloating) return;
            if (IgnoreDistractHit(playerWhoHit)) return;
            if (IsServer) { _lastHurtAt = Time.time; EmitNoise(SlimeNoise.Hurt); }
            enemyHP -= force;
            if (IsServer)
            {
                if (enemyHP > 0) PlayHurtForAll();
                PublishHealth();
                _lastCause = playerWhoHit != null ? playerWhoHit.playerUsername
                    : _pendingCause != null ? _pendingCause
                    : _pendingAttacker != null && _pendingAttacker.enemyType != null ? _pendingAttacker.enemyType.enemyName
                    : _apiHitting ? "API" : CauseFromSource();
                if (playerWhoHit == null && _pendingAttacker != null) { NoteMonsterHit(_pendingAttacker); _hitNote = new HitNote { Name = _lastCause, Pos = _pendingAttacker.transform.position, Enemy = _pendingAttacker, At = Time.time }; }
                RecordBlast(playerWhoHit);
                _porter?.OnHit(_lastCause);
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime hit ({(_sync != null ? _sync.SlimeKind : SlimeType.Equipment)} slime, size stage {SizeStage.Value}) by {_lastCause}: {force} damage, {enemyHP} health left.");
            }
            GoodForBusinessAPI.RaiseHurt(gameObject, force);
            if (IsServer && _sync != null) _sync.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            if (enemyHP <= 0)
            {
                if (IsOwner) KillEnemyOnOwnerClient();
                return;
            }
            if (IsServer)
            {
                React(playerWhoHit);
                // The same source twice within five seconds: out of its reach or sight, monster or not.
                // A turret hit moves the slime off at once (5 damage can kill). Other sources get the second-hit rule.
                if (playerWhoHit == null && !_explosionHitting && _pendingCause == null && _lastCause.StartsWith("Turret", StringComparison.Ordinal) && Time.time - _turretHitAt < 0.5f)
                    TickTurretEscape(StartOfRound.Instance, true);
                else if (playerWhoHit == null && !_explosionHitting && _pendingCause == null && _hitNote.Known && Time.time - _hitNote.At < 0.5f
                    && _repeatHits.Note(_hitNote.Name, Time.time) && enemyHP > 0)
                    MoveOffRepeat(_hitNote.Name, _lastCause, _hitNote.Pos);
            }
        }

        /// <summary>Host only. Note whether this hit is explosive, and where the blast came from.</summary>
        private void RecordBlast(PlayerControllerB? playerWhoHit)
        {
            bool recent = Time.time - ExplosionScope.LastTime <= DeathBurst.BlastWindowSeconds
                && Vector3.Distance(ExplosionScope.LastPosition, transform.position) <= ExplosionScope.LastRange + 3f;
            string? held = playerWhoHit != null && playerWhoHit.currentlyHeldObjectServer != null && playerWhoHit.currentlyHeldObjectServer.itemProperties != null
                ? playerWhoHit.currentlyHeldObjectServer.itemProperties.itemName : null;
            _lastExplosive = DeathBurst.IsExplosiveDeath(_explosionHitting, recent, held);
            _lastBlastFrom = _explosionHitting ? _explosionFrom
                : recent ? ExplosionScope.LastPosition
                : playerWhoHit != null ? playerWhoHit.transform.position : transform.position;
        }

        private void React(PlayerControllerB? playerWhoHit)
        {
            EnemyAI? attacker = null;
            if (playerWhoHit == null) attacker = _pendingAttacker ?? (_explosionHitting ? null : NearestMonster(3f));
            var kind = _sync != null ? _sync.SlimeKind : SlimeType.Equipment;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var settings = new CombatSettings
            {
                FightBackMinStage = cfg.FightBackMinStage.Value,
                FightBackDamage = cfg.FightBackDamage.Value,
                FightBackKinds = SlimeCombat.ParseKinds(cfg.FightBackKinds.Value),
            };
            var reaction = SlimeCombat.React(SizeStage.Value, kind, attacker != null, settings);
            bool stepAway = false;
            if (attacker != null && _dTarget == null && StartOfRound.Instance is StartOfRound hr && !InFacility)
            {
                bool onJob = OnJobNow(hr, !IsTooBig && SkipJobsForHome(hr));
                stepAway = JobCourage.OnMonsterHit(GoodForBusinessPlugin.ModConfig.BraveOnJobs.Value, onJob) == JobCourage.HitAction.StepAway;
            }
            switch (reaction)
            {
                case HitReaction.FightBack:
                    if (attacker != null && Time.time >= _nextFightBack && attacker.enemyType != null && attacker.enemyType.canDie)
                    {
                        _nextFightBack = Time.time + SlimeCombat.FightBackCooldownSeconds;
                        attacker.HitEnemyOnLocalClient(settings.FightBackDamage);
                    }
                    // Any monster hit moves the slime away from it, even when it was not targeted.
                    if (attacker != null && _dTarget == null && StartOfRound.Instance is StartOfRound fr)
                    {
                        if (stepAway) StepAwayFromHit(fr, attacker);
                        else if (GoodForBusinessPlugin.ModConfig.BraveOnJobs.Value && OnJobNow(fr, !IsTooBig && SkipJobsForHome(fr))) BeginJobFlee(fr, attacker, true);
                    }
                    break;
                case HitReaction.Flee:
                    if (_dTarget != null) break; // a Distraction Slime on the job never runs to the ship
                    if (GoodForBusinessPlugin.ModConfig.BraveOnJobs.Value && StartOfRound.Instance is StartOfRound jr && OnJobNow(jr, !IsTooBig && SkipJobsForHome(jr)))
                    {
                        // A slime on a job keeps the job: the Scavenger lets go of its load, the Porter already dropped its items, then it runs and comes back.
                        Scav?.OnFlee();
                        BeginJobFlee(jr, attacker, attacker != null);
                        break;
                    }
                    if (stepAway && attacker != null && StartOfRound.Instance is StartOfRound sr) { StepAwayFromHit(sr, attacker); break; }
                    Flee(attacker != null ? attacker.transform.position : _explosionHitting ? _explosionFrom : transform.position);
                    break;
            }
        }

        private EnemyAI? NearestMonster(float range, bool includeSpared = false)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return null;
            EnemyAI? best = null;
            float bestSqr = range * range;
            var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
            foreach (var e in round.SpawnedEnemies)
            {
                if (includeSpared)
                {
                    // A hit by a monster counts even when it cannot hurt a too-big slime. A harmless creature never does.
                    if (e == null || e == this || e.isEnemyDead || e is BusinessGooAI) continue;
                    if (SlimeCombat.IsHarmless(e.enemyType != null ? e.enemyType.enemyName : null, sets.Harmless)) continue;
                }
                else if (!IsThreat(e, sets)) continue;
                float d = (e.transform.position - transform.position).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = e; }
            }
            return best;
        }

        /// <summary>Host only. Timed scared face while a listed monster is near. The scan refreshes it.</summary>
        internal void ShowScared()
        {
            _chasedAt = Time.time;
            _sync?.SetEmotion(SlimeEmotion.Scared, SlimeCombat.ScaredRefreshSeconds);
        }

        /// <summary>Host only. Run away from a point, toward the ship. Shows the scared face until it stops.</summary>
        private void Flee(Vector3 from)
        {
            Scav?.OnFlee();
            Casino?.OnFlee();
            _fleeUntil = Time.time + SlimeCombat.FleeSeconds;
            _mode = InFacility ? Mode.Inside : Mode.Idle;
            _nextRoll = Mathf.Max(_nextRoll, _fleeUntil);
            _sync?.SetEmotion(SlimeEmotion.Scared);
            var round = StartOfRound.Instance;
            if (InFacility)
            {
                // Run to the inside node that is farthest from the danger.
                var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
                if (nodes == null || nodes.Length == 0) return;
                Vector3? far = null;
                float farDist = -1f;
                for (int i = 0; i < 8; i++)
                {
                    var n = nodes[_rng.Next(nodes.Length)];
                    if (n == null || (n.transform.position - transform.position).sqrMagnitude > 20f * 20f) continue;
                    float dd = (n.transform.position - from).sqrMagnitude;
                    if (dd > farDist) { farDist = dd; far = n.transform.position; }
                }
                if (far.HasValue) _plan.SetGoal((far.Value.x, far.Value.z), false, fast: true);
                return;
            }
            if (IsTooBig)
            {
                // A roaming slime runs back to the deck.
                if (round != null && !AtDeck(round)) { var home = HomePoint(round); _plan.SetGoal((home.x, home.z), true, fast: true); }
                return;
            }
            if (round == null || round.shipInnerRoomBounds == null || !IsAboard(round)) return;
            var bounds = round.shipInnerRoomBounds.bounds;
            Vector3 best = bounds.center;
            float bestDist = -1f;
            for (int i = 0; i < 8; i++)
            {
                var around = transform.position + UnityEngine.Random.insideUnitSphere * 6f;
                if (!bounds.Contains(around)) continue;
                float d = (around - from).sqrMagnitude;
                if (d > bestDist) { bestDist = d; best = around; }
            }
            _plan.SetGoal((best.x, best.z), false, fast: true);
        }

        public override void KillEnemy(bool destroy = false)
        {
            if (isEnemyDead || IsFloating) return;
            isEnemyDead = true;
            if (!IsServer) return;
            Scav?.OnDeath();
            Casino?.OnDeath();
            Errand?.Abort("slime died");
            Porter?.End("slime died");
            var kind = _sync != null ? _sync.SlimeKind : SlimeType.Equipment;
            if (_lastCause == "unknown")
            {
                string trap = "";
                try { foreach (var f in new System.Diagnostics.StackTrace(1, false).GetFrames() ?? new System.Diagnostics.StackFrame[0]) { var n = f.GetMethod()?.DeclaringType?.Name; if (n != null && n.Contains("SpikeRoofTrap")) { trap = "spike trap"; break; } } } catch { }
                _lastCause = trap.Length > 0 ? trap : CauseFromSource();
                if (_lastCause == "unknown") _lastCause = "killed";
            }
            // Unregister first, so the slime is never saved again while it shrinks.
            GrownSlimeStore.Unregister(this);
            GooSpawner.Live.Remove(this);
            GrownSlimeStore.Save();
            _sync?.SetEmotion(SlimeEmotion.Hurt, DeathSeconds + 1f);
            bool burst = GoodForBusinessPlugin.ModConfig.DeathBurst.Value;
            float bodyScale = GetComponent<BabySlime>() is BabySlime vis ? Mathf.Max(0.1f, vis.BodyScale) : 1f;
            var away = transform.position - _lastBlastFrom;
            away.y = 0f;
            var dir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.zero;
            var plan = DeathBurst.Plan(_lastExplosive, bodyScale, 0, DeathBurst.MaxLive);
            DiedClientRpc((int)kind, burst, _lastExplosive, dir);
            StartCoroutine(FinishDeath(kind, burst ? plan.SwellSeconds : DeathSeconds, burst, _lastExplosive, bodyScale, dir));
        }

        /// <summary>Host only. After the shrink, leave a Dead Slime where the slime died, then remove the slime.</summary>
        private IEnumerator FinishDeath(SlimeType kind, float wait, bool burst, bool explosive, float bodyScale, Vector3 dir)
        {
            yield return new WaitForSeconds(wait);
            if (!NetworkObject.IsSpawned) yield break;
            int lifetime = _sync != null ? _sync.LifetimeFed : 0;
            int value = DeadSlimeRules.Value(lifetime, GoodForBusinessPlugin.ModConfig.DeadSlimeValueShare.Value);
            DeadSlimeItem? item = null;
            if (DeadSlimeRules.LeavesItem(true, value))
            {
                try { item = SpawnDeadSlime(kind, value, explosive && burst ? DeathBurst.Plan(true, bodyScale, 0, DeathBurst.MaxLive).ItemThrowMeters : 0f, dir); }
                catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not spawn the Dead Slime: {e.Message}"); }
            }
            string itemText = item != null ? $"Dead Slime worth {value}" : "no item";
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime died: {kind}, cause {_lastCause}, total fed {lifetime}, item value {value} ({itemText}). Burst: {(burst ? "on" : "off (shrink)")}, explosive {explosive}, {DeathBurst.Plan(explosive, bodyScale, 0, DeathBurst.MaxLive).Blobs} blobs, spread {DeathBurst.Plan(explosive, bodyScale, 0, DeathBurst.MaxLive).Spread:0.0} m, throw {(explosive && burst ? DeathBurst.Plan(true, bodyScale, 0, DeathBurst.MaxLive).ItemThrowMeters : 0f):0.0} m.");
            else
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] A {Growth.KindName(kind)} slime died ({itemText}).");
            DeathDoneClientRpc(item != null ? new NetworkObjectReference(item.NetworkObject) : default, item != null, (int)kind);
            if (burst) yield return new WaitForSeconds(0.3f); // let clients finish the pop first
            if (NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        private DeadSlimeItem? SpawnDeadSlime(SlimeType kind, int value, float throwMeters, Vector3 dir)
        {
            var prefab = DeadSlimeRegistration.Prefab;
            if (prefab == null) return null;
            var pos = transform.position;
            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out var hit, 4f, StartOfRound.Instance.collidersAndRoomMaskAndDefault))
                pos = hit.point + Vector3.up * 0.05f;
            bool aboard = ShipClearance.InShip(pos);
            var go = Instantiate(prefab, pos, Quaternion.identity);
            var item = go.GetComponent<DeadSlimeItem>();
            var no = go.GetComponent<NetworkObject>();
            no.Spawn();
            item.SetKind(kind);
            if (throwMeters > 0.1f && dir.sqrMagnitude > 0.01f)
            {
                var landing = ThrowLanding(pos, dir, throwMeters, aboard);
                item.ThrowClientRpc(pos, landing, aboard);
            }
            else item.PlaceClientRpc(pos, aboard);
            item.SetScrapValue(value);
            if (RoundManager.Instance != null)
                RoundManager.Instance.SyncScrapValuesClientRpc(new[] { new NetworkObjectReference(no) }, new[] { value });
            return item;
        }

        /// <summary>A landing spot a few metres from the blast: shortened by a wall, set on the ground, kept in the ship when aboard.</summary>
        private static Vector3 ThrowLanding(Vector3 start, Vector3 dir, float meters, bool aboard)
        {
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : ~0;
            var from = start + Vector3.up * 0.4f;
            float len = meters;
            if (Physics.Raycast(from, dir, out var wall, meters + 0.3f, mask, QueryTriggerInteraction.Ignore))
                len = Mathf.Max(0f, wall.distance - 0.4f);
            var spot = start + dir * len;
            if (Physics.Raycast(spot + Vector3.up * 1f, Vector3.down, out var floor, 5f, mask, QueryTriggerInteraction.Ignore))
                spot = floor.point + Vector3.up * 0.05f;
            else spot.y = start.y;
            if (aboard && !ShipClearance.InShip(spot)) spot = start;
            return spot;
        }

        [ClientRpc]
        private void DeathDoneClientRpc(NetworkObjectReference itemRef, bool hasItem, int kind)
        {
            GameObject? item = null;
            if (hasItem && itemRef.TryGet(out var no)) item = no.gameObject;
            GoodForBusinessAPI.RaiseDeathFinished(gameObject, GoodForBusinessAPI.ToApi((SlimeType)kind), item);
        }

        [ClientRpc]
        public void DiedClientRpc(int kind, bool burst, bool explosive, Vector3 blastDir)
        {
            if (HUDManager.Instance != null)
                HUDManager.Instance.DisplayTip("Slime died", Growth.DeathMessage((SlimeType)kind), true);
            GetComponent<BabySlime>()?.BeginDeath(DeathSeconds, burst, explosive, blastDir);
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
                LifetimeFed = _sync != null ? _sync.LifetimeFed : 0,
                Health = enemyHP,
                SizeStage = SizeStage.Value,
                SizeFactor = _sync != null ? _sync.PersonalSize : 1f,
                AbilityUsedToday = AbilityUsedToday,
                CookHeld = CookingPot.For(_sync)?.ToRecords(),
            };
        }
    }
}
