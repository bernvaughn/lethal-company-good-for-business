using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Flies a slime off the ship in an arc to a ground point. The host picks the points and sends one RPC. Every peer
    /// unparents the slime and plays the same arc, so all players see the same launch. The slime waits at the end
    /// point until the ship has landed, then rides the ship again with its world position kept.
    /// </summary>
    public class SlimeLaunch : MonoBehaviour
    {
        private class Flight
        {
            public SlimeNetworkSync Sync = null!;
            public BusinessGooAI? Goo;
            public Vector3 From, To;
            public float Start, Duration, Peak, Delay, WindUp, Strength;
            /// <summary>The super jump look: wind-up squeeze, boing, stretch and tumble in the air, squash on landing.</summary>
            public bool Super, Boinged, Landed;
            public BabySlime? Visual;
            /// <summary>From and To are ship-local. The slime stays a child of the ship.</summary>
            public bool Local;
            /// <summary>An in-ship super jump: ends at touchdown in any ship phase and does not hold the door view.</summary>
            public bool Aboard;
            /// <summary>A door flight: From, Via1 (inside the door), Via2 (outside the door), To. Leg times and peaks are set.</summary>
            public bool HasRoute, Started, ArcStarted, TouchedDown;
            public Vector3 Via1, Via2;
            /// <summary>A shaft flight: From, a hop to the near column (Via1), then a rise or fall to To. The host shaft crossing owns the end.</summary>
            public bool Shaft, ShaftDown;
            public float[] Legs = new float[0], Peaks = new float[0];
        }

        private static readonly List<Flight> Active = new List<Flight>();
        private static readonly HashSet<SlimeNetworkSync> Members = new HashSet<SlimeNetworkSync>();
        private static readonly ShipPhaseWatch Watch = new ShipPhaseWatch();
        private static StartOfRound? _round;

        /// <summary>Counts landings (descent starts). A slime launches once per landing.</summary>
        public static int LandingId { get; private set; }
        /// <summary>Time.time when the last descent began.</summary>
        public static float LandingStartTime { get; private set; } = -1f;
        /// <summary>Seconds the last descent took (0 until one was measured).</summary>
        public static float LastDescentSeconds { get; private set; }
        /// <summary>Counts hangar door openings on a landed ship.</summary>
        public static int DoorOpenId { get; private set; }

        public static bool IsLaunching(SlimeNetworkSync? sync) => sync != null && Members.Contains(sync);

        public static void Clear()
        {
            _localFlights = 0;
            _doorHeld = false;
            Active.Clear();
            Members.Clear();
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("launch update");
            try
            {
                var round = StartOfRound.Instance;
                if (round != _round)
                {
                    Clear();
                    _round = round;
                }
                if (round == null) return;
                var edge = Watch.Update(round.inShipPhase, round.shipHasLanded, round.hangarDoorsClosed, round.shipIsLeaving);
                if ((edge & ShipEdge.LandingStart) != 0)
                {
                    BuildingProbe.ClearFactCache();
                    LandingId++;
                    LandingStartTime = Time.time;
                    ModLog.Debug(LandingLog.Line(LandingId, round.currentLevel != null ? round.currentLevel.PlanetName : null));
                }
                if ((edge & ShipEdge.LandingEnd) != 0 && LandingStartTime >= 0f)
                {
                    LastDescentSeconds = Time.time - LandingStartTime;
                    if (ModLog.DebugOn)
                        ModLog.Debug($"Ship descent took {LastDescentSeconds:0.0} s");
                }
                if ((edge & ShipEdge.DoorOpen) != 0) DoorOpenId++;
                LandedShipPose.Update(round, edge);
                var net = NetworkManager.Singleton;
                if (net != null && net.IsServer)
                {
                    if ((edge & ShipEdge.LandingStart) != 0)
                    {
                        ProbedGround.BeginLanding();
                        using (FrameWatch.Time("chain handoff")) ShipChainHost.SettleForLanding(round);
                    }
                    using (FrameWatch.Time("landing plan")) LandingLaunchHost.Plan(round);
                    if (round.shipHasLanded) ForeignStructures.Request(round); // the touchdown rescan runs sliced, before any launch search needs it
                    if (ForeignStructures.Pending) using (FrameWatch.Time("structures")) ForeignStructures.Pump();
                    if (ProbedGround.Building) // Ensure only starts the job now: it is pumped here, with its own grant
                    {
                        using (FrameWatch.Time("probe grid")) ProbedGround.Pump();
                    }
                    ProbedGround.LogColumnWrites(LandingLaunchHost.PlanDone || round.shipHasLanded || round.shipIsLeaving);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("Flight.Update", faultEx);
            }
        }

        /// <summary>Every peer. Starts the arc now.</summary>
        public static void Begin(SlimeNetworkSync sync, BusinessGooAI? goo, Vector3 from, Vector3 to, float duration, float peak,
            float delay = 0f, bool local = false, bool route = false, Vector3 via1 = default, Vector3 via2 = default, float windUp = 0f, bool super = false, float strength = 0f, bool aboard = false, bool shaft = false, bool shaftDown = false)
        {
            if (sync == null) return;
            goo?.DropRiders("base launches");
            Cancel(sync);
            var round = StartOfRound.Instance;
            if (local && round != null && round.elevatorTransform != null)
            {
                // Ship-local: the slime keeps riding the ship, so the flight lands inside the door even when the ship moves.
                var ship = round.elevatorTransform;
                if (sync.transform.parent != ship) sync.transform.SetParent(ship, true);
                sync.transform.position = from;
                from = ship.InverseTransformPoint(from);
                to = ship.InverseTransformPoint(to);
                if (route || shaft) via1 = ship.InverseTransformPoint(via1);
                if (route) via2 = ship.InverseTransformPoint(via2);
                _localFlights++;
                if (!aboard) HoldDoorView(round);
            }
            else
            {
                local = false;
                sync.transform.SetParent(null, true);
                sync.transform.position = from;
            }
            var flight = new Flight { Sync = sync, Goo = goo, From = from, To = to, Start = Time.time, Duration = duration, Peak = peak, Delay = delay, Local = local, Aboard = aboard && local, WindUp = Mathf.Max(0f, windUp), Super = super, Strength = strength };
            if (super) flight.Visual = sync.GetComponent<BabySlime>();
            if (route)
            {
                flight.HasRoute = true;
                flight.Via1 = via1;
                flight.Via2 = via2;
                flight.Legs = DoorRoute.Durations((from.x, from.y, from.z), (via1.x, via1.y, via1.z), duration);
                flight.Peaks = DoorRoute.Peaks(peak);
                flight.Duration = DoorRoute.Total(flight.Legs);
            }
            if (shaft)
            {
                flight.Shaft = true;
                flight.ShaftDown = shaftDown;
                flight.Via1 = via1;
                flight.Legs = ShaftJump.Durations((from.x, from.y, from.z), (via1.x, via1.y, via1.z), (to.x, to.y, to.z));
                flight.Duration = ShaftJump.Total(flight.Legs);
            }
            Active.Add(flight);
            Members.Add(sync);
        }

        private static int _localFlights;
        private static bool _doorHeld;

        private static void HoldDoorView(StartOfRound round)
        {
            if (_doorHeld || !round.hangarDoorsClosed) return;
            _doorHeld = ShipDoorView.Open(round, Object.FindObjectOfType<HangarShipDoor>());
        }

        private static void EndLocal(Flight f)
        {
            if (!f.Local || _localFlights <= 0) return;
            if (--_localFlights > 0 || !_doorHeld) return;
            _doorHeld = false;
            var round = StartOfRound.Instance;
            if (round != null) ShipDoorView.Restore(round, Object.FindObjectOfType<HangarShipDoor>());
        }

        /// <summary>Every peer. Ends the flight at once and puts the slime back on the ship, keeping its world position.</summary>
        public static void Cancel(SlimeNetworkSync? sync)
        {
            if (sync == null || !Members.Remove(sync)) return;
            foreach (var f in Active.FindAll(f => f.Sync == sync)) { EndLocal(f); if (f.Super) f.Visual?.EndFlightPose(false); }
            Active.RemoveAll(f => f.Sync == sync);
            Reparent(sync);
        }

        private static void Reparent(SlimeNetworkSync sync)
        {
            var round = StartOfRound.Instance;
            if (sync != null && round != null && round.elevatorTransform != null && sync.transform.parent != round.elevatorTransform)
                sync.transform.SetParent(round.elevatorTransform, true);
        }

        private static Vector3 FlightDir(Flight f, StartOfRound round)
        {
            var d = f.To - f.From;
            if (f.Local && round.elevatorTransform != null) d = round.elevatorTransform.TransformDirection(d);
            return d;
        }

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("launch flight");
            try
            {
                if (Active.Count == 0) return;
                var round = StartOfRound.Instance;
                if (round == null) return;
                bool host = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
                for (int i = Active.Count - 1; i >= 0; i--)
                {
                    var f = Active[i];
                    if (f.Sync == null || !f.Sync.IsSpawned)
                    {
                        if (f.Sync != null) Members.Remove(f.Sync);
                        EndLocal(f);
                        Active.RemoveAt(i);
                        continue;
                    }
                    var tr = f.Sync.transform;
                    float t0 = Time.time - f.Start - f.Delay;
                    float t = t0 - f.WindUp;
                    (float x, float y, float z) p;
                    if (f.Super && f.WindUp > 0f && t0 >= 0f && t < 0f)
                    {
                        // Wind-up: squeezed small and wide, trembling, facing the target. The slime stays where it is.
                        f.Visual?.SetFlightPose(SuperJumpPose.WindUp(t0 / f.WindUp, f.Strength), 0f, FlightDir(f, round));
                        continue;
                    }
                    if (f.Super && t >= 0f && !f.Boinged)
                    {
                        f.Boinged = true;
                        f.Goo?.PlayBoing(f.Strength);
                        SuperJumpPuff.At(tr.position);
                    }
                    if (f.Shaft)
                        p = ShaftJump.Position((f.From.x, f.From.y, f.From.z), (f.Via1.x, f.Via1.y, f.Via1.z), (f.To.x, f.To.y, f.To.z), f.Legs, f.ShaftDown, Mathf.Max(0f, t));
                    else if (f.HasRoute)
                    {
                        p = DoorRoute.Position(new[] { (f.From.x, f.From.y, f.From.z), (f.Via1.x, f.Via1.y, f.Via1.z), (f.Via2.x, f.Via2.y, f.Via2.z), (f.To.x, f.To.y, f.To.z) },
                            f.Legs, f.Peaks, t);
                        if (!f.Started && t >= 0f) { f.Started = true; if (!f.Super) f.Goo?.PlayLaunchPop(); }
                    }
                    else p = LaunchPath.Position((f.From.x, f.From.y, f.From.z), (f.To.x, f.To.y, f.To.z), Mathf.Max(0f, t), f.Duration, f.Peak);
                    if (f.Local) tr.localPosition = new Vector3(p.x, p.y, p.z);
                    else tr.position = new Vector3(p.x, p.y, p.z);
                    if (f.Super && t >= 0f && t < f.Duration) f.Visual?.SetFlightPose(SuperJumpPose.Flight(t / f.Duration), SuperJumpPose.TumbleDegrees(t), FlightDir(f, round));
                    if (host && f.Goo != null) f.Goo.serverPosition = tr.position;
                    if (host && f.Goo != null && !f.Shaft)
                    {
                        if (!f.ArcStarted && t >= 0f) { f.ArcStarted = true; f.Goo.OnLaunchArcStart(); }
                        if (!f.TouchedDown && t >= f.Duration) { f.TouchedDown = true; f.Goo.OnLaunchTouchdown(); }
                    }
                    if (f.Super && t >= f.Duration && !f.Landed)
                    {
                        f.Landed = true;
                        f.Visual?.EndFlightPose();
                        f.Goo?.PlayThud();
                        SuperJumpPuff.At(tr.position);
                    }
                    if (t < f.Duration) continue;
                    // Down. Wait for the ship to land, then ride it again. A leaving ship ends the flight too.
                    if (!f.Aboard && !round.shipHasLanded && !round.shipIsLeaving) continue;
                    Members.Remove(f.Sync);
                    Active.RemoveAt(i);
                    EndLocal(f);
                    Reparent(f.Sync);
                    if (host && f.Goo != null && !f.Shaft) f.Goo.OnLaunchLanded();
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("Flight.LateUpdate", faultEx);
            }
        }
    }
}
