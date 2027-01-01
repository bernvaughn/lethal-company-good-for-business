using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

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
        private Vector3? TripOutDoor(bool swapped) => (Kind == SlimeType.Scout) != (swapped && HasFireNow) ? FireOutNow : _doorOut;

        private Vector3? TripOutDoor() => TripOutDoor(_tripDoorSwap);

        private Vector3? TripInDoor() => (Kind == SlimeType.Scout) != (_tripDoorSwap && HasFireNow) ? FireInNow : _doorIn;

        /// <summary>Clears the hold. The give-up mark stays until the slime is aboard, unless <paramref name="aboard"/> is set.</summary>
        private void ClearTripHold(bool aboard)
        {
            _hold = default;
            if (!aboard) return;
            _holdGaveUp = false;
            _tripDoorSwap = false;
        }

        /// <summary>Called by a trip runner when its gate says to hold back. Returns true so the runner owns the tick.</summary>
        private bool HoldTrip(StartOfRound round, Vector3? routeGoal)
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
                TickTripHold(round, true);
            }
            return true;
        }

        /// <summary>Used by the Scavenger trip.</summary>
        internal bool BeginTripHold(Vector3? routeGoal)
        {
            var round = StartOfRound.Instance;
            return round != null && HoldTrip(round, routeGoal);
        }

        private void HoldFace() => _sync?.SetEmotion(SlimeEmotion.Scared, SlimeCombat.ScaredRefreshSeconds);

        /// <summary>Returns true while a hold is active and owns the tick.</summary>
        private bool TickTripHold(StartOfRound round, bool first = false)
        {
            if (!_hold.Active) return false;
            if (IsAboard(round)) { ClearTripHold(true); return false; }
            var cfg = GoodForBusinessPlugin.ModConfig;
            string kind = Kind.ToString();
            float retryAfter = cfg.RetryAfterSeconds.Value;
            int max = cfg.RetryMax.Value;
            float monster = NearestMonster(out _);
            float keepClear = cfg.KeepClearMeters.Value;
            // A keep-clear monster is backed off from at AlwaysKeepClearMeters.
            float kcDist = NearestKeepClear(out _);
            if (kcDist < monster || (kcDist < float.PositiveInfinity && kcDist < keepClear + TripRetry.BackOffMargin))
            {
                monster = Mathf.Min(monster, kcDist);
                keepClear = Mathf.Max(keepClear, cfg.AlwaysKeepClearMeters.Value);
            }
            float waited = Time.time - _hold.WaitStart;
            bool due = waited >= retryAfter && monster >= keepClear + TripRetry.BackOffMargin;
            bool routeClear = false, otherClear = false;
            if (due) RouteChecks(out routeClear, out otherClear);
            bool brave = cfg.BraveOnJobs.Value;
            var input = new TripHoldInput
            {
                Hurt = _lastHurtAt >= _hold.Since,
                Chased = brave ? CurrentAttacker != null : _fleeUntil > Time.time || Time.time - _chasedAt < ChasedWindowSeconds || AnyChasing(),
                HeadHomeTime = LaunchEnabled && !InFacility && HeadHomeNow(),
                RecallActive = ShipRecall.Active,
                MonsterDistance = monster,
                GiveUpDistance = brave ? 0f : cfg.FleeMeters.Value,
                BackOffDistance = keepClear,
                SecondsWaiting = waited,
                RetryAfterSeconds = retryAfter,
                Retries = _hold.Retries,
                RetryMax = max,
                RouteClear = routeClear,
                OtherDoorClear = otherClear,
            };
            var step = TripRetry.Decide(input, out var why);
            if (first && step != TripHoldStep.GiveUp)
                ModLog.Debug(TripRetry.WaitLine(kind, _hold.Monster, monster, 1, max));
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
                    if (_plan.Mode != TravelMode.Resting && (_hopper == null || !_hopper.IsHopping) && monster >= keepClear + TripRetry.BackOffMargin) _plan.Rest(1f);
                    return true;
                case TripHoldStep.WaitAgain:
                    _hold.Retries++;
                    _hold.WaitStart = Time.time;
                    ModLog.Debug(TripRetry.WaitLine(kind, _hold.Monster, monster, _hold.Retries + 1, max));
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
            if (NearestKeepClear(out var kcWho) < float.PositiveInfinity && (who == null || Flat(kcWho!.transform.position, transform.position) <= Flat(who.transform.position, transform.position))) who = kcWho;
            if (who == null) { _plan.Rest(1f); return; }
            var cands = HopCandidates(round);
            if (TripRetry.PickBackOff(Flat2(transform.position), Flat2(who.transform.position), PlayerSpots(), cands, DistractRoute.SafeMeters, out var spot))
                _plan.SetGoal(spot, false);
            else _plan.Rest(1f);
        }

        private bool AnyChasing()
        {
            foreach (var t in TravelThreats(out _)) if (t.Chasing && !t.Stationary) return true;
            return false;
        }

        /// <summary>The route is clear when the monsters near it can be ignored or gone around.</summary>
        private void RouteChecks(out bool routeClear, out bool otherClear)
        {
            routeClear = !_hold.Goal.HasValue || RouteOpen(_hold.Goal.Value);
            otherClear = false;
            if (InFacility || !_hasFire) return;
            var current = TripOutDoor();
            var other = TripOutDoor(!_tripDoorSwap);
            if (!other.HasValue || (current.HasValue && (other.Value - current.Value).sqrMagnitude < 1f)) return;
            otherClear = RouteOpen(other.Value);
        }

        private bool RouteOpen(Vector3 goal)
        {
            var v = AssessTo(goal, out _);
            return v == DetourVerdict.Clear || v == DetourVerdict.GoAround;
        }

        /// <summary>The longest super jump this slime may make.</summary>
        private float JumpLimit
        {
            get
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                return IsTooBig ? cfg.SuperJumpMaxMetersTooBig.Value : cfg.SuperJumpMaxMeters.Value;
            }
        }

        /// <summary>The other door is a choice only when the slime can jump to it or walk to it. Two slimes may share a door.</summary>
        private bool OtherDoorUsable()
        {
            var cur = TripOutDoor();
            var oth = TripOutDoor(!_tripDoorSwap);
            if (!oth.HasValue) return false;
            if (!cur.HasValue) return true;
            var pos = transform.position;
            var opts = new System.Collections.Generic.List<TripDoorOption>
            {
                new TripDoorOption(0, Flat(pos, cur.Value), NavLength(pos, cur.Value, out _)),
                new TripDoorOption(1, Flat(pos, oth.Value), NavLength(pos, oth.Value, out _)),
            };
            var mode = TripDoor.Pick(opts, JumpLimit, 1, out int id);
            return id == 1 && mode != TripDoorMode.Stage;
        }

        private void Retry(string kind, bool otherDoor)
        {
            var goal = _hold.Goal;
            if (otherDoor && !OtherDoorUsable()) otherDoor = false; // never swap to a door the slime cannot reach
            if (otherDoor)
            {
                _tripDoorSwap = !_tripDoorSwap;
                goal = TripOutDoor();
            }
            ModLog.Debug(TripRetry.RetryLine(kind, otherDoor ? ((Kind == SlimeType.Scout) != (_tripDoorSwap && _hasFire) ? "fire exit" : "main entrance") : ""));
            ClearTripHold(false);
            _sync?.ClearEmotion(SlimeEmotion.Scared);
            // The monster turn-back set a cooldown, and the door timers must not count the wait.
            _cooldownUntil = 0f;
            _toDoorSince = -1f;
            _moveAt = _legSince = Time.time;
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
            ModLog.Debug(TripRetry.GiveUpLine(kind, why, retries));
            ClearTripHold(false);
            _sync?.ClearEmotion(SlimeEmotion.Scared);
            if (_tallyOpen) { _tallyOpen = false; if (_tripCounted) _tripCounted = false; else JobCourage.Tally.Abandon(kind, why.Text()); LogTripEnd(why.Text()); }
            if (why == TripGiveUp.Recall) return; // the recall already pulls the slime back
            _holdGaveUp = true;
            if (GrownHomeInside)
            {
                // It keeps walking to its door. Only the 60 s rule teleports it.
                _mode = Mode.Inside;
                _plan.Rest(0.1f);
                return;
            }
            if (InFacility) { BeginIndoorHome(round, "gave up"); return; }
            _mode = Mode.Returning;
            var g = HomeGoal(round);
            _plan.SetGoal((g.x, g.z), true);
        }
    }
}
