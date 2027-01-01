using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Napping. An idle slime that nothing needs dozes after 20 to 40 s and leaves the host loop: no hop drive, no search, no AI interval.
    /// One shared ticker (NapHost) checks it twice a second, and events wake it at once. The state is one network bool for the visuals.
    /// </summary>
    public partial class BusinessGooAI
    {
        private bool _napping;
        private NapClock? _napClock;
        private bool _napIdleMark;
        private float _napRestEnd, _napBackstopAt, _napFedAt = -100f, _napFloatCheckAt;
        private int _napVersion;
        private float _napTurnBack = 10f;
        private bool _napTooBig, _napNear;
        private SlimeType _napKind;
        private bool _napHopKeep;
        private float _napProbeAt;
        private NapSignals _napSigStart;
        private string? _napJobWhy;

        /// <summary>The goal came from the idle spot pool. It walks the map leg only and never runs a floor jump search.</summary>
        private bool _idleGoal;

        private void ReleaseIdleSpotClaim(bool keep)
        {
            if (!keep) IdleSpotHost.Release(NetworkObjectId);
        }

        internal bool IsNapping => _napping;
        internal void NoteFed() => _napFedAt = Time.time;

        /// <summary>Only these kinds read "a player within the watch distance" in their job step.</summary>
        private bool NapReadsPlayerNear => !IsTooBig && (Kind == SlimeType.Scout || Kind == SlimeType.Lantern || Kind == SlimeType.Rescue || Kind == SlimeType.Scavenger);

        private NapClock NapClockNow => _napClock ??= new NapClock(NetworkObjectId + 1UL);

        /// <summary>
        /// True when the slime is in a mode that counts as idle for napping. A launched grown slime stays in Mode.Out for as long as
        /// it is on the surface, so Out with no trip goal counts. A giant counts only when it rests near the ship.
        /// </summary>
        private bool NapIdleMode(bool tripGoal) => _mode == Mode.Idle || (_mode == Mode.Out && (IsTooBig ? _nearSet : !tripGoal));

        /// <summary>Called by a step of the AI interval that found nothing to do: the slime is idle this tick.</summary>
        private void NapMarkIdle() => _napIdleMark = true;

        /// <summary>End of every AI interval. Idle intervals count up; any other interval resets the clock. A due, quiet slime dozes.</summary>
        private void NapAfterInterval()
        {
            if (!IsServer || _napping || !IsSpawned) return;
            float now = Time.time;
            if (!_napIdleMark)
            {
                // A wander hop of an idle slime keeps the clock. Any other interval resets it.
                if (_napHopKeep && NapClockNow.Counting) NapClockNow.NoteHop(); else NapClockNow.NoteBusy();
                return;
            }
            var clock = NapClockNow;
            clock.NoteIdle(now);
            if (!clock.Due(now)) return;
            var round = StartOfRound.Instance;
            if (round == null) return;
            var refusal = NapRules.Refusal(NapFacts(round, true));
            if (refusal == NapRefusal.None) { BeginNap(); return; }
            NapHost.CountRefusal(refusal);
            if (ModLog.DebugOn) ModLog.DebugRepeat("nap|refused|" + refusal, $"Nap refused ({refusal}): {NapHost.RefusalCount(refusal)} so far, {NapHost.RefusalText()}.", 30f);
            if (ModLog.DebugOn && (refusal == NapRefusal.Overlap || refusal == NapRefusal.KeepClear))
                ModLog.DebugRepeat("nap|held", "Slime nap held (overlaps a slime | keep-clear spot).", 5);
        }

        /// <summary>A slime that floats in orbit runs no AI interval. It counts idle time here and may doze there too.</summary>
        private void NapFloatingTick()
        {
            if (!IsServer || _napping || ChainState.Value != 0) { NapClockNow.NoteBusy(); return; }
            if (Time.time < _napFloatCheckAt) return;
            _napFloatCheckAt = Time.time + NapRules.CheckSeconds;
            _napIdleMark = true;
            NapAfterInterval();
        }

        private NapInput NapFacts(StartOfRound round, bool nearChecks)
        {
            var input = new NapInput
            {
                GrownOrTooBig = _sync != null,
                Alive = !isEnemyDead && IsSpawned,
                Captured = Captured,
                Held = _holdHost,
                InParade = ParadeHost.IsMember(this),
                SeatRider = _sync != null && _sync.HoldKind == HoldKind.Friendly,
                EatShow = false,
                FedRecently = Time.time - _napFedAt < 5f,
                PlanResting = _plan.Mode == TravelMode.Resting,
                HopInFlight = _hopper != null && _hopper.IsHopping,
                HasJobOrTrip = OnTrip || IsTravelPace() || FleaTarget != null || MedicTarget != null || _jf.Active || _gh.Active || _hold.Active
                    || _dTarget != null || !NapIdleMode(_mode == Mode.Out && !IsTooBig && CurrentGoal(round, SkipJobsForHome()) != WanderGoal.Idle),
                Fleeing = _fleeUntil > 0f || _te.Active,
                Launching = SlimeLaunch.IsLaunching(_sync) || SlimeEjection.IsEjecting(_sync),
                InShaft = _shaft.Phase != ShaftPhase.None,
                Recall = ShipRecall.Active,
                ShipInTransit = round.shipIsLeaving || (!round.inShipPhase && !round.shipHasLanded),
                Dancing = (_sync != null && (_sync.EmoteDancing.Value || _sync.DistractDancing.Value)) || Time.time < _showUntil,
                CasinoOrCookingBusy = (Casino != null && Casino.Active) || (CookingPot.For(_sync) is { } pot && pot.Cooking),
            };
            if (nearChecks)
            {
                input.BadPlace = !IsAboard(round) && ShipHullBox.Distance(round, transform.position) < 1f;
                input.PlayerInside = NapHost.PlayerBlocks(transform.position, BodyRadius);
                input.MonsterInside = NapHost.MonsterWithin(this, _napTurnBack);
                input.OverlapsSlime = NapOverlapsSlime();
                input.InKeepClear = NapInKeepClear(round);
            }
            return input;
        }

        /// <summary>True when this slime overlaps another slime that a separation step would treat as a body. Symmetric: ids play no part. A floating slime is outside the rule.</summary>
        private bool NapOverlapsSlime()
        {
            if (IsFloating || InFacility || _hopper == null) return false;
            var live = GooSpawner.Live;
            var pos = transform.position;
            float r = TargetRadius;
            for (int n = 0; n < live.Count; n++)
            {
                var o = live[n];
                if (o == null || o == this || !o.IsSpawned || o.isEnemyDead || o.IsAway || o.Captured || o.InFacility || o.IsFloating) continue;
                if (SlimeLaunch.IsLaunching(o._sync) || SlimeEjection.IsEjecting(o._sync)) continue;
                if (o._hopper != null && o._hopper.IsHopping) continue;
                var op = o.transform.position;
                if (FloorJump.OtherFloor(pos.y, op.y)) continue;
                if (NapRules.Overlaps(op.x - pos.x, op.z - pos.z, r, o.TargetRadius)) return true;
            }
            return false;
        }

        /// <summary>True when a clearing step (doorway, opening, too-big door or deck spot) would move this slime. The steps and this gate share the predicates.</summary>
        private bool NapInKeepClear(StartOfRound round)
        {
            if (IsFloating || InFacility || IsAway || Captured) return false;
            return DoorwayMustClear(round) || OpeningMustClear(round, out _) || TooBigDoorMustClear(round);
        }

        private void BeginNap()
        {
            if (_napping || _sync == null) return;
            _napping = true;
            _sync.Napping.Value = true;
            _napSigStart = NapHost.FreshSignals();
            _napVersion = NapSignals.VersionFor(Kind, IsTooBig, _napSigStart);
            _napProbeAt = 0f;
            _napJobWhy = null;
            _napTooBig = IsTooBig;
            _napKind = Kind;
            _napNear = NapReadsPlayerNear && PlayerNearby(LanternTrip.WatchDistance);
            // Spread the backstops of a herd over the period by slime id.
            _napBackstopAt = Time.time + NapRules.BackstopSeconds * (1f + NapWheel.Phase(NetworkObjectId));
            _napRestEnd = Time.time + NapRules.RestSeconds(UnityEngine.Random.value);
            _hopper?.SetOnTrip(false);
            ReleaseIdleSpotClaim(true);
            NapHost.Register(this);
            StackHost.OnBaseNap(this, true);
            if (ModLog.DebugOn)
                ModLog.DebugRepeat("nap|start", $"Slime nap start ({(IsFloating ? "orbit" : InFacility ? "facility" : transform.parent != null && StartOfRound.Instance != null && transform.parent == StartOfRound.Instance.elevatorTransform ? "ship" : "outside")}).", 5);
        }

        /// <summary>Host. Wakes a napper at once. Safe to call on any slime: it does nothing when the slime is awake.</summary>
        internal void WakeNap(WakeReason reason)
        {
            if (!_napping) return;
            _napping = false;
            NapHost.Unregister(this);
            var show = NapWake.ShowFor(reason);
            StackHost.OnBaseNap(this, false, show);
            if (_sync != null && _sync.IsServer && _sync.IsSpawned)
            {
                _sync.WakeShow.Value = (int)show; // before Napping, so one delta carries both. Look only: nothing here waits for it.
                _sync.Napping.Value = false;
            }
            // A danger wake reacts at once: no rest, the scared face now. Every other wake keeps its short rest.
            if (NapWake.IsDanger(reason)) _plan.Rest(0f);
            else _plan.Rest(NapRules.WakeShowSeconds);
            if (reason == WakeReason.Danger) ShowScared();
            _aiTimer = Mathf.Max(0.1f, AIIntervalTime); // the next frame runs an interval
            NapClockNow.NoteBusy();
            if (reason == WakeReason.Overlap || reason == WakeReason.LandedOn || reason == WakeReason.KeepClear)
            {
                // Run the clearing steps on the next frame, not after their timers.
                _roomPending = true;
                _nextRoomCheck = 0f;
                _separateAt = 0f;
                _nextDoorwayCheck = 0f;
                _nextOpeningCheck = 0f;
            }
            NapHost.CountWake(reason);
            string why = (reason == WakeReason.Job && _napJobWhy != null ? "Job: " + _napJobWhy : NapRules.Text(reason)) + ", wake show " + show;
            _napJobWhy = null;
            if (ModLog.DebugOn)
                ModLog.DebugRepeat("nap|end|" + why, $"Slime nap end ({why}).", 5);
        }

        /// <summary>
        /// Host, from the shared ticker. True with the reason when this napper must wake now. Cheap: flags, players, monsters, one signal version.
        /// </summary>
        internal bool NapShouldWake(float now, StartOfRound round, out WakeReason reason)
        {
            reason = WakeReason.StateChanged;
            if (isEnemyDead || !IsSpawned) { reason = WakeReason.Despawn; return true; }
            if (IsTooBig != _napTooBig || Kind != _napKind) return true;
            var facts = NapFacts(round, false);
            facts.PlanResting = true; // the plan is parked while napping
            if (!NapRules.MayNap(facts)) return true;
            if (NapOverlapsSlime()) { reason = WakeReason.Overlap; return true; }
            if (NapHost.PlayerWakes(transform.position, BodyRadius)) { reason = WakeReason.Player; return true; }
            if (NapHost.MonsterWithin(this, _napTurnBack)) { reason = WakeReason.Danger; return true; }
            if (now >= _napRestEnd) { reason = WakeReason.Rested; return true; }
            // A changed signal or watch distance does not wake the slime: it runs one AI interval asleep (a probe) and wakes only
            // when that interval finds a job. One probe per napper per ProbeSeconds; a pending probe stays pending.
            int version = NapSignals.VersionFor(Kind, IsTooBig, NapHost.Signals);
            bool near = NapReadsPlayerNear && PlayerNearby(LanternTrip.WatchDistance);
            bool nearFlip = NapReadsPlayerNear && near != _napNear;
            if (version != _napVersion || nearFlip)
            {
                if (now >= _napProbeAt)
                {
                    _napProbeAt = now + NapRules.ProbeSeconds;
                    string changed = version != _napVersion ? NapSignals.FirstChange(Kind, IsTooBig, _napSigStart, NapHost.Signals) : "watch distance";
                    _napVersion = version;
                    _napNear = near;
                    _napSigStart = NapHost.Signals;
                    if (IsFloating) { _napJobWhy = changed; reason = WakeReason.Job; return true; } // a floating slime runs no AI interval
                    NapHost.CountProbe();
                    if (NapBackstop(round, out reason)) { _napJobWhy = changed; reason = WakeReason.Job; return true; }
                    if (!_napping) return false;
                }
            }
            if (now >= _napBackstopAt)
            {
                _napBackstopAt = now + NapRules.BackstopSeconds;
                if (IsFloating) return false; // a floating slime runs no AI interval
                if (NapInKeepClear(round)) { reason = WakeReason.KeepClear; return true; }
                return NapBackstop(round, out reason);
            }
            return false;
        }

        /// <summary>
        /// Runs one normal AI interval while the slime stays asleep. It wakes (Backstop) only when that interval did something
        /// other than idle: a job started, a goal was set, or a trip began. A job input the signal table misses shows up here.
        /// </summary>
        private bool NapBackstop(StartOfRound round, out WakeReason reason)
        {
            reason = WakeReason.Backstop;
            _napIdleMark = false;
            DoAIInterval();
            if (!_napping) return false; // the interval woke it already (a goal set through SetGoal3): that wake is logged as Job
            var facts = NapFacts(round, false);
            return !_napIdleMark || !NapRules.MayNap(facts);
        }

        private static ThreatSets _napSets;
        private static float _napSetsAt = -100f;

        /// <summary>Distance to the nearest monster this slime fears. The threat lists are built once per check period for the whole herd.</summary>
        internal float NapMonsterDistance()
        {
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return float.PositiveInfinity;
            var sets = SharedSets();
            float best = float.PositiveInfinity;
            var me = transform.position;
            foreach (var e in list)
            {
                if (!IsThreat(e, sets)) continue;
                float d = Vector3.Distance(e.transform.position, me);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>The threat lists, built once per check period for the whole herd instead of once per call.</summary>
        private static ThreatSets SharedSets()
        {
            if (Time.time - _napSetsAt > NapRules.CheckSeconds || Time.time < _napSetsAt) { _napSets = new ThreatSets(GoodForBusinessPlugin.ModConfig); _napSetsAt = Time.time; }
            return _napSets;
        }

        internal static int HeadHomeSignal() => HeadHomeNow() ? 1 : 0;

        /// <summary>The turn-back distance of this slime, stored while it is awake so the napper can test monsters without a tick.</summary>
        private void NapStoreTurnBack(float turnBack) => _napTurnBack = turnBack;
    }
}
