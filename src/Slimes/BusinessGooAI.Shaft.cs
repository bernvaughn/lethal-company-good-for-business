using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A door-size slime crosses between two levels of a mineshaft interior through the elevator shaft. It squeezes in at the
    /// near landing, is hidden for a moment, and squeezes out beside the far door. The car and its buttons are never touched.
    /// </summary>
    public partial class BusinessGooAI
    {
        private enum ShaftPhase { None, In, Hidden, Out, Fly, Column }

        private struct ShaftCross
        {
            public ShaftPhase Phase;
            public float Until, HiddenSince;
            public Vector3 FarColumn, NearColumn, Exit, Start, Final;
            public ShaftLeg Dir;
            public string Why;
            public (float minX, float minZ, float maxX, float maxZ) Bounds;
        }

        private ShaftCross _shaft;
        /// <summary>The slime's exit spot while it crosses, for other slimes picking theirs. Null when it does not cross.</summary>
        internal Vector3? ShaftExitSpot => _shaft.Phase != ShaftPhase.None ? _shaft.Exit : (Vector3?)null;
        /// <summary>A climb too high for the ladder jump asked for the shaft: the level it aims at, until when.</summary>
        private float _shaftForceY, _shaftForceUntil;
        private List<Vector3> _shaftSpots = new List<Vector3>();
        private int _shaftRefusals;
        private readonly List<Behaviour> _shaftHidLights = new List<Behaviour>();
        private readonly List<Renderer> _shaftHidRenderers = new List<Renderer>();
        private readonly List<Collider> _shaftHidColliders = new List<Collider>();

        private static readonly Dictionary<(int, int, int, int, int, int), (float t, bool ok, float m, ShaftLeg leg)> _routeCache =
            new Dictionary<(int, int, int, int, int, int), (float, bool, float, ShaftLeg)>();
        private static int _routeCacheLanding = int.MinValue;

        /// <summary>The route length for a facility trip: the nav path, else the shorter way through the shaft. Without a shaft it is <see cref="NavLength"/>.</summary>
        internal static bool RouteLength(Vector3 from, Vector3 to, out float meters) => RouteLeg(from, to, out meters, out _);

        internal static bool RouteLeg(Vector3 from, Vector3 to, out float meters, out ShaftLeg leg)
        {
            leg = ShaftLeg.Direct;
            if (NavLength(from, to, out meters)) return true;
            leg = ShaftLeg.None;
            if (!MineShaft.TryGet(out var s)) return false;
            if (_routeCacheLanding != SlimeLaunch.LandingId) { _routeCache.Clear(); _routeCacheLanding = SlimeLaunch.LandingId; }
            var key = (Mathf.RoundToInt(from.x), Mathf.RoundToInt(from.y), Mathf.RoundToInt(from.z), Mathf.RoundToInt(to.x), Mathf.RoundToInt(to.y), Mathf.RoundToInt(to.z));
            if (_routeCache.TryGetValue(key, out var hit) && Time.time - hit.t < 2f) { meters = hit.m; leg = hit.leg; return hit.ok; }
            float? Nav(Vector3 a, Vector3 b) => NavLength(a, b, out float l) ? l : (float?)null;
            var pick = ShaftRoute.Choose(null, Nav(from, s.Top), Nav(from, s.Bottom), Nav(s.Top, to), Nav(s.Bottom, to), s.ShaftMeters);
            bool ok = pick.leg == ShaftLeg.Down || pick.leg == ShaftLeg.Up;
            if (_routeCache.Count > 256) _routeCache.Clear();
            _routeCache[key] = (Time.time, ok, pick.meters, pick.leg);
            meters = pick.meters;
            leg = pick.leg;
            return ok;
        }

        /// <summary>
        /// Host only. In the facility, when the goal needs the other level: aim at the near landing, and start the crossing
        /// there. True when the crossing took the tick. <paramref name="to"/> becomes the landing while the slime walks to it.
        /// </summary>
        private bool ShaftLegStep(StartOfRound round, Vector3 pos, ref Vector3 to)
        {
            if (_shaft.Phase != ShaftPhase.None) return true;
            if (!InFacility || IsTooBig || !MineShaft.TryGet(out var s)) return false;
            bool forcedLevel = Time.time < _shaftForceUntil;
            bool routed = RouteLeg(pos, to, out _, out var leg);
            if (!routed || leg == ShaftLeg.None || (forcedLevel && leg == ShaftLeg.Direct && Mathf.Abs(_shaftForceY - pos.y) > GoodForBusinessPlugin.ModConfig.LadderJumpMaxRiseMeters.Value))
            {
                // No nav route, or a climb too high for the ladder jump: a goal on the other level goes through the shaft.
                leg = ShaftRoute.OtherLevelLeg(pos.y, forcedLevel ? _shaftForceY : to.y, s.Top.y, s.Bottom.y, GoodForBusinessPlugin.ModConfig.LadderJumpMaxRiseMeters.Value);
                if (leg == ShaftLeg.None) return false;
            }
            else if (leg != ShaftLeg.Down && leg != ShaftLeg.Up) return false;
            var near = leg == ShaftLeg.Down ? s.Top : s.Bottom;
            if (Flat(pos, near) <= 1.5f && Mathf.Abs(pos.y - near.y) <= 1.5f) return StartShaftCross(round, s, leg, pos, to);
            to = near;
            return false;
        }

        private static bool PlayerWithin(Vector3 p, float meters)
        {
            var players = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            if (players == null) return false;
            foreach (var pl in players)
            {
                if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                if (Mathf.Abs(pl.transform.position.y - p.y) < 3f && Flat(pl.transform.position, p) < meters) return true;
            }
            return false;
        }

        /// <summary>Flat discs of the slimes near the far landing's level, and the exit spots of slimes still crossing. This slime is left out.</summary>
        private List<(float x, float z, float r)> SlimesAtExit(float y)
        {
            var list = new List<(float x, float z, float r)>();
            foreach (var h in SlimeHopper.All)
            {
                if (h == null || h.transform == transform) continue;
                var pos = h.transform.position;
                if (!h.InShaft && Mathf.Abs(pos.y - y) < 3f) list.Add((pos.x, pos.z, h.Radius));
                var other = h.GetComponent<BusinessGooAI>();
                if (other != null && other.ShaftExitSpot is Vector3 e) list.Add((e.x, e.z, h.Radius));
            }
            return list;
        }

        /// <summary>
        /// A free spot beside the far landing when the goal is on the other shaft level, for the indoor last resort. Null when
        /// the goal is on this level or there is no shaft.
        /// </summary>
        private Vector3? ShaftExitFor(Vector3 pos, Vector3 goal, out string level)
        {
            level = "";
            if (!MineShaft.TryGet(out var s)) return null;
            var leg = ShaftRoute.OtherLevelLeg(pos.y, goal.y, s.Top.y, s.Bottom.y, GoodForBusinessPlugin.ModConfig.LadderJumpMaxRiseMeters.Value);
            if (leg == ShaftLeg.None) return null;
            var far = leg == ShaftLeg.Down ? s.Bottom : s.Top;
            level = leg == ShaftLeg.Down ? "lower level" : "upper level";
            float r = _hopper != null ? _hopper.Radius : 0.6f;
            var cands = ShaftRoute.SideCandidates(far.x, far.z, s.CenterX, s.CenterZ, r);
            cands.AddRange(ShaftRoute.RingCandidates(far.x, far.z, r));
            var spots = new List<Vector3>();
            var flat = new List<(float x, float z)>();
            foreach (var c in cands)
            {
                if (!NavMesh.SamplePosition(new Vector3(c.x, far.y, c.z), out var hit, 1.5f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - far.y) > 1.5f) continue;
                spots.Add(hit.position);
                flat.Add((hit.position.x, hit.position.z));
            }
            var players = new List<(float x, float z)>();
            var all = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            if (all != null)
                foreach (var pl in all)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && Mathf.Abs(pl.transform.position.y - far.y) < 3f) players.Add((pl.transform.position.x, pl.transform.position.z));
            int idx = ShaftRoute.PickExit(flat, s.MinX, s.MinZ, s.MaxX, s.MaxZ, r, players, SlimesAtExit(far.y));
            return idx >= 0 ? spots[idx] : (Vector3?)null;
        }

        private bool ExitTaken(Vector3 exit)
        {
            float r = _hopper != null ? _hopper.Radius : 0.6f;
            foreach (var d in SlimesAtExit(exit.y))
            {
                float dx = d.x - exit.x, dz = d.z - exit.z, reach = r + d.r + ShaftRoute.SlimeClearMeters;
                if (dx * dx + dz * dz < reach * reach) return true;
            }
            return PlayerWithin(exit, ShaftRoute.PlayerClearMeters);
        }

        /// <summary>Picks the first saved spot that is free of slimes and players. False when none is.</summary>
        private bool RepickExit()
        {
            float r = _hopper != null ? _hopper.Radius : 0.6f;
            foreach (var spot in _shaftSpots)
            {
                if (ExitTaken(spot)) continue;
                var b = _shaft.Bounds;
                if (ShaftRoute.InFootprint(spot.x, spot.z, b.minX, b.minZ, b.maxX, b.maxZ, r + 0.3f)) continue;
                _shaft.Exit = spot;
                return true;
            }
            return false;
        }

        private bool StartShaftCross(StartOfRound round, ShaftInfo s, ShaftLeg leg, Vector3 pos, Vector3 final)
        {
            bool down = leg == ShaftLeg.Down;
            var nearLand = down ? s.Top : s.Bottom;
            var farLand = down ? s.Bottom : s.Top;
            if (PlayerWithin(nearLand, ShaftRoute.PlayerClearMeters)) { _plan.Rest(0.5f); return true; }
            float r = _hopper != null ? _hopper.Radius : 0.6f;
            var cands = ShaftRoute.SideCandidates(farLand.x, farLand.z, s.CenterX, s.CenterZ, r);
            cands.AddRange(ShaftRoute.RingCandidates(farLand.x, farLand.z, r));
            var spots = new List<Vector3>();
            var flat = new List<(float x, float z)>();
            foreach (var c in cands)
            {
                if (DriveDeadline.Expired) return false;
                if (!NavMesh.SamplePosition(new Vector3(c.x, farLand.y, c.z), out var hit, 1.5f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - farLand.y) > 1.5f) continue;
                spots.Add(hit.position);
                flat.Add((hit.position.x, hit.position.z));
            }
            var players = new List<(float x, float z)>();
            var all = round.allPlayerScripts;
            if (all != null)
                foreach (var pl in all)
                    if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && Mathf.Abs(pl.transform.position.y - farLand.y) < 3f) players.Add((pl.transform.position.x, pl.transform.position.z));
            var slimes = SlimesAtExit(farLand.y);
            int idx = ShaftRoute.PickExit(flat, s.MinX, s.MinZ, s.MaxX, s.MaxZ, r, players, slimes);
            if (idx < 0)
            {
                ModLog.DebugEvery($"Slime shaft crossing refused ({Kind}): no free exit beside the far door.");
                _plan.Rest(1f);
                if (++_shaftRefusals >= 5) { _shaftRefusals = 0; IndoorStalled(round, true); }
                return true;
            }
            _shaftRefusals = 0;
            var ship = round.elevatorTransform;
            if (ship == null || _hopper == null || _hopper.IsHopping) return false;
            var nearColumn = new Vector3(s.CenterX, nearLand.y, s.CenterZ);
            _shaft = new ShaftCross
            {
                Phase = ShaftPhase.In,
                Until = Time.time + 1f,
                FarColumn = new Vector3(s.CenterX, farLand.y, s.CenterZ),
                NearColumn = nearColumn,
                Exit = spots[idx],
                Bounds = (s.MinX, s.MinZ, s.MaxX, s.MaxZ),
                Start = pos,
                Final = final,
                Dir = leg,
                Why = LadderGoalName(),
            };
            _shaftSpots = spots;
            _ladderStall.Reset();
            _ladderTries.Reset();
            _stuck.NoteHop();
            _plan.HopStarted();
            if (SuperJumpOn && _sync != null && TryStartShaftFlight(round, pos, nearColumn, down)) return true;
            PlayEject(false);
            ShaftHopClientRpc(ship.InverseTransformPoint(pos), ship.InverseTransformPoint(nearColumn));
            return true;
        }

        /// <summary>Host only. Sends the super jump flight through the shaft. False (nothing changed) when it cannot start.</summary>
        private bool TryStartShaftFlight(StartOfRound round, Vector3 pos, Vector3 nearColumn, bool down)
        {
            try
            {
                var far = _shaft.FarColumn;
                var charge = ChargeFor(round, Mathf.Abs(far.y - nearColumn.y), false);
                var legs = ShaftJump.Durations((pos.x, pos.y, pos.z), (nearColumn.x, nearColumn.y, nearColumn.z), (far.x, far.y, far.z));
                float hz = SuperJumpBoing.BaseHz(SizeStage.Value, MaxSizeStage());
                ShaftJumpClientRpc(pos, far, nearColumn, charge.Seconds, hz, charge.Strength, down);
                _shaft.Phase = ShaftPhase.Fly;
                _shaft.Until = Time.time + charge.Seconds + ShaftJump.Total(legs) + 0.5f;
                return true;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.TryStartShaftFlight", faultEx, this);
                return false;
            }
        }

        /// <summary>Every peer. The super jump through the shaft: wind-up, hop into the column, rise or fall, landing squash.</summary>
        [ClientRpc]
        private void ShaftJumpClientRpc(Vector3 from, Vector3 to, Vector3 nearColumn, float windUp, float hz, float strength, bool down)
        {
            try
            {
                _boingHz = hz;
                SlimeLaunch.Begin(_sync!, this, from, to, 0f, 0f, 0f, true, false, nearColumn, default, windUp, true, strength, true, true, down);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.ShaftJumpClientRpc", faultEx, this);
            }
        }

        /// <summary>Host only, every frame.</summary>
        private void ShaftTick(StartOfRound round)
        {
            if (_shaft.Phase == ShaftPhase.None) return;
            var ship = round.elevatorTransform;
            if (ship == null || isEnemyDead || Captured)
            {
                if (_shaft.Phase != ShaftPhase.In && ship != null) ShaftHideClientRpc(false, ship.InverseTransformPoint(_shaft.Exit));
                _shaft = default;
                return;
            }
            if (Time.time < _shaft.Until) return;
            switch (_shaft.Phase)
            {
                case ShaftPhase.In:
                    _shaft.Phase = ShaftPhase.Hidden;
                    _shaft.HiddenSince = Time.time;
                    _shaft.Until = Time.time + ShaftRoute.PauseSeconds;
                    ShaftHideClientRpc(true, ship.InverseTransformPoint(_shaft.FarColumn));
                    break;
                case ShaftPhase.Fly:
                    // Settle every peer at the far column, even when a flight was cancelled or missed.
                    ShaftHideClientRpc(false, ship.InverseTransformPoint(_shaft.FarColumn));
                    _shaft.Phase = ShaftPhase.Column;
                    _shaft.HiddenSince = Time.time;
                    _shaft.Until = Time.time;
                    break;
                case ShaftPhase.Column:
                case ShaftPhase.Hidden:
                    // Never pop out onto a player: wait up to 5 s.
                    if (ExitTaken(_shaft.Exit) && Time.time - _shaft.HiddenSince < 5f)
                    {
                        // Another slime or a player stands on the spot: take the next free one, else wait.
                        if (RepickExit()) { _shaft.Until = Time.time + 0.1f; break; }
                        _shaft.Until = Time.time + 0.5f;
                        break;
                    }
                    bool wasHidden = _shaft.Phase == ShaftPhase.Hidden;
                    _shaft.Phase = ShaftPhase.Out;
                    _shaft.Until = Time.time + 1f;
                    if (wasHidden) ShaftHideClientRpc(false, ship.InverseTransformPoint(_shaft.FarColumn));
                    PlayLaunchPop();
                    ShaftHopClientRpc(ship.InverseTransformPoint(_shaft.FarColumn), ship.InverseTransformPoint(_shaft.Exit));
                    break;
                case ShaftPhase.Out:
                {
                    var done = _shaft;
                    _shaft = default;
                    ModLog.Debug(ShaftRoute.CrossLine(Kind.ToString(), done.Dir == ShaftLeg.Down ? "down" : "up", done.Why,
                        (done.Start.x, done.Start.y, done.Start.z), (done.Exit.x, done.Exit.y, done.Exit.z)));
                    _indoorFailures = 0;
                    _lastResorts.Clear();
                    _ladderStall.Reset();
                    _ladderTries.Reset();
                    _shaftForceUntil = 0f;
                    SetGoal3(done.Final, false);
                    _plan.Rest(0.1f);
                    break;
                }
            }
        }

        /// <summary>Host only. A climb whose foot or top lies in the shaft column is the elevator link, not a ladder.</summary>
        private bool ShaftOwnsClimb(Vector3 foot, Vector3 top)
        {
            if (!InFacility || IsTooBig || !MineShaft.TryGet(out var s)) return false;
            if (!s.InColumn(foot, 1f) && !s.InColumn(top, 1f)) return false;
            ModLog.DebugEvery(ShaftRoute.SkippedLine(Kind.ToString()));
            return true;
        }

        [ClientRpc]
        private void ShaftHopClientRpc(Vector3 fromLocal, Vector3 toLocal)
        {
            try
            {
                SlimeLaunch.Cancel(_sync);
                var round = StartOfRound.Instance;
                if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                    transform.SetParent(round.elevatorTransform, true);
                if (_hopper != null) _hopper.PlayScripted(fromLocal, toLocal, true);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.ShaftHopClientRpc", faultEx, this);
            }
        }

        /// <summary>Every peer. Hides the body (shapes, light, colliders) at a ship-local point, or shows it there again.</summary>
        [ClientRpc]
        private void ShaftHideClientRpc(bool hide, Vector3 atLocal)
        {
            try
            {
                if (!hide) SlimeLaunch.Cancel(_sync);
                var round = StartOfRound.Instance;
                if (round != null && round.elevatorTransform != null && transform.parent != round.elevatorTransform)
                    transform.SetParent(round.elevatorTransform, true);
                transform.localPosition = atLocal;
                serverPosition = transform.position;
                if (hide)
                {
                    _shaftHidRenderers.Clear();
                    _shaftHidLights.Clear();
                    _shaftHidColliders.Clear();
                    foreach (var r in GetComponentsInChildren<Renderer>(false)) if (r.enabled) { r.enabled = false; _shaftHidRenderers.Add(r); }
                    foreach (var l in GetComponentsInChildren<Light>(false)) if (l.enabled) { l.enabled = false; _shaftHidLights.Add(l); }
                    foreach (var c in GetComponentsInChildren<Collider>(false)) if (c.enabled) { c.enabled = false; _shaftHidColliders.Add(c); }
                    return;
                }
                foreach (var r in _shaftHidRenderers) if (r != null) r.enabled = true;
                foreach (var l in _shaftHidLights) if (l != null) l.enabled = true;
                foreach (var c in _shaftHidColliders) if (c != null) c.enabled = true;
                _shaftHidRenderers.Clear();
                _shaftHidLights.Clear();
                _shaftHidColliders.Clear();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.ShaftHideClientRpc", faultEx, this);
            }
        }
    }
}
