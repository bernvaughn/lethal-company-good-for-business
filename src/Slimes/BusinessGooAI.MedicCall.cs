using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Medic Slime goes to a badly hurt player outside, by super jump when the player is far. The player still presses E for a bite. A hurt player inside is the shared player trip (<see cref="PlayerInsideTrip"/>).</summary>
    public partial class BusinessGooAI
    {
        internal static readonly ClaimBook<PlayerControllerB> MedicClaims = new ClaimBook<PlayerControllerB>();
        private PlayerControllerB? _medicPlayer;
        private float _medicNextPick;
        private float _medicBesideSince = -1f;
        private float _medicStuckLogAt;

        private void ClearMedicCall(string? why)
        {
            if (_medicPlayer == null) return;
            if (why != null && DebugOn) ModLog.Debug($"Medic Slime ({SizeText()}) done: {why}.");
            MedicClaims.Release(GetInstanceID(), _medicPlayer);
            _medicPlayer = null;
            _medicBesideSince = -1f;
            if (_mode == Mode.Out) { _mode = IsTooBig ? Mode.Idle : Mode.Returning; _plan.Rest(1f); }
        }

        private bool MedicCanBite(PlayerControllerB p)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            int step = MedicBites.HealthStep(SlimeHealth.ForStage(SlimeHealth.Parse(Configuration.SessionSettings.Get(cfg.GrownSlimeHealthPerSizeStage)), 0), Configuration.SessionSettings.Get(cfg.MedicBiteSteps));
            var v = MedicBites.Check(SlimeType.Medic, true, (int)Mathf.Floor(enemyHP + 0.001f), step, p.health, MedicBites.MaxPlayerHealth, p.isPlayerDead);
            return v != BiteVerdict.TooSmall;
        }

        /// <summary>Walk goal beside the player, never on top. Called from the goal picker while the job runs.</summary>
        private void MedicGoal()
        {
            if (_medicPlayer == null) { _plan.Rest(1f); return; }
            var p = _medicPlayer.transform.position;
            if (Flat(transform.position, p) <= RescueRoute.ArriveRadius + TargetRadius) { _plan.Rest(RestSeconds()); return; }
            if (InFacility) SetGoal3(p, false);
            else _plan.SetGoal((p.x, p.z), false);
        }

        /// <summary>Host only. True while the Medic call runs, so the normal wander rules skip this tick.</summary>
        private bool RunMedicCall(StartOfRound round, bool jobsOff)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (_pt.Active) return RunPlayerTrip(round, jobsOff);
            bool can = cfg.GoesToHurtPlayers.Value && !jobsOff && _sync != null && _sync.Grown.Value && round.shipHasLanded && !round.hangarDoorsClosed
                && !ShipRecall.Active && !InFacility && !IsAway && !isEnemyDead;
            if (!can) { ClearMedicCall(_medicPlayer != null ? "the Medic cannot go now" : null); return false; }
            int level = cfg.HurtPlayerHealth.Value;
            int me = GetInstanceID();
            if (_medicPlayer == null)
            {
                if (Time.time < _medicNextPick) return false;
                _medicNextPick = Time.time + 1f;
                var list = new List<MedicPlayer>();
                var idx = new List<PlayerControllerB>();
                foreach (var p in round.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInsideFactory || p.health >= level) continue;
                    float straight = Flat(transform.position, p.transform.position);
                    float route = straight;
                    if (straight > cfg.SuperJumpMinMeters.Value && NavLength(transform.position, p.transform.position, out var len)) route = len;
                    list.Add(new MedicPlayer
                    {
                        Health = p.health, Alive = true, Inside = false, Route = route, Straight = straight,
                        Claimed = MedicClaims.HolderOf(p) is int h && h != 0 && h != me, TooSmall = !MedicCanBite(p),
                    });
                    idx.Add(p);
                }
                float range = IsTooBig ? cfg.HurtPlayerRangeMetersTooBig.Value : cfg.HurtPlayerRangeMeters.Value;
                int pick = MedicCall.Pick(list, level, range, JumpReach);
                if (pick < 0) return TryStartDoorWait(round);
                if (!MedicClaims.TryClaim(me, idx[pick])) return false;
                _medicPlayer = idx[pick];
                _medicBesideSince = -1f;
                if (DebugOn) ModLog.Debug($"Medic Slime ({SizeText()}) goes to {_medicPlayer.playerUsername} ({_medicPlayer.health} health, {list[pick].Straight:0} m).");
            }
            var target = _medicPlayer;
            if (target == null) return false;
            var pos = target.transform.position;
            float dist = Flat(transform.position, pos);
            bool beside = dist <= RescueRoute.ArriveRadius + TargetRadius;
            if (beside && _medicBesideSince < 0f) _medicBesideSince = Time.time;
            if (!beside) _medicBesideSince = -1f;
            var step = MedicCall.Decide(new MedicInput
            {
                HasTarget = true,
                Alive = target.isPlayerControlled && !target.isPlayerDead,
                Inside = target.isInsideFactory,
                Health = target.health,
                Level = level,
                TooSmall = !MedicCanBite(target),
                Beside = beside,
                SecondsBeside = _medicBesideSince < 0f ? 0f : Time.time - _medicBesideSince,
                StayBesideSeconds = cfg.StayBesideSeconds.Value,
            });
            switch (step)
            {
                case MedicStep.Done:
                    ClearMedicCall(!target.isPlayerControlled || target.isPlayerDead ? "the player is gone" : target.isInsideFactory ? "the player went inside"
                        : target.health >= level ? $"{target.playerUsername} is at {target.health} health" : beside ? "the stay time passed" : "the Medic can give no more bites");
                    return false;
                case MedicStep.Wait:
                    _mode = Mode.Out;
                    if (_plan.Mode != TravelMode.Resting) _plan.Rest(1f);
                    _sync?.HostCasinoFace(pos, 3f);
                    return true;
                default:
                    if (_mode != Mode.Out) { _mode = Mode.Out; _plan.Rest(1f); return true; }
                    if (dist > cfg.SuperJumpMinMeters.Value && GoFast(round, pos, HelperJump.Reason("heal", target.playerUsername)) is string stuck)
                    {
                        if (Time.time >= _medicStuckLogAt) { _medicStuckLogAt = Time.time + 10f; ModLog.Debug($"Medic Slime cannot set off: {stuck}."); }
                    }
                    return true;
            }
        }
    }
}
