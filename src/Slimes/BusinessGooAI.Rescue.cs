using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Rescue Slime finds and frees players wrapped by Hung to Dry.</summary>
    public partial class BusinessGooAI
    {
        private float _rBesideSince = -1f;
        private float _rLegSince;
        private bool _rWalkLogged;
        private float _rLandingUntil;
        private float _rNextPick;
        private float _rHoldUntil;
        /// <summary>The rescue rules set the mode, so they must reset it when they let go.</summary>
        private bool _rActive;
        private readonly List<PlayerControllerB> _rPlayers = new List<PlayerControllerB>();
        private readonly List<RescueCandidate> _rList = new List<RescueCandidate>();
        private readonly List<int> _rIndex = new List<int>();

        /// <summary>Fills the candidate list from the players Hung to Dry says are wrapped.</summary>
        private void BuildRescueCandidates(StartOfRound round, bool company, bool aboard, Vector3? outDoor, Vector3? inDoor, bool goesInside)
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
                    OnGround = HungToDryApi.IsOnGround(p) || RescueRules.IsBittenTarget(HungToDryApi.VenomState(p), HungToDryApi.InTarantulaJaws(p), IsTooBig),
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
                    if (RouteLength(pos, cocoon, out float len)) { c.Distance = len; c.RouteWhy = RescueRouteWhy.Nav; }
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
                ModLog.Debug($"Rescue Slime ({(IsTooBig ? "too big" : "grown")}) {sb}");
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

        private bool HoldsRescueSpot => Kind == Core.SlimeType.Rescue && !_rInsideTarget && _rGoal.HasValue
            && (Time.time < _rLandingUntil || _rBesideSince >= 0f
                || Flat(transform.position, _rGoal.Value) <= RescueRoute.ArriveRadius + TargetRadius);

        private void ClearRescue()
        {
            _rTarget = -1;
            _rWalkLogged = false;
            _rLandingUntil = 0f;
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
                BuildRescueCandidates(round, company, aboard, outDoor, inDoor, goesInside);
                float range = RescueRules.RangeFor(IsTooBig, cfg.RescueRangeMeters.Value, cfg.RescueRangeMetersTooBig.Value);
                int pick = RescueRules.PickTarget(_rList, range, turnBack);
                int want = pick >= 0 ? _rIndex[pick] : -1;
                if (want != _rTarget)
                {
                    _rTarget = want;
                    _rWalkLogged = false;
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
                TooBig = IsTooBig,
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
                && (action == RescueAction.GoToTarget || action == RescueAction.TeleportToGoal)
                && Time.time >= _superJumpReadyAt && TrySuperJump(round, goal.Value, reason, rescue: true))
            {
                // A wide landing continues on foot after the flight.
                _rWalkLogged = false;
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
                        bool changed = _mode != want;
                        _mode = want;
                        if (changed && InFacility) _plan.Rest(1f);
                        else if (goal.HasValue && WalkOrLaunch(round, goal.Value, reason, rescue: !InFacility, changedLeg: changed) is string stuck)
                        {
                            if (Time.time >= _rStuckLogAt) { _rStuckLogAt = Time.time + 10f; ModLog.Debug($"Rescue Slime cannot set off: {stuck}."); }
                        }
                    }
                    return true;
                case RescueAction.LaunchOut:
                    if (goal.HasValue && WalkOrLaunch(round, goal.Value, reason, rescue: true) is string noLaunch)
                    {
                        if (Time.time >= _rStuckLogAt) { _rStuckLogAt = Time.time + 10f; ModLog.Debug($"Rescue Slime cannot leave the ship: {noLaunch}."); }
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
                        if (still) HungToDryApi.TarantulaLetGo(target!); // or its tarantula keeps hold of them
                        bool sent = still && HungToDryApi.CutDown(target!);
                        // The host applies the cut at once. A player still wrapped here sprang a mask trap, so no dance yet.
                        bool freed = sent && !target!.isPlayerDead && !HungToDryApi.IsWrapped(target);
                        if (DebugOn)
                            ModLog.Debug($"Rescue Slime cut down {(target != null ? target.playerUsername : "nobody")} after {cfg.RescueSeconds.Value:0} s, {(_rInsideTarget ? "inside" : "outside")}: {(freed ? "free" : sent ? "sent, still wrapped" : "already free or refused")}.");
                        if (freed) Celebrate(DanceReason.Rescued);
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
                    return HoldTrip(round, _rInsideTarget && !InFacility ? outDoor : goal);
                case RescueAction.FleeInside:
                    Flee(NearestMonster(turnBack + 1f) is EnemyAI m ? m.transform.position : transform.position);
                    return true;
                case RescueAction.TeleportHome:
                    ClearRescue();
                    if (InFacility && !ShipRecall.Active) BeginIndoorHome(round, "trip ended");
                    else TeleportToShipIfOutside();
                    return true;
            }
            return false;
        }
    }
}
