using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A slime on a job is afraid only of a monster that is after it. When one targets it, or just hit it, the slime runs
    /// away but keeps its job and its load, then goes back to the job. The rules are in <see cref="JobCourage"/>.
    /// </summary>
    public partial class BusinessGooAI
    {
        private struct JobFleeState
        {
            public bool Active;
            public EnemyAI? Monster;
            public float Since, OutOfReachSince, NextMove;
            public int Count;
        }

        private JobFleeState _jf;
        /// <summary>Monsters this slime already logged as ignored on this trip.</summary>
        private readonly HashSet<int> _ignored = new HashSet<int>();

        internal bool JobFleeActive => _jf.Active;

        /// <summary>A hunting dog heard this slime or a monster just hit it.</summary>
        private EnemyAI? CurrentAttacker => DogBites.TargetOf(this) ?? RecentHitter();
        internal bool TargetedNow => CurrentAttacker != null;

        /// <summary>True while the slime is on a job: a run, a trip, or the way to or from the facility. A slime heading home is not.</summary>
        private bool OnJobNow(StartOfRound round, bool homeNow)
        {
            if (homeNow || HeldByOther || IsFloating || ShipRecall.Active) return false;
            if ((Porter != null && Porter.Active) || (Scav != null && Scav.Active) || (Casino != null && Casino.Active)) return true;
            if (InFacility || _mode == Mode.ToDoor || _mode == Mode.Inside || _pt.Active) return true;
            var g = CurrentGoal(round, false);
            return g == WanderGoal.Facility || g == WanderGoal.Trip;
        }

        private string JobName()
        {
            if (Porter != null && Porter.Active) return "Porter run";
            if (Scav != null && Scav.Active) return "Scavenger trip";
            if (InFacility) return "facility trip";
            return "trip";
        }

        private bool _tallyOpen;
        /// <summary>The trip is already counted (a Scout that reached the main entrance). The end of the trip does not count it again.</summary>
        private bool _tripCounted;

        /// <summary>The Scout, Lantern and Rescue trips: counted from the first step out to being aboard again. Porter and Scavenger count in their runners.</summary>
        private void TallyTrip(bool inShip)
        {
            CheckFacilityLanding();
            if (InFacility) { if (_insideSince < 0f) _insideSince = Time.time; }
            else _insideSince = -1f;
            if (Kind == SlimeType.Porter || Kind == SlimeType.Forager || Kind == SlimeType.Scavenger || Kind == SlimeType.Casino || Kind == SlimeType.Distraction) return;
            if (!_tallyOpen)
            {
                if (!inShip && !IsTooBig && (_mode == Mode.ToDoor || InFacility))
                {
                    _tallyOpen = true;
                    _tripCounted = false;
                    _tripStartAt = Time.time;
                    _tripEntered = InFacility;
                    _tripWhy = null;
                    JobCourage.Tally.Start(Kind.ToString());
                }
                return;
            }
            if (InFacility) _tripEntered = true;
            if (!inShip) return;
            _tallyOpen = false;
            EndScoutTripClaims();
            if (_tripCounted) { _tripCounted = false; LogTripEnd(ShipRecall.Active ? TripEndReason.Recall.Text() : (_tripWhy ?? TripEndReason.Aboard.Text())); return; }
            if (ShipRecall.Active) { JobCourage.Tally.Abandon(Kind.ToString(), TripGiveUp.Recall.Text()); LogTripEnd(TripEndReason.Recall.Text()); }
            else { JobCourage.Tally.Finish(Kind.ToString()); LogTripEnd(_tripWhy ?? TripEndReason.Aboard.Text()); }
        }

        private static string MonsterName(EnemyAI? m) => m != null && m.enemyType != null ? m.enemyType.enemyName : "monster";

        /// <summary>The job ends or the slime is aboard again: the next trip logs its monsters afresh.</summary>
        private void ResetJobCourage()
        {
            _ignored.Clear();
            _jf.Count = 0;
        }

        /// <summary>Logs a monster that the slime ignores. Once per monster per trip, and only when it is within the old turn-back distance.</summary>
        private void NoteIgnored(EnemyAI? who, float distance, float turnBack)
        {
            if (who == null || distance >= turnBack) return;
            if (IsKeepClear(who, new ThreatSets(GoodForBusinessPlugin.ModConfig))) return; // gone around, never "ignored"
            if (!_ignored.Add(who.GetInstanceID())) return;
            ModLog.Debug(JobCourage.IgnoreLine(MonsterName(who), Kind.ToString(), distance));
        }

        /// <summary>Starts a flee that keeps the job. Gives the trip up after RetryMax flees. Check <see cref="JobFleeActive"/> afterwards.</summary>
        private void BeginJobFlee(StartOfRound round, EnemyAI? from, bool hit = false)
        {
            if (_jf.Active) return;
            if (DistractActive) EndDistraction(hit ? "the slime is hit" : "the slime flees");
            var cfg = GoodForBusinessPlugin.ModConfig;
            string kind = Kind.ToString();
            from ??= NearestMonster(40f, true);
            _jf.Count++;
            if (_jf.Count > cfg.RetryMax.Value)
            {
                int n = _jf.Count;
                _jf.Count = 0;
                GiveUpTrip(round, kind, TripGiveUp.Chased, n);
                return;
            }
            Porter?.OnFlee();
            _jf.Active = true;
            _jf.Monster = from;
            _jf.Since = Time.time;
            _jf.OutOfReachSince = -1f;
            _jf.NextMove = 0f;
            if (_hold.Active) ClearTripHold(false);
            ModLog.DebugEvery(JobCourage.FleeLine(MonsterName(from), kind, hit ? "hit" : "targeted"));
        }

        /// <summary>Returns true while the flee owns the tick. It goes back to the job when the monster let go.</summary>
        private bool TickJobFlee(StartOfRound round, EnemyAI? target, bool hit)
        {
            if (!_jf.Active) return false;
            if (ShipRecall.Active || Captured || isEnemyDead) { _jf.Active = false; return false; }
            float now = Time.time;
            if (target != null) _jf.Monster = target;
            var m = _jf.Monster;
            if (m != null && m.isEnemyDead) m = _jf.Monster = null;
            bool targeted = target != null || hit;
            float dist = m != null ? Vector3.Distance(Flat3(m.transform.position), Flat3(transform.position)) : float.PositiveInfinity;
            float reach = SlimeCombat.Reach(m != null && m.enemyType != null ? m.enemyType.enemyName : null);
            if (targeted || dist <= reach * JobCourage.OutOfReachFactor) _jf.OutOfReachSince = -1f;
            else if (_jf.OutOfReachSince < 0f) _jf.OutOfReachSince = now;
            float outSecs = _jf.OutOfReachSince >= 0f ? now - _jf.OutOfReachSince : 0f;
            if (JobCourage.Resume(targeted, outSecs, now - _jf.Since))
            {
                _jf.Active = false;
                ModLog.Debug(JobCourage.ResumeLine(Kind.ToString(), JobName()));
                _sync?.ClearEmotion(SlimeEmotion.Scared);
                // The run clocks and door timers must not count the flee.
                _cooldownUntil = 0f;
                _toDoorSince = -1f;
                _moveAt = _legSince = now;
                _movePos = transform.position;
                _plan.Rest(0.1f);
                return false;
            }
            _sync?.SetEmotion(SlimeEmotion.Scared, SlimeCombat.ScaredRefreshSeconds);
            if (now >= _jf.NextMove && (_hopper == null || !_hopper.IsHopping))
            {
                _jf.NextMove = now + 1.5f;
                RunAwayFrom(round, m != null ? m.transform.position : transform.position);
            }
            return true;
        }

        private static Vector3 Flat3(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Sets a fast goal away from a point. Does not touch the job, the load or the mode.</summary>
        private void RunAwayFrom(StartOfRound round, Vector3 from)
        {
            if (InFacility)
            {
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
            var cands = HopCandidates(round);
            if (TripRetry.PickBackOff(Flat2(transform.position), Flat2(from), PlayerSpots(), cands, DistractRoute.SafeMeters, out var spot))
                _plan.SetGoal(spot, false, fast: true);
        }

        /// <summary>
        /// Host only. A monster hit this slime, targeted or not: it moves at least FleeMeters away from the monster, any size,
        /// on the ground. A monster on the keep-clear list is left behind outside its circle when a spot allows.
        /// </summary>
        private void StepAwayFromHit(StartOfRound round, EnemyAI attacker)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            Scav?.OnFlee();
            _fleeUntil = Time.time + SlimeCombat.FleeSeconds;
            _mode = Mode.Idle;
            _nextRoll = Mathf.Max(_nextRoll, _fleeUntil);
            _sync?.SetEmotion(SlimeEmotion.Scared);
            ModLog.Debug(JobCourage.FleeLine(MonsterName(attacker), Kind.ToString(), "hit"));
            if (IsAboard(round) && !IsTooBig) { Flee(attacker.transform.position); return; } // aboard: run inside the ship, as before
            float ring = Mathf.Max(cfg.FleeMeters.Value, DistractRoute.HopRing) + 1f;
            var cands = HopCandidates(round, ring);
            var from = Flat2(attacker.transform.position);
            cands = cands.FindAll(c => MonsterDistance(c, from) >= cfg.FleeMeters.Value);
            if (IsKeepClear(attacker, new ThreatSets(cfg)))
                cands = LaunchSpots.AvoidCircles(cands, new List<((float x, float z) c, float r)> { (from, Mathf.Max(cfg.KeepClearMeters.Value, cfg.AlwaysKeepClearMeters.Value)) });
            if (TripRetry.PickBackOff(Flat2(transform.position), from, PlayerSpots(), cands, DistractRoute.SafeMeters, out var spot))
                _plan.SetGoal(spot, false, fast: true);
        }

        private static float MonsterDistance((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Walkable spots one hop ring away, outside the ship hull.</summary>
        private List<(float x, float z)> HopCandidates(StartOfRound round, float ring = -1f)
        {
            if (ring < 0f) ring = DistractRoute.HopRing;
            var cands = new List<(float x, float z)>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2f / 12f;
                var p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring;
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(hit.position)) continue;
                if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(hit.position)) continue;
                if (!InFacility && ShipHullBox.Distance(round, hit.position) < 1f) continue;
                cands.Add(Flat2(hit.position));
            }
            return cands;
        }
    }
}
