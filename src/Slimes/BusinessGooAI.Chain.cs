using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A too-big slime rides in a chain under the ship at take-off and landing. The host writes the state in int and float
    /// network variables. Every peer draws the pose from that state, the server clock and the ship, so it is a view.
    /// </summary>
    public partial class BusinessGooAI
    {
        internal const int ChainWaiting = 1, ChainJoining = 2, ChainLinked = 3, ChainGathering = 5;

        /// <summary>0 none, 1 waiting on the ground, 2 flying to its link, 3 linked, 5 gathering from its orbit.</summary>
        public readonly NetworkVariable<int> ChainState = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<float> ChainDepth = OrbitVar();
        public readonly NetworkVariable<float> ChainStart = OrbitVar();
        public readonly NetworkVariable<float> ChainDuration = OrbitVar();
        /// <summary>The world spot a waiting or joining slime starts from.</summary>
        public readonly NetworkVariable<float> ChainFromX = OrbitVar();
        public readonly NetworkVariable<float> ChainFromY = OrbitVar();
        public readonly NetworkVariable<float> ChainFromZ = OrbitVar();
        public readonly NetworkVariable<float> OrbitTilt = OrbitVar();
        public readonly NetworkVariable<float> OrbitTiltYaw = OrbitVar();
        /// <summary>Signed angular speed of the shell orbit. Zero means the old ring formula.</summary>
        public readonly NetworkVariable<float> OrbitSpeed = OrbitVar();
        /// <summary>Elevation of the first leg of the drift (0 is flat).</summary>
        public readonly NetworkVariable<float> OrbitOutPitch = OrbitVar();

        internal bool InChain => ChainState.Value != 0;
        internal bool OnShell => ChainState.Value == 0 && OrbitDistance.Value > 0f && OrbitSpeed.Value != 0f;

        private ShellOrbit ShellOrbitValue => new ShellOrbit(OrbitDistance.Value, OrbitHeight.Value, OrbitTilt.Value, OrbitTiltYaw.Value,
            OrbitSpeed.Value, OrbitAngle0.Value, OrbitPhase.Value, OrbitBobSpeed.Value);

        internal bool ChainAlive => IsSpawned && !isEnemyDead && !Captured;

        /// <summary>Host only. A too-big slime outside on the ground that may join the chain.</summary>
        internal bool ChainCandidate(StartOfRound round) => CanFloat(round) && !AtDeck(round);

        private void ChainHold()
        {
            _mode = Mode.Idle;
            _plan.Rest(1f);
            _hopper?.CancelForCapture();
        }

        internal void ChainWait(Vector3 world)
        {
            ChainFromX.Value = world.x; ChainFromY.Value = world.y; ChainFromZ.Value = world.z;
            ChainState.Value = ChainWaiting;
            ChainHold();
        }

        internal void ChainJoin(float depth, float start, float duration)
        {
            ChainDepth.Value = depth; ChainStart.Value = start; ChainDuration.Value = duration;
            ChainState.Value = ChainJoining;
        }

        internal void ChainLink(float depth)
        {
            ChainDepth.Value = depth;
            OrbitDistance.Value = 0f;
            OrbitSpeed.Value = 0f;
            ChainState.Value = ChainLinked;
            ChainHold();
        }

        internal void ChainGather(float depth, float now)
        {
            ChainDepth.Value = depth; ChainStart.Value = now;
            ChainState.Value = ChainGathering;
            ChainHold();
        }

        /// <summary>Host only. The slime leaves the chain and drifts to its own orbit.</summary>
        internal void ChainRelease(ShellOrbit o, Vector3 fromLocal, Vector3 dir, float now)
        {
            float yaw = Mathf.Atan2(dir.z, dir.x);
            float pitch = Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f));
            SetShellOrbit(o, fromLocal, yaw, pitch, now);
        }

        /// <summary>Host only. Sets a shell orbit. The drift from <paramref name="fromLocal"/> starts now.</summary>
        internal void SetShellOrbit(ShellOrbit o, Vector3 fromLocal, float outYaw, float outPitch, float now)
        {
            OrbitFromX.Value = fromLocal.x; OrbitFromY.Value = fromLocal.y; OrbitFromZ.Value = fromLocal.z;
            OrbitAngle0.Value = o.Angle0; OrbitPhase.Value = o.BobPhase; OrbitHeight.Value = o.Height;
            OrbitBobSpeed.Value = o.BobSpeed; OrbitTilt.Value = o.Tilt; OrbitTiltYaw.Value = o.TiltYaw;
            OrbitOutYaw.Value = outYaw; OrbitOutPitch.Value = outPitch; OrbitStart.Value = now;
            OrbitSpeed.Value = o.Omega;
            ChainState.Value = 0;
            OrbitDistance.Value = o.Rho;
            ChainHold();
        }

        /// <summary>Host only. The slime leaves the chain and flies to its landing spot. False: no spot yet, try again.</summary>
        internal bool ChainDrop(StartOfRound round, bool force)
        {
            var (tmin, tmax) = LaunchRules.TooBigPlanFor(Kind) == TooBigPlan.NearShip ? NearShipBandNow() : LaunchBandNow(true);
            var spot = FindLaunchSpot(round, tmin, tmax, true, out bool found);
            if (!found && !round.shipHasLanded && !force) return false;
            int id = SlimeLaunch.LandingId;
            if (id == 0) id = -1;
            ChainState.Value = 0;
            OrbitDistance.Value = 0f;
            OrbitSpeed.Value = 0f;
            _launchedLanding = id;
            _wasFloating = false;
            BeginLaunch(round, spot, !found, false, 0f);
            return true;
        }

        /// <summary>Host only. The slime leaves the chain with no flight (it died, was captured or is gone).</summary>
        internal void ChainClear()
        {
            ChainState.Value = 0;
            OrbitDistance.Value = 0f;
            OrbitSpeed.Value = 0f;
        }

        /// <summary>Every peer, from LateUpdate. Poses a slime that is in the chain or gathering to it.</summary>
        private void ChainDrive(StartOfRound round, float now)
        {
            var ship = round.elevatorTransform;
            int st = ChainState.Value;
            var hold = new Vector3(ChainFromX.Value, ChainFromY.Value, ChainFromZ.Value);
            if (st == ChainWaiting)
            {
                transform.position = hold;
            }
            else if (st == ChainJoining)
            {
                float u = ChainDuration.Value <= 0f ? 1f : Mathf.Clamp01((now - ChainStart.Value) / ChainDuration.Value);
                u = u * u * (3f - 2f * u);
                var anchor = ship.TransformPoint(ShipChainView.AnchorLocal(round, ChainDepth.Value, now));
                transform.position = Vector3.Lerp(hold, anchor, u);
            }
            else if (st == ChainGathering)
            {
                var c = OrbitFloatHost.Centre(round);
                var a = ShipChainView.AnchorLocal(round, ChainDepth.Value, now) - c;
                var p = OrbitShells.GatherPath(ShellOrbitValue, (a.x, a.y, a.z), ChainStart.Value, now);
                transform.localPosition = c + new Vector3(p.x, p.y, p.z);
            }
            else
            {
                transform.localPosition = ShipChainView.AnchorLocal(round, ChainDepth.Value, now);
            }
            if (IsServer) serverPosition = transform.position;
        }

        /// <summary>Every peer. Poses a slime on its own shell orbit, or drifting to it.</summary>
        private void ShellDrive(StartOfRound round, float now)
        {
            var c = OrbitFloatHost.Centre(round);
            var f = OrbitFromValue - c;
            float yaw = OrbitOutYaw.Value, pitch = OrbitOutPitch.Value;
            var dir = (x: Mathf.Cos(yaw) * Mathf.Cos(pitch), y: Mathf.Sin(pitch), z: Mathf.Sin(yaw) * Mathf.Cos(pitch));
            var p = OrbitShells.DriftPath((f.x, f.y, f.z), dir, ShellOrbitValue, OrbitStart.Value, now);
            transform.localPosition = c + new Vector3(p.x, p.y, p.z);
            if (IsServer) serverPosition = transform.position;
        }
    }

    /// <summary>Every peer. Where the chain hangs: the pivot under the hull and the lean from the ship's own motion.</summary>
    internal static class ShipChainView
    {
        private static Transform? _ship;
        private static Vector3 _lastPos;
        private static float _lastTime;
        private static int _frame = -1;
        private static Vector3 _velocity; // ship-local, smoothed
        private static Vector3 _pivot;

        public static Vector3 Pivot(StartOfRound round)
        {
            var c = OrbitFloatHost.Centre(round);
            float y = ShipHullBox.TryGetBottom(round, out float b) ? b - ShipChain.PivotGap : c.y - 6f;
            _pivot = new Vector3(c.x, y, c.z);
            return _pivot;
        }

        private static void Measure(Transform ship)
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            float dt = Time.time - _lastTime;
            if (_ship != ship || dt <= 0f || dt > 0.5f) { _ship = ship; _velocity = Vector3.zero; }
            else
            {
                var v = ship.InverseTransformDirection((ship.position - _lastPos) / dt);
                _velocity = Vector3.Lerp(_velocity, v, 1f - Mathf.Exp(-3f * dt));
            }
            _lastPos = ship.position;
            _lastTime = Time.time;
        }

        /// <summary>Ship-local centre of the link at <paramref name="depth"/>.</summary>
        public static Vector3 AnchorLocal(StartOfRound round, float depth, float now)
        {
            var ship = round.elevatorTransform;
            Measure(ship);
            var pose = ShipChain.LinkPose(depth, now, (_velocity.x, _velocity.z), _velocity.magnitude);
            return Pivot(round) + new Vector3(pose.x, pose.y, pose.z);
        }
    }

    /// <summary>Host only. Moves too-big slimes into the chain at take-off, lets them go in orbit, gathers them at landing and drops them near the ground.</summary>
    internal static class ShipChainHost
    {
        private enum Phase { None, TakeOff, Release, Descent }

        private static Phase _phase;
        private static readonly List<BusinessGooAI> Chain = new List<BusinessGooAI>();
        private static readonly List<BusinessGooAI> Waiting = new List<BusinessGooAI>();
        private static readonly Dictionary<ulong, ShellOrbit> Shells = new Dictionary<ulong, ShellOrbit>();
        private static bool _finished;
        private static float _finishedAt, _nextJoin, _nextRelease, _nextDrop, _nextRay, _lastArrival;
        private static float _ground = -1f;
        private static int _frame = -1;
        private static readonly RaycastHit[] Hits = new RaycastHit[48];

        public static bool Enabled => GoodForBusinessPlugin.ModConfig.TooBigChain.Value && GoodForBusinessPlugin.ModConfig.TooBigFloatInOrbit.Value;
        public static bool Busy => _phase != Phase.None;
        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        private static bool Debug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        public static void Reset()
        {
            _phase = Phase.None;
            Chain.Clear(); Waiting.Clear(); Shells.Clear();
            _finished = false;
            _ground = -1f;
            _frame = -1;
        }

        private static float Now => (float)NetworkManager.Singleton.ServerTime.Time;

        private static List<float> Radii(IEnumerable<BusinessGooAI> list)
        {
            var r = new List<float>();
            foreach (var g in list) r.Add(g.OrbitRadius);
            return r;
        }

        /// <summary>The ship starts to leave: each too-big slime outside waits for its link.</summary>
        public static void Begin(StartOfRound round)
        {
            _phase = Phase.TakeOff;
            _finished = false;
            _lastArrival = 0f;
            _nextJoin = 0f;
            Waiting.Clear();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned || g.IsFloating || !g.ChainCandidate(round)) continue;
                g.ChainWait(g.transform.position);
                Waiting.Add(g);
            }
            if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: take-off began, {Waiting.Count} slime(s) waiting, {Chain.Count} already linked.");
        }

        /// <summary>The ship is gone: a slime that did not arrive is teleported to the end of the chain.</summary>
        public static void Finish(StartOfRound round)
        {
            if (_phase != Phase.TakeOff) return;
            LinkStragglers(round);
            _finished = true;
            _finishedAt = Time.time;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: take-off, {Chain.Count} slime(s) in the chain.");
        }

        private static void LinkStragglers(StartOfRound round)
        {
            var late = new List<BusinessGooAI>();
            foreach (var g in Chain)
            {
                if (g.ChainState.Value != BusinessGooAI.ChainJoining) continue;
                g.ChainLink(g.ChainDepth.Value);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} could not reach the chain in time, teleported to its link.");
            }
            foreach (var g in Waiting) if (g != null && g.ChainAlive) late.Add(g);
            Waiting.Clear();
            if (late.Count == 0) return;
            late.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            var depths = ShipChain.AppendStragglers(Radii(Chain), Radii(late));
            for (int i = 0; i < late.Count; i++)
            {
                int k = Chain.Count;
                late[i].ChainLink(depths[k]);
                Chain.Add(late[i]);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {late[i].Kind} could not reach the chain in time, teleported to link {k}.");
            }
        }

        private static void UpdateGround(StartOfRound round, Vector3 originWorld)
        {
            if (Time.time < _nextRay) return;
            _nextRay = Time.time + 0.1f;
            _ground = -1f;
            int n = Physics.RaycastNonAlloc(originWorld, Vector3.down, Hits, 800f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                var col = h.collider;
                if (col == null || h.distance >= best) continue;
                if (col.transform.IsChildOf(round.elevatorTransform)) continue;
                if (col.GetComponentInParent<GrabbableObject>() != null || col.GetComponentInParent<EnemyAI>() != null
                    || col.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null || col.GetComponentInParent<SlimeNetworkSync>() != null) continue;
                best = h.distance;
            }
            if (best < float.MaxValue) _ground = best;
        }

        private static void Prune()
        {
            for (int i = Chain.Count - 1; i >= 0; i--)
            {
                var g = Chain[i];
                if (g != null && g.ChainAlive) continue;
                if (g != null && g.IsSpawned) g.ChainClear();
                Chain.RemoveAt(i);
            }
            Waiting.RemoveAll(g => g == null || !g.ChainAlive);
        }

        public static void Tick(StartOfRound round)
        {
            if (!IsHost || !Enabled || round.elevatorTransform == null) return;
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            float now = Now;
            Prune();
            if (_phase == Phase.None) { TryGather(round, now); if (_phase == Phase.None) return; }
            var pivot = ShipChainView.Pivot(round);
            var ship = round.elevatorTransform;
            if (_phase == Phase.TakeOff || _phase == Phase.Descent) UpdateGround(round, ship.TransformPoint(pivot));
            switch (_phase)
            {
                case Phase.TakeOff: TickTakeOff(round, now); break;
                case Phase.Release: TickRelease(round, now); break;
                case Phase.Descent: TickDescent(round, now); break;
            }
        }

        private static void TickTakeOff(StartOfRound round, float now)
        {
            foreach (var g in Chain)
                if (g.ChainState.Value == BusinessGooAI.ChainJoining && now >= g.ChainStart.Value + g.ChainDuration.Value) g.ChainLink(g.ChainDepth.Value);

            if (!_finished && Waiting.Count > 0 && now >= _nextJoin)
            {
                var ship = round.elevatorTransform;
                var pivotWorld = ship.TransformPoint(ShipChainView.Pivot(round));
                BusinessGooAI? pick = null;
                float bestD = float.MaxValue;
                foreach (var g in Waiting)
                {
                    float d = (g.transform.position - pivotWorld).sqrMagnitude;
                    if (d < bestD) { bestD = d; pick = g; }
                }
                if (pick != null)
                {
                    var radii = Radii(Chain);
                    radii.Add(pick.OrbitRadius);
                    float s = ShipChain.Depths(radii)[radii.Count - 1];
                    if (!ShipChain.ShouldDrop(ShipChain.Reach(s, pick.OrbitRadius), _ground, ShipChain.DropClearance))
                    {
                        var anchor = ship.TransformPoint(ShipChainView.AnchorLocal(round, s, now));
                        float dur = ShipChain.JoinDuration(Vector3.Distance(pick.transform.position, anchor), OrbitFloat.FlySpeed, Mathf.Max(0f, _lastArrival - now));
                        _lastArrival = now + dur;
                        pick.ChainJoin(s, now, dur);
                        Waiting.Remove(pick);
                        Chain.Add(pick);
                        _nextJoin = now + 0.8f;
                        if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {pick.Kind} joins at link {Chain.Count - 1}, depth {s:0.0} m, flight {dur:0.0} s, ground {_ground:0.0} m.");
                    }
                }
            }

            if (round.inShipPhase || (_finished && Time.time - _finishedAt > 12f)) StartRelease(round, now);
        }

        private static void StartRelease(StartOfRound round, float now)
        {
            LinkStragglers(round);
            Shells.Clear();
            if (Chain.Count > 0)
            {
                int seed = SlimeLaunch.LandingId * 7919;
                foreach (var g in Chain) seed = unchecked(seed * 31 + (int)g.NetworkObjectId);
                var clear = OrbitFloatHost.Clear(round);
                var orbits = OrbitShells.AssignShells(Radii(Chain), clear, GoodForBusinessPlugin.ModConfig.OrbitHeightSpreadMeters.Value, seed);
                for (int i = 0; i < Chain.Count; i++) Shells[Chain[i].NetworkObjectId] = orbits[i];
                if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: releasing {Chain.Count} slime(s) to orbits, outermost shell {orbits[orbits.Length - 1].Rho:0.0} m.");
            }
            _phase = Phase.Release;
            _nextRelease = now;
        }

        private static void TickRelease(StartOfRound round, float now)
        {
            var c = OrbitFloatHost.Centre(round);
            while (Chain.Count > 0 && now >= _nextRelease)
            {
                var g = Chain[Chain.Count - 1];
                Chain.RemoveAt(Chain.Count - 1);
                if (Shells.TryGetValue(g.NetworkObjectId, out var o))
                {
                    var from = g.transform.localPosition;
                    var dir = from - c;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.down;
                    g.ChainRelease(o, from, dir, now);
                }
                else g.ChainClear();
                _nextRelease = now + ShipChain.ReleaseIntervalSeconds;
            }
            if (Chain.Count == 0) _phase = Phase.None;
        }

        /// <summary>The descent began: slimes floating on their orbits gather into the chain.</summary>
        private static void TryGather(StartOfRound round, float now)
        {
            if (round.inShipPhase || !GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value) return;
            var floaters = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && g.ChainAlive && g.OnShell) floaters.Add(g);
            if (floaters.Count == 0) return;
            floaters.Sort((a, b) => a.OrbitDistance.Value.CompareTo(b.OrbitDistance.Value));
            var depths = ShipChain.Depths(Radii(floaters));
            Chain.Clear();
            for (int i = 0; i < floaters.Count; i++)
            {
                floaters[i].ChainGather(depths[i], now);
                Chain.Add(floaters[i]);
            }
            _phase = Phase.Descent;
            _nextDrop = 0f;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: landing, {Chain.Count} slime(s) in the chain.");
        }

        private static void TickDescent(StartOfRound round, float now)
        {
            foreach (var g in Chain)
                if (g.ChainState.Value == BusinessGooAI.ChainGathering && now >= g.ChainStart.Value + OrbitShells.GatherSeconds) g.ChainLink(g.ChainDepth.Value);

            if (round.shipHasLanded)
            {
                for (int i = Chain.Count - 1; i >= 0; i--)
                {
                    if (Chain[i].ChainDrop(round, true)) Chain.RemoveAt(i);
                }
            }
            else if (Chain.Count > 0)
            {
                var g = Chain[Chain.Count - 1];
                float reach = ShipChain.Reach(g.ChainDepth.Value, g.OrbitRadius);
                bool breached = ShipChain.Breached(reach, _ground);
                bool ready = g.ChainState.Value == BusinessGooAI.ChainLinked || breached;
                if (ready && ShipChain.ShouldDrop(reach, _ground, ShipChain.DropClearance) && (breached || now >= _nextDrop))
                {
                    if (g.ChainDrop(round, false))
                    {
                        Chain.RemoveAt(Chain.Count - 1);
                        _nextDrop = now + ShipChain.DropIntervalSeconds;
                        if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} dropped, ground {_ground:0.0} m below the hull, {Chain.Count} link(s) left.");
                    }
                }
            }
            if (Chain.Count == 0) _phase = Phase.None;
        }
    }
}
