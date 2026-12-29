using System;
using System.Linq;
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
        /// <summary>The hull side the strand is hinged on: 0 -x, 1 +x, 2 -z, 3 +z (ship-local).</summary>
        public readonly NetworkVariable<int> ChainStrand = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        /// <summary>Server time the strand began to swing. With <see cref="ChainFoldDir"/> every peer draws the same fold.</summary>
        /// <summary>Ship-local hinge point of the strand (x, z).</summary>
        public readonly NetworkVariable<float> ChainHingeX = OrbitVar();
        public readonly NetworkVariable<float> ChainHingeZ = OrbitVar();
        public readonly NetworkVariable<float> ChainFoldStart = OrbitVar();
        /// <summary>0 lies flat (row), +1 swings down, -1 swings up.</summary>
        public readonly NetworkVariable<float> ChainFoldDir = OrbitVar();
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
        /// <summary>Every peer. The slime waits on a flat ring above the ship's roof (it found no landing spot on the ground).</summary>
        internal bool IsOnRoof => OnShell && Mathf.Abs(OrbitTiltYaw.Value - RoofRing.TiltYawMark) < 0.01f;
        /// <summary>Every peer. Floating in space, not waiting above the roof of a landed ship: the place of the orbit rules.</summary>
        internal bool IsOrbiting => IsFloating && !IsOnRoof;
        internal bool OnShell => ChainState.Value == 0 && OrbitDistance.Value > 0f && OrbitSpeed.Value != 0f;

        internal ShellOrbit ShellOrbitValue => new ShellOrbit(OrbitDistance.Value, OrbitHeight.Value, OrbitTilt.Value, OrbitTiltYaw.Value,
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

        internal void ChainSetFold(float start, float dir)
        {
            ChainFoldStart.Value = start; ChainFoldDir.Value = dir;
        }

        internal float ChainFoldNow(float now) => ChainStrands.Fold(now, ChainFoldStart.Value, ChainFoldDir.Value);

        private void ChainPlace(StrandSlot slot)
        {
            ChainStrand.Value = slot.Side;
            ChainHingeX.Value = slot.HingeX; ChainHingeZ.Value = slot.HingeZ;
            ChainDepth.Value = slot.Depth;
        }

        internal void ChainJoin(StrandSlot slot, float start, float duration)
        {
            ChainPlace(slot);
            ChainStart.Value = start; ChainDuration.Value = duration;
            EndDanceStates("joins the chain");
            ChainState.Value = ChainJoining;
        }

        internal void ChainLink(StrandSlot slot)
        {
            ChainPlace(slot);
            ChainLink();
        }

        /// <summary>Links the slime where it already is.</summary>
        internal void ChainLink()
        {
            OrbitDistance.Value = 0f;
            OrbitSpeed.Value = 0f;
            ChainState.Value = ChainLinked;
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
            EndDanceStates("in orbit");
            ChainState.Value = 0;
            OrbitDistance.Value = o.Rho;
            ChainHold();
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
                var anchor = ship.TransformPoint(ShipChainView.AnchorLocal(round, ChainHingeX.Value, ChainHingeZ.Value, ChainStrand.Value, ChainDepth.Value, OrbitRadius, ChainFoldNow(now), now));
                transform.position = Vector3.Lerp(hold, anchor, u);
            }
            else if (st == ChainGathering)
            {
                var c = OrbitFloatHost.Centre(round);
                var a = ShipChainView.AnchorLocal(round, ChainHingeX.Value, ChainHingeZ.Value, ChainStrand.Value, ChainDepth.Value, OrbitRadius, ChainFoldNow(now), now) - c;
                var p = OrbitShells.GatherPath(ShellOrbitValue, (a.x, a.y, a.z), ChainStart.Value, now);
                transform.localPosition = c + new Vector3(p.x, p.y, p.z);
            }
            else
            {
                transform.localPosition = ShipChainView.AnchorLocal(round, ChainHingeX.Value, ChainHingeZ.Value, ChainStrand.Value, ChainDepth.Value, OrbitRadius, ChainFoldNow(now), now);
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
            TumbleSettled = now - OrbitStart.Value >= OrbitShells.DriftSeconds((f.x, f.y, f.z), dir, ShellOrbitValue, OrbitStart.Value) && !IsOnRoof;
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

        /// <summary>Ship-local hull footprint and the height of the hinges (a little under the hull bottom). The same on every peer.</summary>
        public static void Hull(StartOfRound round, out (float x, float z) min, out (float x, float z) max, out float hingeY)
        {
            var c = OrbitFloatHost.Centre(round);
            if (!ShipHullBox.TryGet(round, out min, out max)) { min = (c.x - 5f, c.z - 8f); max = (c.x + 5f, c.z + 8f); }
            hingeY = Pivot(round).y;
        }

        /// <summary>Ship-local centre of the link of the strand hinged at (<paramref name="hingeX"/>, <paramref name="hingeZ"/>) at <paramref name="depth"/>, with the strand folded to <paramref name="fold"/>.</summary>
        public static Vector3 AnchorLocal(StartOfRound round, float hingeX, float hingeZ, int side, float depth, float radius, float fold, float now)
        {
            var ship = round.elevatorTransform;
            Measure(ship);
            Hull(round, out var min, out var max, out float hingeY);
            var p = ChainStrands.Pose(hingeX, hingeZ, side, depth, radius, fold, now, (_velocity.x, _velocity.z), _velocity.magnitude, hingeY);
            return new Vector3(p.x, p.y, p.z);
        }
    }

    /// <summary>Host only. Moves too-big slimes into the chain at take-off, lets them go in orbit, gathers them at landing and drops them near the ground.</summary>
    internal static class ShipChainHost
    {
        private enum Phase { None, TakeOff, Release }

        private sealed class Released
        {
            public BusinessGooAI G = null!;
            public ShellOrbit Shell;
            public float At;
            public int Link;
        }

        private static Phase _phase;
        private static readonly List<BusinessGooAI> Chain = new List<BusinessGooAI>();
        private static readonly List<BusinessGooAI> Waiting = new List<BusinessGooAI>();
        private static readonly List<Released> Releasing = new List<Released>();
        private static readonly Dictionary<ulong, ShellOrbit> Shells = new Dictionary<ulong, ShellOrbit>();
        // Seconds after the release began at which each slime leaves: ring mates wait for each other so they never pass in transit.
        private static readonly Dictionary<ulong, float> ReleaseOffsets = new Dictionary<ulong, float>();
        private static float _releaseBegan;
        private static ChainStrands.Layout? _layout;
        private static string _hull = "";
        private static bool _finished;
        private static float _finishedAt, _began, _nextRay, _nextScan;
        private static float _foldStart, _foldDir;
        private static float _ground = -1f;
        private static int _frame = -1;
        private static int _refusalGen = -1;
        private static readonly RaycastHit[] Hits = new RaycastHit[48];

        public static bool Enabled => GoodForBusinessPlugin.ModConfig.TooBigChain.Value && GoodForBusinessPlugin.ModConfig.TooBigFloatInOrbit.Value;
        public static bool Busy => _phase != Phase.None;
        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        private static bool Debug => GoodForBusinessPlugin.ModConfig.DebugLogging.Value;

        public static void Reset()
        {
            _phase = Phase.None;
            Chain.Clear(); Waiting.Clear(); Shells.Clear(); Releasing.Clear();
            _layout = null;
            _finished = false;
            _foldDir = 0f;
            _ground = -1f;
            _frame = -1;
            _refusalGen = -1;
        }

        private static float Now => (float)NetworkManager.Singleton.ServerTime.Time;

        private static List<float> Radii(IEnumerable<BusinessGooAI> list)
        {
            var r = new List<float>();
            foreach (var g in list) r.Add(g.OrbitRadius);
            return r;
        }

        /// <summary>True while the chain host owns this slime: waiting for, flying to, or in the chain, or just released.</summary>
        public static bool Holds(BusinessGooAI g)
        {
            if (g == null) return false;
            if (Waiting.Contains(g) || Chain.Contains(g)) return true;
            foreach (var r in Releasing) if (r.G == g) return true;
            return false;
        }

        /// <summary>A slime that launches is no longer the chain's: a release that is still running must not put it on a shell.</summary>
        public static void Forget(BusinessGooAI g)
        {
            if (g == null) return;
            Waiting.Remove(g);
            Chain.Remove(g);
            Shells.Remove(g.NetworkObjectId);
            ReleaseOffsets.Remove(g.NetworkObjectId);
            for (int i = Releasing.Count - 1; i >= 0; i--) if (Releasing[i].G == g) Releasing.RemoveAt(i);
            if (Chain.Count == 0 && Releasing.Count == 0 && Waiting.Count == 0) _phase = Phase.None;
        }

        /// <summary>
        /// Host only, at the start of a descent. A take-off chain that is still gathering or releasing ends now: every slime it holds goes
        /// straight to its shell orbit (each slime is in exactly one state), and the chain is idle before the landing plan runs.
        /// </summary>
        public static void SettleForLanding(StartOfRound round)
        {
            if (!IsHost || _phase == Phase.None || round.elevatorTransform == null) return;
            float now = Now;
            int held = Chain.Count + Waiting.Count + Releasing.Count;
            int toOrbit = 0;
            for (int i = 0; i < Chain.Count; i++) if (ChainLandingHandoff.Decide(ChainSlot.InChain) == ChainHandoff.ToOrbit) toOrbit++;
            for (int i = 0; i < Waiting.Count; i++) if (ChainLandingHandoff.Decide(ChainSlot.Waiting) == ChainHandoff.ToOrbit) toOrbit++;
            foreach (var r in Releasing) if (ChainLandingHandoff.Decide(r.G != null && r.G.OnShell ? ChainSlot.OnShell : ChainSlot.Releasing) == ChainHandoff.ToOrbit) toOrbit++;
            if (_phase == Phase.TakeOff) StartRelease(round, now); // gathers stragglers and assigns shells to the whole chain
            ReleaseOffsets.Clear(); // nobody waits for ring mates: all leave now
            TickRelease(round, now);
            var c = OrbitFloatHost.Centre(round);
            foreach (var r in Releasing.ToArray())
            {
                if (r.G == null || r.G.OnShell) continue;
                var from = r.G.transform.localPosition;
                ShipChainView.Hull(round, out var min, out var max, out _);
                float bottom = ShipHullBox.TryGetBottom(round, out float b) ? b : c.y - 6f;
                float top = ShipHullBox.TryGetTop(round, out float t) ? t : c.y + 6f;
                var safe = ChainStrands.SafeStart((from.x, from.y, from.z), r.G.OrbitRadius, min, max, bottom, top);
                var start = new Vector3(safe.x, safe.y, safe.z);
                var dir = start - c;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.down;
                r.G.ChainRelease(r.Shell, start, dir, now);
            }
            Releasing.Clear();
            Waiting.Clear();
            Chain.Clear();
            _phase = Phase.None;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: the descent began while the chain held {held} slime(s); {toOrbit} went straight to their orbits, the rest were there already.");
        }

        /// <summary>Logs a refused teleport of a too-big slime, once per recall.</summary>
        public static void LogRefusal(BusinessGooAI g, string why)
        {
            if (_refusalGen == ShipRecall.Generation && ShipRecall.Active) return;
            _refusalGen = ShipRecall.Generation;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime teleport refused (too big, {why}): {g.Kind}, chain state {g.ChainState.Value}, held {Holds(g)}, on shell {g.OnShell}, radius {g.OrbitRadius:0.0} m.");
        }

        private static void ApplyFold(BusinessGooAI g) => g.ChainSetFold(_foldStart, _foldDir);

        private static void SetFold(float start, float dir)
        {
            _foldStart = start; _foldDir = dir;
            foreach (var g in Chain) ApplyFold(g);
        }

        private static void MakeLayout(StartOfRound round, List<float> expected)
        {
            ShipChainView.Hull(round, out var min, out var max, out _);
            // Every live too-big slime counts for the pitch, so a slime adopted later never breaks it.
            float widest = 0f;
            foreach (var g in GooSpawner.Live.ToArray())
                if (g != null && g.IsSpawned && g.CanFloat(round)) widest = Math.Max(widest, g.OrbitRadius);
            var exit = ShipExit.Get(round);
            var d = exit != null ? exit.Threshold : new Vector3((min.x + max.x) / 2f, 0f, max.z);
            var cfg = GoodForBusinessPlugin.ModConfig;
            _layout = new ChainStrands.Layout(expected, widest, cfg.ChainMaxPerStrand.Value, cfg.ChainMaxDepthMeters.Value, min, max, (d.x, d.z));
            _hull = $"{max.x - min.x:0.#} x {max.z - min.z:0.#} m";
        }

        /// <summary>The ship starts to leave: each too-big slime outside waits for its place.</summary>
        public static void Begin(StartOfRound round)
        {
            _phase = Phase.TakeOff;
            _finished = false;
            _began = Now;
            _nextScan = 0f;
            Waiting.Clear(); Chain.Clear(); Releasing.Clear();
            _foldStart = 0f; _foldDir = 0f;
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned || g.IsFloating || !g.ChainCandidate(round)) continue;
                g.ChainWait(g.transform.position);
                Waiting.Add(g);
            }
            MakeLayout(round, Radii(Waiting));
            if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: take-off began, {Waiting.Count} slime(s) waiting, {_layout!.Strands} strand(s).");
        }

        /// <summary>
        /// Host only. A live too-big slime outside that the chain does not hold joins the waiting slimes. True when the chain holds it now.
        /// During take-off only; in any other phase the slime stays where it is (never teleported aboard).
        /// </summary>
        public static bool Adopt(StartOfRound round, BusinessGooAI g)
        {
            if (!IsHost || !Enabled || g == null || !g.IsSpawned || !g.ChainAlive || !g.IsTooBig || g.InFacility) return false;
            if (Holds(g)) return true;
            if (_phase != Phase.TakeOff || g.IsFloating) return false;
            if (SlimeEjection.IsEjecting(g.Sync) || SlimeLaunch.IsLaunching(g.Sync)) return false;
            g.ChainWait(g.transform.position);
            Waiting.Add(g);
            if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} adopted at take-off (it was not in the chain).");
            if (_finished) { LinkStragglers(round, Now); }
            return true;
        }

        /// <summary>The ship is gone: a slime that did not arrive is teleported to its place in the chain.</summary>
        public static void Finish(StartOfRound round)
        {
            if (_phase != Phase.TakeOff) return;
            float now = Now;
            LinkStragglers(round, now);
            if (_foldDir == 0f) SetFold(now, 1f);
            _finished = true;
            _finishedAt = Time.time;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: take-off, {Chain.Count} slime(s) in the chain.");
        }

        private static (float x, float z) Flat(Vector3 v) => (v.x, v.z);

        /// <summary>Every waiting slime latches on at once to its place. A slime that even the fastest flight cannot bring in time is teleported to it.</summary>
        private static void PlaceWaiting(StartOfRound round, float now)
        {
            Waiting.RemoveAll(g => g == null || !g.ChainAlive);
            if (Waiting.Count == 0) return;
            if (_layout == null) MakeLayout(round, Radii(Waiting));
            var ship = round.elevatorTransform;
            var list = new List<BusinessGooAI>(Waiting);
            var radii = Radii(list);
            var from = new List<(float x, float z)>();
            foreach (var g in list) from.Add(Flat(ship.InverseTransformPoint(g.transform.position)));
            var slots = _layout!.AddBatch(radii, from);
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: take-off layout, {Chain.Count + list.Count} slime(s), {_layout.Summary()}, hull {_hull}.");
            float timeLeft = ChainStrands.JoinBudgetSeconds - (now - _began);
            for (int i = 0; i < list.Count; i++)
            {
                var g = list[i];
                var slot = slots[i];
                Waiting.Remove(g);
                Chain.Add(g);
                ApplyFold(g);
                var anchor = ship.TransformPoint(ShipChainView.AnchorLocal(round, slot.HingeX, slot.HingeZ, slot.Side, slot.Depth, g.OrbitRadius, g.ChainFoldNow(now), now));
                float dist = Vector3.Distance(g.transform.position, anchor);
                var flight = ChainStrands.JoinFlight(dist, OrbitFloat.FlySpeed, timeLeft);
                if (flight.Arrives)
                {
                    g.ChainJoin(slot, now, flight.Seconds);
                    if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} joins strand {slot.Strand} (side {slot.Side}, ring {slot.Ring}) at depth {slot.Depth:0.0} m, {dist:0.0} m away, flight {flight.Seconds:0.0} s, ground {_ground:0.0} m.");
                }
                else
                {
                    g.ChainLink(slot);
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} could not reach the chain in time ({dist:0.0} m, {timeLeft:0.0} s left), teleported to its place on strand {slot.Strand}.");
                }
            }
        }

        private static void LinkStragglers(StartOfRound round, float now)
        {
            foreach (var g in Chain)
            {
                if (g.ChainState.Value != BusinessGooAI.ChainJoining) continue;
                g.ChainLink();
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} could not reach the chain in time, teleported to its place.");
            }
            _began = Math.Min(_began, now - ChainStrands.JoinBudgetSeconds); // no time left: a late slime is teleported
            PlaceWaiting(round, now);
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
            Releasing.RemoveAll(r => r.G == null || !r.G.ChainAlive);
        }

        private static float LongestReach(float fold)
        {
            float best = 0f;
            foreach (var g in Chain) best = Math.Max(best, ChainStrands.Reach(g.ChainDepth.Value, g.OrbitRadius, fold));
            return best;
        }

        public static void Tick(StartOfRound round)
        {
            if (!IsHost || !Enabled || round.elevatorTransform == null) return;
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            float now = Now;
            Prune();
            if (_phase == Phase.None) return;
            var pivot = ShipChainView.Pivot(round);
            var ship = round.elevatorTransform;
            if (_phase == Phase.TakeOff) UpdateGround(round, ship.TransformPoint(pivot));
            switch (_phase)
            {
                case Phase.TakeOff: TickTakeOff(round, now); break;
                case Phase.Release: TickRelease(round, now); break;
            }
        }

        private static void TickTakeOff(StartOfRound round, float now)
        {
            foreach (var g in Chain)
                if (g.ChainState.Value == BusinessGooAI.ChainJoining && now >= g.ChainStart.Value + g.ChainDuration.Value) g.ChainLink();

            if (!_finished)
            {
                // A too-big slime outside that the chain does not hold yet (it was away, or it grew) joins now.
                if (Time.time >= _nextScan)
                {
                    _nextScan = Time.time + 1f;
                    foreach (var g in GooSpawner.Live.ToArray())
                        if (g != null && g.IsSpawned && g.IsTooBig && !g.IsFloating && !Holds(g) && g.ChainCandidate(round)) Adopt(round, g);
                }
                PlaceWaiting(round, now);
                if (_foldDir == 0f && Chain.Count > 0 && ChainStrands.ShouldSwingDown(_ground, LongestReach(1f), ShipChain.DropClearance, now - _began)) SetFold(now, 1f);
            }

            if (round.inShipPhase || (_finished && Time.time - _finishedAt > 12f)) StartRelease(round, now);
        }

        private static void StartRelease(StartOfRound round, float now)
        {
            LinkStragglers(round, now);
            if (_foldDir != 1f) SetFold(now, 1f);
            Shells.Clear();
            ReleaseOffsets.Clear();
            Chain.Sort((a, b) => a.ChainDepth.Value.CompareTo(b.ChainDepth.Value)); // the deepest link leaves first
            if (Chain.Count > 0)
            {
                int seed = SlimeLaunch.LandingId * 7919;
                foreach (var g in Chain) seed = unchecked(seed * 31 + (int)g.NetworkObjectId);
                var clear = OrbitFloatHost.Clear(round);
                var cfg = GoodForBusinessPlugin.ModConfig;
                float bandMin = cfg.OrbitMinMeters.Value, bandMax = Math.Max(cfg.OrbitMaxMeters.Value, bandMin + ConfigRules.OrbitBandMinWidth);
                var band = OrbitShells.AssignBand(Radii(Chain), clear, bandMin, bandMax, cfg.OrbitHeightSpreadMeters.Value, seed);
                var orbits = band.Orbits;
                if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {band.Summary}");
                for (int i = 0; i < Chain.Count; i++) Shells[Chain[i].NetworkObjectId] = orbits[i];
                // The deepest link leaves first. Ring mates (slimes of one shell) leave one after the other.
                var centre = OrbitFloatHost.Centre(round);
                var rel = new List<int>();
                for (int i = Chain.Count - 1; i >= 0; i--) rel.Add(i);
                var relOrbits = new List<ShellOrbit>();
                var relFrom = new List<(float x, float y, float z)>();
                foreach (var i in rel)
                {
                    var d = Chain[i].transform.localPosition - centre;
                    if (d.sqrMagnitude < 0.01f) d = Vector3.down;
                    relOrbits.Add(orbits[i]);
                    relFrom.Add((d.x, d.y, d.z));
                }
                var offs = OrbitShells.ReleaseSchedule(relOrbits, relFrom, ShipChain.ReleaseIntervalSeconds);
                for (int k = 0; k < rel.Count; k++) ReleaseOffsets[Chain[rel[k]].NetworkObjectId] = offs[k];
                if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: the release takes {offs.Max():0} s (ring mates leave one after the other).");
                if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: releasing {Chain.Count} slime(s) to orbits, outermost shell {band.BandMax:0.0} m.");
            }
            _phase = Phase.Release;
            _releaseBegan = now;
        }

        private static void TickRelease(StartOfRound round, float now)
        {
            var c = OrbitFloatHost.Centre(round);
            while (Chain.Count > 0)
            {
                int pick = -1;
                float best = float.MaxValue;
                for (int i = 0; i < Chain.Count; i++)
                {
                    float off = ReleaseOffsets.TryGetValue(Chain[i].NetworkObjectId, out var v) ? v : 0f;
                    if (now - _releaseBegan >= off && off < best) { best = off; pick = i; }
                }
                if (pick < 0) break;
                var g = Chain[pick];
                Chain.RemoveAt(pick);
                if (Shells.TryGetValue(g.NetworkObjectId, out var o))
                {
                    var from = g.transform.localPosition;
                    var dir = from - c;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.down;
                    int link = Chain.Count;
                    g.ChainRelease(o, from, dir, now);
                    Releasing.Add(new Released { G = g, Shell = o, At = now, Link = link });
                    if (Debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} joins the orbits, shell {o.Rho:0.0} m, from link {link}.");
                }
                else g.ChainClear();
            }
            for (int i = Releasing.Count - 1; i >= 0; i--)
            {
                var r = Releasing[i];
                if (now < r.At + ReleaseWatchSeconds) continue;
                Releasing.RemoveAt(i);
                if (r.G.OnShell) continue;
                var g = r.G;
                var from = g.transform.localPosition;
                ShipChainView.Hull(round, out var min, out var max, out _);
                float bottom = ShipHullBox.TryGetBottom(round, out float b) ? b : c.y - 6f;
                float top = ShipHullBox.TryGetTop(round, out float t) ? t : c.y + 6f;
                var safe = ChainStrands.SafeStart((from.x, from.y, from.z), g.OrbitRadius, min, max, bottom, top);
                var start = new Vector3(safe.x, safe.y, safe.z);
                var dir = start - c;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.down;
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Ship chain: {g.Kind} had not joined its orbit {ReleaseWatchSeconds:0} s after release; chain state {g.ChainState.Value}, orbit distance {g.OrbitDistance.Value:0.0}, orbit speed {g.OrbitSpeed.Value:0.00}, floating {g.IsFloating}, away {g.IsAway}, in facility {g.InFacility}, parent {(g.transform.parent != null ? g.transform.parent.name : "none")}. Moved to its orbit.");
                g.ChainRelease(r.Shell, start, dir, now);
            }
            if (Chain.Count == 0 && Releasing.Count == 0) _phase = Phase.None;
        }

        /// <summary>Seconds after a release in which a slime must be on its orbit.</summary>
        internal const float ReleaseWatchSeconds = 10f;
    }
}
