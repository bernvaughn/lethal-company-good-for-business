using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>One thing a too-big slime carries home: an item, or a crewmate body.</summary>
    internal readonly struct Cargo
    {
        public readonly GrabbableObject? Item;
        public readonly int Player;
        /// <summary>A Porter carries it in its body. A Scavenger holds it on its anchor.</summary>
        public readonly bool PorterHeld;

        public Cargo(GrabbableObject item, bool porterHeld) { Item = item; Player = -1; PorterHeld = porterHeld; }
        public Cargo(int player) { Item = null; Player = player; PorterHeld = false; }

        public bool Valid => Item != null ? Item.NetworkObject != null && Item.NetworkObject.IsSpawned : Player >= 0;
        public string Name => Item != null ? (Item.itemProperties != null ? Item.itemProperties.itemName : Item.name) : "crewmate body";
    }

    /// <summary>
    /// Host only. A slime too big for the ship door stands in front of the doorway and spits its cargo through it, one thing at a time.
    /// With no clear line, the cargo goes on the deck beside the doorway. Every thing is finished for this landing either way.
    /// The rules are in <see cref="CargoSpit"/>. Each runner owns one spitter.
    /// </summary>
    internal sealed class CargoSpitter
    {
        private readonly BusinessGooAI _goo;
        private readonly Queue<Cargo> _queue = new Queue<Cargo>();
        private readonly List<Vector3> _used = new List<Vector3>();
        private string _kind = "";
        private int _total, _sent;
        private float _last = -99f;

        public CargoSpitter(BusinessGooAI goo) { _goo = goo; }

        public bool Busy => _queue.Count > 0;

        private static void Log(string text) { if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + text); }

        private bool _forced;

        public void Begin(string kind, IEnumerable<Cargo> cargo, bool forced = false)
        {
            _kind = kind;
            _forced = forced;
            _queue.Clear();
            _used.Clear();
            foreach (var c in cargo) if (c.Valid) _queue.Enqueue(c);
            _total = _queue.Count;
            _sent = 0;
            _last = -99f;
        }

        /// <summary>What has not left yet, so a hit or a flee can put it down in the old way.</summary>
        public List<Cargo> TakeRemaining()
        {
            var list = new List<Cargo>(_queue);
            _queue.Clear();
            return list;
        }

        /// <summary>Call on each AI tick. Sends at most one thing each gap. True when the queue is empty.</summary>
        public bool Tick()
        {
            if (_queue.Count == 0) return true;
            if (!CargoSpit.GapElapsed(Time.time, _last)) return false;
            var c = _queue.Dequeue();
            _last = Time.time;
            if (c.Valid) SendOne(c);
            return _queue.Count == 0;
        }

        private void SendOne(Cargo c)
        {
            var round = StartOfRound.Instance;
            var sync = _goo.Sync;
            if (round == null || sync == null) return;
            bool hasDoor = CargoDoor.TryGet(_goo, round, out var door);
            bool doorOpen = round.shipHasLanded && !round.hangarDoorsClosed;
            bool spotFound = false, lineClear = false;
            Vector3 spot = default, mouth = default;
            if (hasDoor && doorOpen)
            {
                mouth = Mouth(door);
                lineClear = !Blocked(mouth, door.Threshold + Vector3.up, round) && !PlayerInDoorway(door);
                spotFound = FindInside(door, round, true, c, mouth, out spot);
            }
            if (_forced && hasDoor)
            {
                SendForced(c, round, door, doorOpen, lineClear, spotFound, mouth, spot);
                Finish(c);
                return;
            }
            var step = CargoSpit.Decide(doorOpen && hasDoor, lineClear, spotFound, out string reason);
            if (step == CargoSpitStep.Spit)
            {
                _sent++;
                Send(c, round, mouth, spot, 0f);
                _used.Add(spot);
                Log(CargoSpit.SpatLine(_kind, c.Name, _sent, _total));
            }
            else
            {
                if (!hasDoor) reason = "no doorway found";
                LeaveOnDeck(c, round);
                Log(CargoSpit.DeckLine(_kind, c.Name, reason));
            }
            Finish(c);
        }

        /// <summary>Forced spit: through the doorway when the line is clear, else over the hull onto the ship floor. Never left outside.</summary>
        private void SendForced(Cargo c, StartOfRound round, CargoDoorInfo door, bool doorOpen, bool lineClear, bool spotFound, Vector3 mouth, Vector3 spot)
        {
            CargoSpit.DecideForced(doorOpen, lineClear, spotFound, out string how);
            float peak = 0f;
            if (how != "through the doorway")
            {
                if (!FindInside(door, round, false, c, default, out spot)
                    && !ShipWalkMap.NearestShipFloor(door.Threshold - door.Outward * 1.5f, out spot)) spot = ShipWalkMap.InsideDoor(round);
                mouth = _goo.transform.position + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(_goo));
                var ship = round.elevatorTransform;
                if (ShipHullBox.TryGetTop(round, out float top))
                {
                    var a = ship.InverseTransformPoint(mouth);
                    var b = ship.InverseTransformPoint(spot);
                    peak = LaunchPath.PeakClearing(Vector3.Distance(a, b), a.y, b.y, top);
                }
            }
            _sent++;
            Send(c, round, mouth, spot, peak);
            _used.Add(spot);
            var local = round.elevatorTransform.InverseTransformPoint(spot);
            Log(CargoSpit.LandLine(_kind, c.Name, local.x, local.y, local.z, how));
        }

        private static void Finish(Cargo c)
        {
            if (c.Item != null) FinishedCargo.Add(c.Item);
            else FinishedCargo.AddBody(c.Player);
        }

        /// <summary>
        /// Take-off or recall: puts everything on clear ship floor inside the doorway now, with no gap and no door check.
        /// It never uses the outside door point.
        /// </summary>
        public void PlaceInsideNow(string kind, IEnumerable<Cargo> cargo, string why)
        {
            var round = StartOfRound.Instance;
            var sync = _goo.Sync;
            if (round == null || sync == null || round.elevatorTransform == null) return;
            _kind = kind;
            _used.Clear();
            bool hasDoor = CargoDoor.TryGet(_goo, round, out var door);
            foreach (var c in cargo)
            {
                if (!c.Valid) continue;
                Vector3 spot = default;
                bool found = hasDoor && FindInside(door, round, false, c, default, out spot);
                if (!found && hasDoor && ShipWalkMap.NearestShipFloor(door.Threshold - door.Outward * 1.5f, out var near)) { spot = near; found = true; }
                if (!found) spot = ShipWalkMap.InsideDoor(round);
                var from = c.Item != null ? c.Item.transform.position : _goo.transform.position + Vector3.up;
                Send(c, round, from, spot, 0f);
                _used.Add(spot);
                var local = round.elevatorTransform.InverseTransformPoint(spot);
                Log(CargoSpit.PutLine(_kind, c.Name, local.x, local.y, local.z, why));
                Finish(c);
            }
        }

        /// <summary>True when an arc from the mouth to just above the threshold has no solid thing on it. Sampled in short segments.</summary>
        public bool ArcClear(CargoDoorInfo door)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            var from = Mouth(door);
            var to = door.Threshold + Vector3.up;
            float dist = Vector3.Distance(from, to);
            float peak = SpitArc.Peak(dist, 1f);
            const int n = 7;
            var prev = from;
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n;
                var p = Vector3.Lerp(from, to, u) + Vector3.up * HopArc.Height(u, peak);
                if (Blocked(prev, p, round)) return false;
                prev = p;
            }
            return !PlayerInDoorway(door);
        }

        private Vector3 Mouth(CargoDoorInfo door)
        {
            var p = _goo.transform.position;
            var toward = door.Threshold - p;
            toward.y = 0f;
            float radius = EquipmentDrop.BodyRadius(_goo);
            return p + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(_goo)) + (toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.zero) * (0.3f * radius);
        }

        private static bool PlayerInDoorway(CargoDoorInfo door) =>
            Physics.CheckSphere(door.Threshold + Vector3.up, 0.5f, 1 << 3, QueryTriggerInteraction.Ignore);

        /// <summary>True when a solid thing lies between the two points. The door panels and the slime do not count.</summary>
        private bool Blocked(Vector3 a, Vector3 b, StartOfRound round)
        {
            var door = ShipClearance.Door;
            var panels = door != null && door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            var dir = b - a;
            foreach (var h in Physics.RaycastAll(a, dir, dir.magnitude, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.isTrigger) continue;
                if (panels != null && h.collider.transform.IsChildOf(panels)) continue;
                if (h.collider.transform.IsChildOf(_goo.transform)) continue;
                return true;
            }
            return false;
        }

        /// <summary>Looks for walkable ship floor inside the doorway. With strict, the line from the mouth must be clear.</summary>
        private bool FindInside(CargoDoorInfo door, StartOfRound round, bool strict, Cargo c, Vector3 mouth, out Vector3 spot)
            => FindFloor(door, round, _used, strict ? (Func<Vector3, bool>)(s => Blocked(door.Threshold + Vector3.up, s + Vector3.up * 0.5f, round)) : null, out spot);

        /// <summary>
        /// Looks for walkable ship floor inside the doorway that is 0.6 m or more from every spot in <paramref name="used"/>.
        /// A candidate for which <paramref name="blocked"/> is true is skipped.
        /// </summary>
        internal static bool FindFloor(CargoDoorInfo door, StartOfRound round, IList<Vector3> used, Func<Vector3, bool>? blocked, out Vector3 spot)
        {
            spot = default;
            float baseY = door.Threshold.y;
            foreach (var (along, lateral) in CargoSpit.Candidates(door.HalfWidth))
            {
                var p = door.Threshold - door.Outward * along + door.Lateral * lateral;
                if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 3f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y <= 0.7f || Mathf.Abs(hit.point.y - baseY) > 0.8f) continue;
                var s = hit.point + Vector3.up * 0.05f;
                if (!ShipClearance.InShip(s)) continue;
                if (ShipWalkMap.Ready && !(ShipWalkMap.OnMap(s, out var kind) && kind == FloorKind.Ship)) continue;
                if (Physics.CheckSphere(s + Vector3.up * 0.25f, 0.2f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                bool taken = false;
                foreach (var u in used) if ((u - s).sqrMagnitude < 0.36f) { taken = true; break; }
                if (taken) continue;
                if (blocked != null && blocked(s)) continue;
                spot = s;
                return true;
            }
            return false;
        }

        /// <summary>Sends the ClientRpc that moves one thing to a ship spot. Every peer credits it and flags it as in the ship.</summary>
        private void Send(Cargo c, StartOfRound round, Vector3 fromWorld, Vector3 spotWorld, float peak)
        {
            var sync = _goo.Sync!;
            var ship = round.elevatorTransform;
            var landing = ship.InverseTransformPoint(spotWorld);
            if (c.Item != null) sync.SpitCargoClientRpc(c.Item.NetworkObject, ship.InverseTransformPoint(fromWorld), landing, peak);
            else sync.SpitBodyClientRpc(c.Player, landing);
        }

        private void LeaveOnDeck(Cargo c, StartOfRound round)
        {
            var sync = _goo.Sync!;
            var origin = _goo.transform.position;
            var spot = EquipmentDrop.FindSpot(origin, origin + Vector3.up * 0.4f, EquipmentDrop.BodyRadius(_goo), false, round, out _);
            if (c.Item != null)
            {
                if (c.PorterHeld)
                {
                    var parent = RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null;
                    _goo.PorterFallClientRpc(c.Item.NetworkObject, parent != null ? parent.InverseTransformPoint(spot) : spot, false);
                }
                else sync.CarryItemClientRpc(c.Item.NetworkObject, false, spot, false);
            }
            else sync.CarryBodyClientRpc(c.Player, false, spot, false);
        }
    }
}
