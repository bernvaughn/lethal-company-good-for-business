using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A trip slime that turns back for a monster backs off, waits and checks its route again, instead of flying home.
    /// The decisions are in <see cref="TripRetry"/>. This part reads the game and moves the slime.
    /// </summary>
    public partial class BusinessGooAI
    {
        private struct TripHold
        {
            public bool Active;
            public float Since, WaitStart, NextBackOff;
            public int Retries;
            public Vector3? Goal;
            public string Monster;
        }

        private TripHold _hold;
        /// <summary>The slime gave up its retries. No trip starts until it is aboard again.</summary>
        private bool _holdGaveUp;
        /// <summary>The slime uses the other door (main entrance or fire exit) for its trip.</summary>
        private bool _tripDoorSwap;
        private float _lastHurtAt = -1f;
        private float _chasedAt = -100f;

        private const float ChasedWindowSeconds = 1.5f;

        internal bool TripGaveUp => _holdGaveUp;

        /// <summary>The outside door the trip uses. The Scout uses the fire exit and the others the main entrance, unless the slime swapped.</summary>
        private Vector3? TripOutDoor(bool swapped) => (Kind == SlimeType.Scout) != (swapped && _hasFire) ? _fireOut : _doorOut;

        private Vector3? TripOutDoor() => TripOutDoor(_tripDoorSwap);

        private Vector3? TripInDoor() => (Kind == SlimeType.Scout) != (_tripDoorSwap && _hasFire) ? _fireIn : _doorIn;

        /// <summary>Clears the hold. The give-up mark stays until the slime is aboard, unless <paramref name="aboard"/> is set.</summary>
        private void ClearTripHold(bool aboard)
        {
            _hold = default;
            if (!aboard) return;
            _holdGaveUp = false;
            _tripDoorSwap = false;
        }

        /// <summary>Called by a trip runner when its gate says to hold back. Returns true so the runner owns the tick.</summary>
        private bool HoldTrip(StartOfRound round, float turnBack, Vector3? routeGoal)
        {
            if (!_hold.Active)
            {
                float d = NearestMonster(out var who);
                _hold = new TripHold
                {
                    Active = true, Since = Time.time, WaitStart = Time.time, Retries = 0, Goal = routeGoal,
                    Monster = who != null && who.enemyType != null ? who.enemyType.enemyName : "monster",
                };
                if (_mode == Mode.ToDoor || _mode == Mode.Out) _mode = Mode.Idle;
                _toDoorSince = -1f;
                _plan.Rest(1f);
                TickTripHold(round, turnBack, true);
            }
            return true;
        }

        /// <summary>Used by the Scavenger trip.</summary>
        internal bool BeginTripHold(float turnBack, Vector3? routeGoal)
        {
            var round = StartOfRound.Instance;
            return round != null && HoldTrip(round, turnBack, routeGoal);
        }

        private void HoldFace() => _sync?.SetEmotion(SlimeEmotion.Scared, SlimeCombat.ScaredRefreshSeconds);

        /// <summary>Returns true while a hold is active and owns the tick.</summary>
        private bool TickTripHold(StartOfRound round, float turnBack, bool first = false)
        {
            if (!_hold.Active) return false;
            if (IsAboard(round)) { ClearTripHold(true); return false; }
            var cfg = GoodForBusinessPlugin.ModConfig;
            string kind = Kind.ToString();
            float retryAfter = cfg.RetryAfterSeconds.Value;
            int max = cfg.RetryMax.Value;
            float monster = NearestMonster(out _);
            float waited = Time.time - _hold.WaitStart;
            bool due = waited >= retryAfter && monster >= turnBack + TripRetry.BackOffMargin;
            bool routeClear = false, otherClear = false;
            if (due) RouteChecks(turnBack, out routeClear, out otherClear);
            var input = new TripHoldInput
            {
                Hurt = _lastHurtAt >= _hold.Since,
                Chased = _fleeUntil > Time.time || Time.time - _chasedAt < ChasedWindowSeconds,
                HeadHomeTime = LaunchEnabled && !InFacility && HeadHomeNow(),
                RecallActive = ShipRecall.Active,
                MonsterDistance = monster,
                TurnBackDistance = turnBack,
                SecondsWaiting = waited,
                RetryAfterSeconds = retryAfter,
                Retries = _hold.Retries,
                RetryMax = max,
                RouteClear = routeClear,
                OtherDoorClear = otherClear,
            };
            var step = TripRetry.Decide(input, out var why);
            if (first && step != TripHoldStep.GiveUp)
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + TripRetry.WaitLine(kind, _hold.Monster, monster, 1, max));
            switch (step)
            {
                case TripHoldStep.GiveUp:
                    GiveUpTrip(round, kind, why, _hold.Retries + 1);
                    return true;
                case TripHoldStep.BackOff:
                    _hold.WaitStart = Time.time;
                    HoldFace();
                    BackOff(round);
                    return true;
                case TripHoldStep.Wait:
                    HoldFace();
                    if (_plan.Mode != TravelMode.Resting && (_hopper == null || !_hopper.IsHopping) && monster >= turnBack + TripRetry.BackOffMargin) _plan.Rest(1f);
                    return true;
                case TripHoldStep.WaitAgain:
                    _hold.Retries++;
                    _hold.WaitStart = Time.time;
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + TripRetry.WaitLine(kind, _hold.Monster, monster, _hold.Retries + 1, max));
                    return true;
                default:
                    Retry(kind, step == TripHoldStep.RetryOtherDoor);
                    return true;
            }
        }

        private void BackOff(StartOfRound round)
        {
            if (Time.time < _hold.NextBackOff) return;
            if (_plan.Mode != TravelMode.Resting || (_hopper != null && _hopper.IsHopping)) return;
            _hold.NextBackOff = Time.time + 1f;
            NearestMonster(out var who);
            if (who == null) { _plan.Rest(1f); return; }
            var cands = new List<(float x, float z)>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2f / 12f;
                var p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * DistractRoute.HopRing;
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(hit.position)) continue;
                if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(hit.position)) continue;
                if (!InFacility && ShipHullBox.Distance(round, hit.position) < 1f) continue;
                cands.Add(Flat2(hit.position));
            }
            if (TripRetry.PickBackOff(Flat2(transform.position), Flat2(who.transform.position), PlayerSpots(), cands, DistractRoute.SafeMeters, out var spot))
                _plan.SetGoal(spot, false);
            else _plan.Rest(1f);
        }

        private void RouteChecks(float turnBack, out bool routeClear, out bool otherClear)
        {
            var threats = new List<(float x, float z)>();
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list != null)
            {
                var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
                foreach (var e in list)
                    if (IsThreat(e, sets)) threats.Add(Flat2(e.transform.position));
            }
            routeClear = _hold.Goal.HasValue ? TripRetry.RouteClear(RouteTo(_hold.Goal.Value), threats, turnBack) : true;
            otherClear = false;
            if (InFacility || !_hasFire) return;
            var current = TripOutDoor();
            var other = TripOutDoor(!_tripDoorSwap);
            if (!other.HasValue || (current.HasValue && (other.Value - current.Value).sqrMagnitude < 1f)) return;
            otherClear = TripRetry.RouteClear(RouteTo(other.Value), threats, turnBack);
        }

        private List<(float x, float z)> RouteTo(Vector3 goal)
        {
            var route = new List<(float x, float z)>();
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(transform.position, goal, NavMesh.AllAreas, path) && path.corners.Length > 1)
                foreach (var c in path.corners) route.Add(Flat2(c));
            else
            {
                route.Add(Flat2(transform.position));
                route.Add(Flat2(goal));
            }
            return route;
        }

        private void Retry(string kind, bool otherDoor)
        {
            var goal = _hold.Goal;
            if (otherDoor)
            {
                _tripDoorSwap = !_tripDoorSwap;
                goal = TripOutDoor();
            }
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + TripRetry.RetryLine(kind, otherDoor ? ((Kind == SlimeType.Scout) != (_tripDoorSwap && _hasFire) ? "fire exit" : "main entrance") : ""));
            ClearTripHold(false);
            _sync?.ClearEmotion(SlimeEmotion.Scared);
            // The monster turn-back set a cooldown, and the door timers must not count the wait.
            _cooldownUntil = 0f;
            _toDoorSince = -1f;
            _moveAt = _legSince = _pLegSince = Time.time;
            _movePos = transform.position;
            if (InFacility)
            {
                _mode = Mode.Inside;
                if (goal.HasValue) _plan.SetGoal((goal.Value.x, goal.Value.z), false);
            }
            else
            {
                _mode = Mode.Idle;
                _plan.Rest(0.1f);
            }
        }

        private void GiveUpTrip(StartOfRound round, string kind, TripGiveUp why, int retries)
        {
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + TripRetry.GiveUpLine(kind, why, retries));
            ClearTripHold(false);
            _sync?.ClearEmotion(SlimeEmotion.Scared);
            if (why == TripGiveUp.Recall) return; // the recall already pulls the slime back
            _holdGaveUp = true;
            if (InFacility) { TeleportToShipIfOutside("gave up"); return; }
            _mode = Mode.Returning;
            var g = HomeGoal(round);
            _plan.SetGoal((g.x, g.z), true);
        }
    }
}
