using System;
using System.Diagnostics.CodeAnalysis;
using GoodForBusiness.Compat;
using GoodForBusiness.Configuration;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        public override void DoAIInterval()
        {
            _napIdleMark = false;
            _napHopKeep = false;
            try
            {
                if (!IsServer || isEnemyDead || _holdHost || (Captured && !_stackProbe)) return;
                StartOfRound? round;
                using (FrameWatch.Time("host chores")) if (HostChoresTick(out round)) return;
                TickValues tick;
                using (FrameWatch.Time("read tick values")) tick = ReadTickValues(round);
                if (BraveJobTick(ref tick)) return;
                if (ShipGateTick(ref tick)) return;
                using (FrameWatch.Time("kind job", this)) if (RunKindJob(in tick)) return;
                if (_stackProbe) { if (!HeadHomeNow()) NapMarkIdle(); return; } // a rider's job probe: no job was found
                if (StackBaseStays() || StackIdleTick(in tick)) return;
                using (FrameWatch.Time("wander")) WanderTick(in tick);
            }
            catch (System.Exception faultEx)
            {
                FaultRecover("slime AI", faultEx);
            }
            finally { _farLastIdle = _napIdleMark; if (!_stackProbe) NapAfterInterval(); }
        }

        private float _nextTurretEscape;

        // A true result from a step ends the host tick.
        private bool HostChoresTick([NotNullWhen(false)] out StartOfRound? round)
        {
            round = null;
            if (_shaft.Phase != ShaftPhase.None) return true;
            if (Kind == SlimeType.Porter && StartOfRound.Instance != null) { using (FrameWatch.Time("chores dropship")) Porter?.WatchDropship(StartOfRound.Instance); }
            using (FrameWatch.Time("chores face")) UpdateFace();
            if (StartOfRound.Instance != null) { using (FrameWatch.Time("chores scout trail")) TickScoutTrail(StartOfRound.Instance); }
            {
                var r = StartOfRound.Instance;
                if (!_stackProbe) // a rider's job probe moves nothing
                {
                    if (r != null && r.elevatorTransform != null) { using (FrameWatch.Time("chores deck move")) if (TryDeckMove(r)) return true; }
                    if (r != null) { using (FrameWatch.Time("chores check room")) if (CheckRoom(r)) return true; }
                    if (r != null) { using (FrameWatch.Time("chores leave")) LeaveTick(r); }
                }
            }
            // The turret escape polls: it runs every 0.1 s per slime, and every frame while an escape is going.
            if (_te.Active || Time.time >= _nextTurretEscape)
            {
                _nextTurretEscape = Time.time + HostChoreRates.TurretEscapeSeconds;
                using (FrameWatch.Time("chores turret escape")) if (TickTurretEscape(StartOfRound.Instance)) return true;
            }
            if (_fleeUntil > 0f)
            {
                if (Time.time < _fleeUntil) return true;
                _fleeUntil = 0f;
                _sync?.ClearEmotion(SlimeEmotion.Scared);
            }
            if (IsAway) return true;
            round = StartOfRound.Instance;
            if (round == null || round.currentLevel == null) return true;
            if (_hopper != null && _hopper.IsHopping) { _napHopKeep = true; return true; }
            using (FrameWatch.Time("chores idle danger")) if (TickIdleDanger(round)) return true;
            using (FrameWatch.Time("chores flea")) { if (FleaInsideTick()) return true; if (FleaComeTick()) return true; }
            return false;
        }

        private struct TickValues
        {
            public StartOfRound Round;
            public PluginConfig Cfg;
            public int Stage;
            public float Factor;
            public float[] RangeTable;
            public float TurnBack;
            public float Monster;
            public EnemyAI? MonsterWho;
            public bool InShip;
            public bool Launched;
            public float FromRamp;
            public bool HomeNow;
            public float TripMonster;
            public float TripTurn;
            public bool TripGoal;
            /// <summary>The goal is only the Facility wait of a Scout, Lantern or Rescue slime: not a trip, so it may still nap.</summary>
            public bool FacilityOnly;
            public bool JobsOff;
        }

        private TickValues ReadTickValues(StartOfRound round)
        {
            var tick = new TickValues { Round = round };
            tick.Cfg = GoodForBusinessPlugin.ModConfig;
            tick.Stage = SizeStage.Value;
            tick.Factor = _sync != null ? _sync.PersonalSize : 1f;
            tick.RangeTable = WanderTable.ParseRange(tick.Cfg.WanderRangePerSizeStage.Value);
            var turnTable = WanderTable.ParseTurnBack(tick.Cfg.TurnBackDistancePerSizeStage.Value);
            tick.TurnBack = SlimeWander.TurnBackDistanceFor(turnTable, tick.Stage, tick.Factor);
            tick.Monster = NearestMonster(out tick.MonsterWho);

            tick.InShip = IsAboard(round);
            tick.FromRamp = 0f;
            // A launched slime measures from where it landed. Being launched is never out of range.
            tick.Launched = LaunchEnabled && !tick.InShip && _launchAnchor.HasValue;
            if (tick.Launched)
            {
                var d = transform.position - _launchAnchor!.Value;
                d.y = 0f;
                tick.FromRamp = d.magnitude;
            }
            else if (!tick.InShip && ShipExit.TryOutsideWorld(round, out var rampPoint))
            {
                var d = transform.position - rampPoint;
                d.y = 0f;
                tick.FromRamp = d.magnitude;
            }
            if (tick.InShip && _mode != Mode.Out && _launchAnchor.HasValue) _launchAnchor = null; // aboard again: wander from the ramp
            tick.HomeNow = !IsTooBig && SkipJobsForHome();
            // A slime on its way to a goal goes around a monster. Idle wandering keeps the turn-back distance.
            tick.TripMonster = tick.Monster;
            tick.TripTurn = tick.TurnBack;
            TripValues(round, tick.HomeNow, ref tick.TripMonster, ref tick.TripTurn);
            var goal = CurrentGoal(round, tick.HomeNow);
            tick.TripGoal = goal != WanderGoal.Idle;
            tick.FacilityOnly = goal == WanderGoal.Facility;
            return tick;
        }

        private bool BraveJobTick(ref TickValues tick)
        {
            var round = tick.Round;
            // A slime on a job is afraid only of a monster that is after it. Any other monster is ignored (and gone around when it can).
            bool braveJob = tick.Cfg.BraveOnJobs.Value && OnJobNow(round, tick.HomeNow);
            if (braveJob)
            {
                var target = CurrentAttacker;
                bool hit = Time.time - LastMonsterHitAt < JobCourage.HitRecentSeconds;
                if (_jf.Active || JobCourage.Stance(true, true, target != null, hit) == ThreatStance.Flee)
                {
                    if (!_jf.Active) { BeginJobFlee(round, target); if (!_jf.Active) return true; }
                    if (TickJobFlee(round, target, hit)) return true;
                }
                // A hold at the edge of a keep-clear circle stays: the slime waits and retries instead of passing.
                bool keepHold = _tripGate.Valid && _tripGate.KeepClearHold && Time.time - _tripGate.At < 1.5f;
                if (_hold.Active && !keepHold) { ClearTripHold(false); _sync?.ClearEmotion(SlimeEmotion.Scared); }
                NoteIgnored(tick.MonsterWho, tick.Monster, tick.TurnBack);
                if (!keepHold) tick.TripMonster = float.PositiveInfinity;
                tick.TripGoal = true;
                tick.FacilityOnly = false;
            }
            else if (_jf.Active) { _jf.Active = false; _sync?.ClearEmotion(SlimeEmotion.Scared); }
            return false;
        }

        private bool ShipGateTick(ref TickValues tick)
        {
            var round = tick.Round;
            TallyTrip(tick.InShip);
            bool monsterNear = !tick.TripGoal && tick.Monster < tick.TurnBack;
            if (monsterNear && !ShipRecall.Active) _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
            if (IsTooBig) _everTooBig = true;
            // The landed walk map is still being built (at most WalkMapWaitSeconds after touchdown): no route, launch or job starts yet.
            if (tick.InShip && !IsTooBig && ShipWalkMap.Waiting) { _plan.Rest(0.5f); return true; }
            if (tick.InShip && DoorLaunchPending(round))
            {
                // A launch is due: no walk route and no job route starts until the slime launched or was skipped.
                if (_mode == Mode.Out || _mode == Mode.ToDoor) _mode = Mode.Idle;
                _plan.Rest(1f);
                return true;
            }
            if (tick.InShip && !(Porter != null && Porter.Active) && !(Scav != null && Scav.Active)) ResetJobCourage();
            if (tick.InShip) { if (_hold.Active || _holdGaveUp || _tripDoorSwap) ClearTripHold(true); }
            else if (TickTripHold(round)) return true;
            if (!IsTooBig && GrownHomeTick(round, tick.TripMonster, tick.TripTurn)) return true;
            // A slime that grew inside runs no job on its way out, outdoors too.
            tick.JobsOff = tick.HomeNow || _gh.Active;
            return false;
        }

        private bool RunKindJob(in TickValues tick)
        {
            var round = tick.Round;
            if (Kind == SlimeType.Scout && IsServer) ScoutKeysHomeCheck(round);
            if (!tick.JobsOff && (Kind == SlimeType.Porter || Kind == SlimeType.Forager) && RunPorter(round, tick.TripMonster, tick.TripTurn)) return true;
            if (tick.HomeNow && Casino != null && Casino.Active) Casino.OnRecall();
            if (!tick.JobsOff && Kind == SlimeType.Casino && RunCasino(round)) return true;
            if (!tick.JobsOff && Kind == SlimeType.Scavenger && RunScavenger(round, tick.TripMonster, tick.TripTurn)) return true;
            if (!tick.JobsOff && Kind == SlimeType.Distraction && RunDistraction(round)) return true;
            if (!tick.JobsOff && Kind == SlimeType.Scout && !IsTooBig && RunScout(round, tick.TripMonster, tick.TripTurn)) return true;
            if (!tick.JobsOff && UsesLanternTrip(Kind) && !IsTooBig && RunLantern(round, tick.TripMonster, tick.TripTurn, tick.InShip)) return true;
            if (Kind == SlimeType.Rescue)
            {
                RescueWatch.Tick(round);
                if (tick.JobsOff || !HungToDryApi.Available) RescueWatch.Note(this, false, tick.JobsOff ? "is off: it is going home or grew inside" : "is off: Hung to Dry is not usable");
            }
            if (Kind == SlimeType.Rescue && IsTooBig) RescueEater.Tick(this);
            if (!tick.JobsOff && Kind == SlimeType.Rescue && HungToDryApi.Available && RunRescue(round, tick.TripMonster, tick.TripTurn)) return true;
            if (Kind == SlimeType.Medic && RunMedicCall(round, tick.JobsOff)) return true;
            if (MedicMealTick()) return true;
            if (IsTooBig) { if (StackBaseStays()) return true; RunTooBig(round, tick.Monster, tick.TurnBack); return true; }
            return false;
        }

        private void WanderTick(in TickValues tick)
        {
            var round = tick.Round;
            bool rollDue = Time.time >= _nextRoll;
            bool noRoute = false;
            var doorPlan = LaunchRules.DoorSizePlan(Kind, OnCompany(round));
            if (LaunchEnabled && tick.InShip && (doorPlan == DoorPlan.StayAboard || HeadHomeNow())) rollDue = false; // an on-ship kind keeps to the ship
            if (tick.InShip && rollDue && Time.time >= _cooldownUntil && round.shipHasLanded && !round.hangarDoorsClosed)
            {
                // A slime that cannot walk out stays in, and looks again later. It never waits at the sill.
                noRoute = !ShipWalkMap.CanLeave(transform.position);
                if (noRoute)
                {
                    _nextRoll = Time.time + (ShipWalkMap.Building ? 1f : UnityEngine.Random.Range(20f, 40f)); // the map is still building: look again soon
                    rollDue = false;
                    if (ModLog.DebugOn && !LaunchEnabled) LogWhere($"has no route out of the ship ({ShipWalkMap.NoRouteWhy})");
                }
            }
            var wanderIn = new WanderInput
            {
                Enabled = tick.Cfg.SlimesWander.Value,
                ShipLanded = round.shipHasLanded,
                DoorOpen = !round.hangarDoorsClosed,
                RecallActive = ShipRecall.Active,
                RecallSecondsLeft = ShipRecall.SecondsLeft,
                IsAboard = tick.InShip && _mode != Mode.Out,
                DistanceFromAnchor = tick.FromRamp,
                Range = WanderRange(round, tick.RangeTable, tick.Stage, tick.Factor),
                NearestMonsterDistance = tick.TripGoal ? tick.TripMonster : tick.Monster,
                TurnBackDistance = tick.TripGoal ? tick.TripTurn : tick.TurnBack,
                OutsideSecondsLeft = LaunchEnabled && HeadHomeNow() ? 0f
                    : LaunchEnabled && doorPlan != DoorPlan.StayAboard ? 1e6f : _outsideUntil - Time.time,
                RollDue = rollDue,
                NoRouteOut = noRoute,
                CooldownActive = Time.time < _cooldownUntil,
                Launched = tick.Launched,
                HeadHomeTime = LaunchEnabled && HeadHomeNow(),
                Goal = CurrentGoal(round, tick.HomeNow),
                JobHolds = SlimeWander.JobHolds(InFacility, _mode == Mode.ToDoor, _gh.Active, InsideJobStays()),
            };
            var action = SlimeWander.Decide(wanderIn, out var turnReason);
            NapStoreTurnBack(tick.TurnBack);
            ApplyWanderAction(action, turnReason, wanderIn, round, tick.MonsterWho);
            if ((action == WanderAction.Stay || action == WanderAction.KeepWandering) && NapIdleMode(tick.TripGoal && !tick.FacilityOnly)) NapMarkIdle();
        }

        private void ApplyWanderAction(WanderAction action, ReturnReason turnReason, WanderInput wanderIn,
            StartOfRound round, EnemyAI? monsterWho)
        {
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
                    if (!BeginSearch(out var moonTurn)) return;
                    using (moonTurn)
                    {
                        if (TryPickMoonSpot(out var spot)) _plan.SetGoal((spot.x, spot.z), false);
                        else
                        {
                            if (!DriveDeadline.Expired) { _mode = Mode.Idle; _plan.Rest(RestSeconds()); }
                            return;
                        }
                    }
                    _mode = Mode.Out;
                    _outsideUntil = Time.time + UnityEngine.Random.Range(40f, 90f);
                    _nextRoll = Time.time + UnityEngine.Random.Range(30f, 90f);
                    LogWhere("leaving the ship");
                    break;
                case WanderAction.KeepWandering:
                    break; // the travel plan picks the next spot when its rest ends
                case WanderAction.Return:
                    if ((turnReason == ReturnReason.Range || turnReason == ReturnReason.NoJob)
                        && (SlimeLaunch.IsLaunching(_sync) || (_hopper != null && _hopper.IsHopping))) break;
                    if (InFacility)
                    {
                        BeginIndoorHome(round, turnReason == ReturnReason.Range
                            ? "Range, " + SlimeWander.RangeDetail(wanderIn.DistanceFromAnchor, wanderIn.Range, wanderIn.Launched)
                            : turnReason.ToString());
                        break;
                    }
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
    }
}
