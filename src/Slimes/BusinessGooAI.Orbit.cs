using System.Collections.Generic;
using System.Text;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A too-big slime floats around the ship while it is in orbit. The host writes a ring slot. Every peer draws the
    /// same spot from the slot and the server clock, in ship-local space, so the slime follows the ship.
    /// </summary>
    public partial class BusinessGooAI
    {
        // Only types the game's Netcode registers a serializer for may be network variables (bool, int, float and so on).
        // Vector3 and Vector4 are NOT registered in this game, so the orbit state is plain floats.
        private static NetworkVariable<float> OrbitVar() => new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Angle at time 0.</summary>
        public readonly NetworkVariable<float> OrbitAngle0 = OrbitVar();
        /// <summary>Ring distance (0 = not floating).</summary>
        public readonly NetworkVariable<float> OrbitDistance = OrbitVar();
        /// <summary>Bob phase.</summary>
        public readonly NetworkVariable<float> OrbitPhase = OrbitVar();
        /// <summary>Server time the lift began.</summary>
        public readonly NetworkVariable<float> OrbitStart = OrbitVar();
        /// <summary>Ship-local spot where the lift began.</summary>
        public readonly NetworkVariable<float> OrbitFromX = OrbitVar();
        public readonly NetworkVariable<float> OrbitFromY = OrbitVar();
        public readonly NetworkVariable<float> OrbitFromZ = OrbitVar();

        /// <summary>Height of the slot above the ring's middle.</summary>
        public readonly NetworkVariable<float> OrbitHeight = OrbitVar();
        /// <summary>Speed of this slime's own bob.</summary>
        public readonly NetworkVariable<float> OrbitBobSpeed = OrbitVar();
        /// <summary>Direction of the first leg of the drift, as a flat angle in ship-local space (the door's outward normal).</summary>
        public readonly NetworkVariable<float> OrbitOutYaw = OrbitVar();

        private Vector4 OrbitSlotValue => new Vector4(OrbitAngle0.Value, OrbitDistance.Value, OrbitPhase.Value, OrbitStart.Value);
        private Vector3 OrbitFromValue => new Vector3(OrbitFromX.Value, OrbitFromY.Value, OrbitFromZ.Value);

        internal bool IsFloating => OrbitDistance.Value > 0f || ChainState.Value != 0;

        internal static bool SyncIsFloating(SlimeNetworkSync? sync) => sync != null && sync.Goo != null && sync.Goo.IsFloating;

        /// <summary>Host only. The slime left its float spot for the landing and has not launched yet.</summary>
        private bool _wasFloating;
        private ScanNodeProperties? _orbitScan;
        private int _orbitScanBase = -1;

        internal float OrbitRadius => BodyRadius;

        /// <summary>Host only. A live, free too-big slime on the ship, outside the room, that may float.</summary>
        internal bool CanFloat(StartOfRound round)
        {
            if (!IsTooBig || isEnemyDead || Captured || InFacility || IsAway || round.elevatorTransform == null) return false;
            if (SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync)) return false;
            if (transform.parent != round.elevatorTransform) return false;
            if (!IsFloating && round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(transform.position)) return false;
            if (!IsFloating)
            {
                // It leaves through the door first: never while it walks to the door or squeezes, and never from upstairs.
                if (_mode == Mode.ToDeck || Time.time < _squeezeUntil || _squeezeLog != null) return false;
                if (NeedsDoorSqueeze(round)) return false;
            }
            return true;
        }

        /// <summary>Host only. Sets the slot. A lift (or glide) from the current spot starts now.</summary>
        internal void SetOrbitSlot(OrbitSlot slot, Vector3 fromLocal, float outYaw, float now)
        {
            if (IsFloating && Mathf.Abs(OrbitDistance.Value - slot.Distance) < 0.01f
                && Mathf.Abs(Mathf.DeltaAngle(OrbitAngle0.Value * Mathf.Rad2Deg, slot.Angle0 * Mathf.Rad2Deg)) < 0.1f) return;
            OrbitFromX.Value = fromLocal.x;
            OrbitFromY.Value = fromLocal.y;
            OrbitFromZ.Value = fromLocal.z;
            OrbitAngle0.Value = slot.Angle0;
            OrbitPhase.Value = slot.Phase;
            OrbitHeight.Value = slot.Height;
            OrbitBobSpeed.Value = slot.BobSpeed;
            OrbitOutYaw.Value = outYaw;
            OrbitStart.Value = now;
            EndDanceStates("in orbit");
            OrbitDistance.Value = slot.Distance;
            _mode = Mode.Idle;
            _plan.Rest(1f);
            _hopper?.CancelForCapture();
        }

        /// <summary>Host only. The slime stops floating. With <paramref name="toDeck"/> it glides back to the deck.</summary>
        internal void ClearOrbitSlot(StartOfRound round, bool keepForLaunch, bool toDeck)
        {
            if (!IsFloating) return;
            OrbitDistance.Value = 0f;
            OrbitSpeed.Value = 0f;
            ChainState.Value = 0;
            _wasFloating = keepForLaunch;
            _plan.Rest(1f);
            if (toDeck && round.elevatorTransform != null)
            {
                var ship = round.elevatorTransform;
                SqueezeClientRpc(transform.localPosition, ship.InverseTransformPoint(DeckWorld(round)), false, false);
            }
        }

        /// <summary>Every peer, from LateUpdate. Poses a floating slime.</summary>
        private void OrbitDrive()
        {
            TumbleSettled = false;
            var v = OrbitSlotValue;
            int chainState = ChainState.Value;
            bool floating = v.y > 0f || chainState != 0;
            UpdateOrbitScan(floating, chainState != 0 ? 30f : v.y);
            if (!floating || !IsSpawned || isEnemyDead || Captured) return;
            if (SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync)) return;
            var round = StartOfRound.Instance;
            var net = NetworkManager.Singleton;
            if (round == null || round.elevatorTransform == null || net == null || transform.parent != round.elevatorTransform) return;
            float now = (float)net.ServerTime.Time;
            if (chainState != 0) { ChainDrive(round, now); return; }
            if (OrbitSpeed.Value != 0f) { ShellDrive(round, now); return; }
            var slot = new OrbitSlot(v.x, v.y, v.z, OrbitHeight.Value, OrbitBobSpeed.Value);
            var c = OrbitFloatHost.Centre(round);
            float t = now - v.w;
            var f = OrbitFromValue;
            var from = (x: f.x - c.x, y: f.y - c.y, z: f.z - c.z);
            var outward = (x: Mathf.Cos(OrbitOutYaw.Value), z: Mathf.Sin(OrbitOutYaw.Value));
            float drift = OrbitFloat.DriftSeconds(from, outward, slot, v.w);
            bool drifting = t < drift;
            var o = drifting ? OrbitFloat.DriftPath(from, outward, slot, v.w, now) : OrbitFloat.Position(slot, now);
            var target = (x: c.x + o.x, y: c.y + o.y, z: c.z + o.z);
            float far = Mathf.Sqrt(from.x * from.x + from.z * from.z);
            if (drifting && far > v.y) target.y += OrbitFloat.ArcHeight(far, t, drift);
            transform.localPosition = new Vector3(target.x, target.y, target.z);
            TumbleSettled = !drifting && !IsOnRoof;
            if (IsServer) serverPosition = transform.position;
        }

        /// <summary>Set each frame by the orbit drive: the slime sits on its orbit (not drifting, not on the roof ring). Read by the tumble.</summary>
        internal bool TumbleSettled;

        /// <summary>The scan reaches farther while the slime floats, so a player in the ship can scan it.</summary>
        private void UpdateOrbitScan(bool floating, float distance)
        {
            if (_orbitScan == null)
            {
                _orbitScan = GetComponentInChildren<ScanNodeProperties>(true);
                if (_orbitScan == null) return;
            }
            if (floating)
            {
                if (_orbitScanBase < 0) _orbitScanBase = _orbitScan.maxRange;
                _orbitScan.maxRange = Mathf.Max(_orbitScanBase, Mathf.CeilToInt(distance + 10f));
            }
            else if (_orbitScanBase >= 0)
            {
                _orbitScan.maxRange = _orbitScanBase;
                _orbitScanBase = -1;
            }
        }
    }

    /// <summary>Host only. Decides who floats and where, once per second, for every too-big slime.</summary>
    internal static class OrbitFloatHost
    {
        private const float HullMargin = 3f;
        private const float FallbackClear = 14f;

        private static Transform? _ship;
        private static Vector3 _centre;
        private static float _clear;
        private static float _next;
        private static string _signature = "";
        private static bool _lastOrbit;
        private static bool _left;
        private static int _leftLanding;

        /// <summary>The player left the save. Forget the ship and the float state.</summary>
        public static void Reset()
        {
            _ship = null;
            _next = 0f;
            _signature = "";
            _lastOrbit = false;
            _left = false;
            _leftLanding = 0;
        }

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        /// <summary>Take-off finished its teleports. The slimes float until the ship lands again.</summary>
        public static void MarkLeft()
        {
            _left = true;
            _leftLanding = SlimeLaunch.LandingId;
            _next = 0f;
        }

        /// <summary>Ship-local centre of the ring. The same on every peer.</summary>
        public static Vector3 Centre(StartOfRound round)
        {
            Refresh(round);
            return _centre;
        }

        private static void Refresh(StartOfRound round)
        {
            var ship = round.elevatorTransform;
            if (ship == _ship) return;
            _ship = ship;
            var b = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : new Bounds(ship.position, new Vector3(8f, 4f, 12f));
            _centre = ship.InverseTransformPoint(b.center);
            var pts = new List<(float x, float y, float z)>();
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var l = ship.InverseTransformPoint(corner);
                pts.Add((l.x, l.y, l.z));
            }
            var exitNow = ShipExit.Get(round);
            var deck = ShipDeck.Local(round, exitNow != null ? ship.TransformPoint(exitNow.Threshold).y : ship.position.y);
            pts.Add((deck.x, deck.y, deck.z));
            _clear = round.shipInnerRoomBounds != null ? OrbitFloat.ClearRadius(pts, (_centre.x, _centre.y, _centre.z), HullMargin) : FallbackClear;
            if (IsHost && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Orbit float: ship clear radius {_clear:0.0} m around ship-local {_centre} (hull margin {HullMargin} m).");
        }

        /// <summary>Ship-local clear radius around the ring centre.</summary>
        public static float Clear(StartOfRound round)
        {
            Refresh(round);
            return _clear;
        }

        private static bool OrbitNow(StartOfRound round)
        {
            if (!GoodForBusinessPlugin.ModConfig.TooBigFloatInOrbit.Value) return false;
            if (round.inShipPhase) return true;
            return _left && _leftLanding == SlimeLaunch.LandingId;
        }

        public static void Tick(StartOfRound round, bool force = false)
        {
            if (!IsHost || round.elevatorTransform == null) return;
            bool chain = ShipChainHost.Enabled;
            bool orbit = chain ? GoodForBusinessPlugin.ModConfig.TooBigFloatInOrbit.Value && (round.inShipPhase) : OrbitNow(round);
            if (!force && orbit == _lastOrbit && Time.time < _next) return;
            _lastOrbit = orbit;
            _next = Time.time + 1f;
            if (!orbit && _left && _leftLanding != SlimeLaunch.LandingId) _left = false;
            Refresh(round);

            if (chain) { ChainJoiners(round, orbit); return; }
            var want = new List<BusinessGooAI>();
            var all = GooSpawner.Live.ToArray();
            foreach (var g in all)
            {
                if (g == null || !g.IsSpawned) continue;
                if (g.IsFloating)
                {
                    if ((g.IsOnRoof || LandingLaunchHost.WaitsForSpot(g)) && !round.inShipPhase) continue; // waits above the roof or in its orbit until take-off or a spot (LandingLaunchHost)
                    bool can = g.CanFloat(round);
                    if (!can) g.ClearOrbitSlot(round, false, false);
                    else if (!orbit)
                    {
                        bool launch = !round.inShipPhase && GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value;
                        g.ClearOrbitSlot(round, launch, !launch);
                    }
                    if (!orbit || !can) continue;
                    want.Add(g);
                    continue;
                }
                if (orbit && g.CanFloat(round)) want.Add(g);
            }
            if (!orbit) { _signature = ""; return; }

            want.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            var sb = new StringBuilder();
            bool allFloating = true;
            foreach (var g in want)
            {
                sb.Append(g.NetworkObjectId).Append(':').Append(Mathf.RoundToInt(g.OrbitRadius * 10f)).Append(';');
                if (!g.IsFloating) allFloating = false;
            }
            string sig = sb.ToString();
            if (sig == _signature && allFloating) return;
            _signature = sig;
            if (want.Count == 0) return;

            float now = (float)NetworkManager.Singleton.ServerTime.Time;
            var radii = new List<float>(want.Count);
            foreach (var g in want) radii.Add(g.OrbitRadius);
            var slots = OrbitFloat.Layout(radii, _clear, OrbitFloat.Gap, now, GoodForBusinessPlugin.ModConfig.OrbitHeightSpreadMeters.Value);
            float maxD = 0f;
            for (int i = 0; i < want.Count; i++)
            {
                var from = want[i].transform.localPosition;
                want[i].SetOrbitSlot(slots[i], from, want[i].DriftYaw(round, from, _centre), now);
                maxD = Mathf.Max(maxD, slots[i].Distance);
            }
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Orbit float: {want.Count} too-big slime(s) laid out, ship clear radius {_clear:0.0} m, outermost ring {maxD:0.0} m, lift {OrbitFloat.LiftSeconds:0} s.");
        }

        /// <summary>
        /// With the chain on: the chain host moves the slimes at take-off and landing. Here a slime that is free in orbit
        /// (it grew too big, or waited on the deck through take-off) joins the orbits, in the first gap that fits.
        /// A slime that floats on the old ring or lost its right to float lets go.
        /// </summary>
        private static void ChainJoiners(StartOfRound round, bool orbit)
        {
            var joiners = new List<BusinessGooAI>();
            var existing = new List<(ShellOrbit orbit, float radius)>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !g.IsSpawned) continue;
                if (g.IsFloating)
                {
                    if (g.InChain || ShipChainHost.Holds(g)) continue; // the chain host owns it
                    if ((g.IsOnRoof || LandingLaunchHost.WaitsForSpot(g)) && !round.inShipPhase) continue; // waits above the roof or in its orbit
                    if (!g.CanFloat(round)) { g.ClearOrbitSlot(round, false, false); continue; }
                    if (!orbit)
                    {
                        // No gather (LaunchOnLanding false, or the old ring): glide back to the deck. Only once the ship has
                        // landed: a slime on its orbit while the ship still flies must never be sent to the deck.
                        if (round.shipHasLanded) g.ClearOrbitSlot(round, false, true);
                        else existing.Add((g.ShellOrbitValue, g.OrbitRadius));
                        continue;
                    }
                    existing.Add((g.ShellOrbitValue, g.OrbitRadius));
                    continue;
                }
                if (orbit && !ShipChainHost.Busy && !ShipChainHost.Holds(g) && g.CanFloat(round)) joiners.Add(g);
            }
            if (joiners.Count == 0) return;
            joiners.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            float now = (float)NetworkManager.Singleton.ServerTime.Time;
            float spread = GoodForBusinessPlugin.ModConfig.OrbitHeightSpreadMeters.Value;
            var cfg = GoodForBusinessPlugin.ModConfig;
            float bandMin = cfg.OrbitMinMeters.Value, bandMax = Mathf.Max(cfg.OrbitMaxMeters.Value, bandMin + ConfigRules.OrbitBandMinWidth);
            bool debug = cfg.DebugLogging.Value;
            if (existing.Count == 0)
            {
                // Load, or the first joiners: lay the whole crowd out at once in the band.
                int bseed = SlimeLaunch.LandingId * 31;
                foreach (var g in joiners) bseed = unchecked(bseed * 31 + (int)g.NetworkObjectId);
                var radii = new List<float>();
                foreach (var g in joiners) radii.Add(g.OrbitRadius);
                var band = OrbitShells.AssignBand(radii, _clear, bandMin, bandMax, spread, bseed);
                for (int i = 0; i < joiners.Count; i++)
                {
                    var g = joiners[i];
                    var from = g.transform.localPosition;
                    g.SetShellOrbit(band.Orbits[i], from, g.DriftYaw(round, from, _centre), 0f, now);
                    existing.Add((band.Orbits[i], g.OrbitRadius));
                    if (debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} joins the orbits, shell {band.Orbits[i].Rho:0.0} m.");
                }
                if (debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {band.Summary}");
                return;
            }
            foreach (var g in joiners)
            {
                int seed = unchecked((int)g.NetworkObjectId * 7919 + SlimeLaunch.LandingId * 31 + existing.Count);
                var o = OrbitShells.AddJoiner(existing, g.OrbitRadius, _clear, spread, bandMax, seed);
                var from = g.transform.localPosition;
                g.SetShellOrbit(o, from, g.DriftYaw(round, from, _centre), 0f, now);
                existing.Add((o, g.OrbitRadius));
                if (debug) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship chain: {g.Kind} joins the orbits, shell {o.Rho:0.0} m.");
            }
            if (debug)
            {
                var all = new List<ShellOrbit>();
                foreach (var e in existing) all.Add(e.orbit);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {OrbitShells.Summarise(all, bandMax)}");
            }
        }
    }
}
