using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A narrow nav mesh corridor with a drop on both sides (a bridge, a catwalk). A slime never steps onto one: it stops on open
    /// ground before the strip and super jumps to open ground past it, out and home. A strip beyond its range is not tried.
    /// A slime found on a strip is jumped to the nearer end. Every retry runs on a timer, never per frame. Host only.
    /// </summary>
    public partial class BusinessGooAI
    {
        private List<FoundStrip> _strips = new List<FoundStrip>();
        private int _stripScanLanding = -1;
        private Vector3 _stripScanPos;
        private Vector3 _stripScanTo;
        private int _bridgeStateLanding = -1;
        private readonly BridgeRetry _bridgeRetry = new BridgeRetry();
        private readonly BridgeRetry _offBridgeRetry = new BridgeRetry();
        /// <summary>Strips this slime does not cross this landing (out of range, or no clear arc after the tries), by start cell.</summary>
        private readonly HashSet<(int, int)> _bridgeBlocked = new HashSet<(int, int)>();
        private readonly HashSet<(int, int, int)> _bridgeLogged = new HashSet<(int, int, int)>();
        private float _offBridgeAt;
        private const float MinBridgeRest = 3f;

        private enum BridgeStepResult { None, Clamp, Handled }

        private void ResetBridgeState()
        {
            if (_bridgeStateLanding == SlimeLaunch.LandingId) return;
            _bridgeStateLanding = SlimeLaunch.LandingId;
            _bridgeRetry.Clear();
            _offBridgeRetry.Clear();
            _bridgeBlocked.Clear();
            _bridgeLogged.Clear();
        }

        private bool LogBridgeOnce(FoundStrip s, int what) => _bridgeLogged.Add((s.Cell.x, s.Cell.z, what));

        /// <summary>
        /// Looks for a strip ahead on the nav mesh route. Clamp: hopGoal is the launch point, so the next hop never reaches the deck.
        /// Handled: the slime jumped, waits, or gave up on the strip, so this tick is done. None: no strip is near.
        /// </summary>
        private BridgeStepResult BridgeStep(StartOfRound round, Vector3 pos, Vector3 to, float maxHop, bool outside, out Vector3 hopGoal)
        {
            hopGoal = pos;
            if (!outside || InFacility) return BridgeStepResult.None;
            ResetBridgeState();
            if (_stripScanLanding != SlimeLaunch.LandingId || Flat(to, _stripScanTo) > 1f || Flat(pos, _stripScanPos) > 8f)
            {
                _stripScanLanding = SlimeLaunch.LandingId;
                _stripScanPos = pos;
                _stripScanTo = to;
                _strips.Clear();
                var corners = NavCorners3(pos, to, out _);
                if (corners != null && corners.Count >= 2)
                {
                    _strips = BridgeStrips.Scan(corners, out int dead, out string? note);
                    BridgeStrips.NoteScan(note);
                    BridgeStrips.NoteKept(_strips, dead, BodyRadius);
                }
            }
            if (_strips.Count == 0) return BridgeStepResult.None;
            var onNow = BridgeStrips.On(pos);
            if (onNow != null) { OffBridge(round, onNow); return BridgeStepResult.Handled; }
            float r = BodyRadius;
            var s = _strips[0];
            var strip = s.Strip;
            if (_bridgeBlocked.Contains(s.Cell)) return BridgeUnreachable(s, "");
            float span = BridgeJump.Span(strip, r);
            float reach = BridgeReach;
            var launch = BridgeJump.LaunchPoint(strip, r);
            var launchV = new Vector3(launch.x, launch.y, launch.z);
            bool near = Flat(pos, launchV) <= 2f * maxHop + BridgeJump.AtLaunchRadius + r;
            bool atLaunch = BridgeJump.AtLaunch((pos.x, pos.y, pos.z), strip, r);
            var act = BridgeJump.Decide(span, reach, atLaunch);
            if (act == BridgeAction.OutOfRange)
            {
                _bridgeBlocked.Add(s.Cell);
                string limit = reach > 0f ? "" : " (this slime never super jumps now)";
                string line = BridgeJump.OutOfRangeLine(Kind.ToString(), s.Kind, s.Id, span, reach, BridgeInstead()) + limit;
                return BridgeUnreachable(s, line);
            }
            if (!near) return BridgeStepResult.None; // far from the strip: the route hop brings it there, the hop guard keeps it off the deck
            if (act == BridgeAction.WalkToLaunch)
            {
                hopGoal = launchV;
                return BridgeStepResult.Clamp;
            }
            return CrossBridge(round, pos, s, reach);
        }

        /// <summary>What the slime does when it cannot cross, for the log line.</summary>
        private string BridgeInstead() => _mode == Mode.Returning ? "it waits for the take-off flight home" : "it picks another goal on its own side";

        private float BridgeReach => BridgeJump.Reach(IsTooBig ? SuperJumpSize.TooBig : SuperJumpSize.Grown,
            JumpReach, GoodForBusinessPlugin.ModConfig.SuperJumpBridgeMaxMeters.Value);

        private BridgeStepResult CrossBridge(StartOfRound round, Vector3 pos, FoundStrip s, float reach)
        {
            var key = s.Cell;
            if (!_bridgeRetry.Ready(key, Time.time)) { _plan.Rest(Mathf.Max(0.5f, BridgeRetry.RetrySeconds * 0.5f)); return BridgeStepResult.Handled; }
            float r = BodyRadius;
            var c = BridgeJump.LandingCentre(s.Strip, r);
            var ring = BridgeJump.LandingRing(s.Strip, r);
            bool ok = TrySuperJump(round, new Vector3(c.x, c.y, c.z), "crossing a bridge", true, false, ring, maxMeters: reach);
            if (ok)
            {
                var landed = _launchTo ?? new Vector3(c.x, c.y, c.z);
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeJump.CrossLine(Kind.ToString(), SizeStage.Value, s.Kind, s.Id, Flat(pos, landed), (landed.x, landed.y, landed.z)));
                return BridgeStepResult.Handled;
            }
            string why = _superJumpWhy;
            // A wait, not a failure: the cooldown, a monster at the slime, or another slime in the way.
            if (why == SuperJumpRules.Reason(SuperJumpGo.Cooldown) || why == SuperJumpRules.Reason(SuperJumpGo.UnderAttack) || why == "")
            {
                _plan.Rest(Mathf.Max(1f, SuperJumpCooldown.RetrySeconds));
                return BridgeStepResult.Handled;
            }
            if (_bridgeRetry.Failed(key, Time.time))
            {
                _bridgeBlocked.Add(key);
                return BridgeUnreachable(s, BridgeJump.NoArcLine(Kind.ToString(), s.Kind, s.Id, why, BridgeInstead()));
            }
            _plan.Rest(BridgeRetry.RetrySeconds);
            return BridgeStepResult.Handled;
        }

        /// <summary>
        /// The slime does not cross this strip. Logs once. On its own side it drops the goal and rests; on the far side it waits for
        /// the take-off flight (it never gets "stays home this landing", and never takes the stall fallback).
        /// </summary>
        private BridgeStepResult BridgeUnreachable(FoundStrip s, string line)
        {
            if (line.Length > 0 && LogBridgeOnce(s, 1)) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + line);
            if (_mode == Mode.Out || _mode == Mode.ToDoor)
            {
                _mode = Mode.Idle;
                _toDoorSince = -1f;
                _cooldownUntil = Time.time + UnityEngine.Random.Range(SlimeWander.CooldownMin, SlimeWander.CooldownMax);
            }
            _plan.Rest(Mathf.Max(RestSeconds(), MinBridgeRest));
            return BridgeStepResult.Handled;
        }

        /// <summary>A slime on a strip jumps to the nearer end at once. Tries repeat on a timer and give up after the cap, logged once.</summary>
        private void OffBridge(StartOfRound round, FoundStrip s)
        {
            var key = s.Cell;
            if (!_offBridgeRetry.Ready(key, Time.time)) { _plan.Rest(1f); return; }
            var pos = transform.position;
            float r = BodyRadius;
            var end = BridgeJump.NearerEnd((pos.x, pos.z), s.Strip);
            var c = end == BridgeEnd.Launch ? BridgeJump.LaunchPoint(s.Strip, r) : BridgeJump.LandingCentre(s.Strip, r);
            var ring = end == BridgeEnd.Launch ? BridgeJump.LaunchRing(s.Strip, r) : BridgeJump.LandingRing(s.Strip, r);
            if (LogBridgeOnce(s, 2)) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeJump.OffBridgeLine(Kind.ToString(), s.Kind, s.Id, end));
            if (TrySuperJump(round, new Vector3(c.x, c.y, c.z), "off a bridge", true, false, ring, forced: true, maxMeters: BridgeReach)) return;
            if (_offBridgeRetry.Failed(key, Time.time) && LogBridgeOnce(s, 3))
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeJump.NoArcLine(Kind.ToString(), s.Kind, s.Id, "cannot jump off: " + _superJumpWhy, "it stays until take-off"));
            _plan.Rest(BridgeRetry.RetrySeconds);
        }

        /// <summary>
        /// Host only. Once a second: a slime that stands on a known strip for any reason (knocked, fed, spawned there) is jumped off.
        /// The tick is a timer, and a failed try waits RetrySeconds, so nothing here runs every frame.
        /// </summary>
        private void OffBridgeTick()
        {
            if (Time.time < _offBridgeAt) return;
            _offBridgeAt = Time.time + 1f;
            if (!IsServer || InFacility || IsAway || Captured || isEnemyDead || IsFloating || _hopper == null || _hopper.IsHopping || SlimeLaunch.IsLaunching(_sync)) return;
            if (_travelJump && Time.time < _travelUntil) return;
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null || IsAboard(round)) return;
            ResetBridgeState();
            var s = BridgeStrips.On(transform.position);
            if (s != null) OffBridge(round, s);
        }

        /// <summary>The next hop goal lies on a known strip: no hop goes there. The slime rests and tries again on the timer.</summary>
        private bool HopGoalOnBridge(Vector3 hopGoal)
        {
            if (!BridgeStrips.IsOnAny(hopGoal)) return false;
            _plan.Rest(Mathf.Max(RestSeconds(), 1f));
            return true;
        }
    }
}
