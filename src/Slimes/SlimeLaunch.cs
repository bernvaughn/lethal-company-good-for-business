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
            public float Start, Duration, Peak, Delay;
            /// <summary>From and To are ship-local. The slime stays a child of the ship.</summary>
            public bool Local;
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
            var round = StartOfRound.Instance;
            if (round != _round)
            {
                Clear();
                _round = round;
            }
            if (round == null) return;
            var edge = Watch.Update(round.inShipPhase, round.shipHasLanded, round.hangarDoorsClosed, round.shipIsLeaving);
            if ((edge & ShipEdge.LandingStart) != 0) { LandingId++; LandingStartTime = Time.time; }
            if ((edge & ShipEdge.LandingEnd) != 0 && LandingStartTime >= 0f)
            {
                LastDescentSeconds = Time.time - LandingStartTime;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship descent took {LastDescentSeconds:0.0} s");
            }
            if ((edge & ShipEdge.DoorOpen) != 0) DoorOpenId++;
        }

        /// <summary>Every peer. Starts the arc now.</summary>
        public static void Begin(SlimeNetworkSync sync, BusinessGooAI? goo, Vector3 from, Vector3 to, float duration, float peak,
            float delay = 0f, bool local = false)
        {
            if (sync == null) return;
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
                if (_localFlights++ == 0) HoldDoorView(round);
            }
            else
            {
                local = false;
                sync.transform.SetParent(null, true);
                sync.transform.position = from;
            }
            Active.Add(new Flight { Sync = sync, Goo = goo, From = from, To = to, Start = Time.time, Duration = duration, Peak = peak, Delay = delay, Local = local });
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
            foreach (var f in Active.FindAll(f => f.Sync == sync)) EndLocal(f);
            Active.RemoveAll(f => f.Sync == sync);
            Reparent(sync);
        }

        private static void Reparent(SlimeNetworkSync sync)
        {
            var round = StartOfRound.Instance;
            if (sync != null && round != null && round.elevatorTransform != null && sync.transform.parent != round.elevatorTransform)
                sync.transform.SetParent(round.elevatorTransform, true);
        }

        private void LateUpdate()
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
                float t = Time.time - f.Start - f.Delay;
                var p = LaunchPath.Position((f.From.x, f.From.y, f.From.z), (f.To.x, f.To.y, f.To.z), Mathf.Max(0f, t), f.Duration, f.Peak);
                if (f.Local) tr.localPosition = new Vector3(p.x, p.y, p.z);
                else tr.position = new Vector3(p.x, p.y, p.z);
                if (host && f.Goo != null) f.Goo.serverPosition = tr.position;
                if (t < f.Duration) continue;
                // Down. Wait for the ship to land, then ride it again. A leaving ship ends the flight too.
                if (!round.shipHasLanded && !round.shipIsLeaving) continue;
                Members.Remove(f.Sync);
                Active.RemoveAt(i);
                EndLocal(f);
                Reparent(f.Sync);
                if (host && f.Goo != null) f.Goo.OnLaunchLanded();
            }
        }
    }
}
