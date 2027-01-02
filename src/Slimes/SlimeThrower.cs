using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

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
    /// Host only. The one thrower every delivering slime uses. It throws its cargo onto the ship deck, one thing at a time:
    /// from the doorway when the slime got there, else from outside through the open door, else in an arc over the hull.
    /// Every thing ends on the ship floor. The rules are in <see cref="SlimeThrow"/>. Each runner owns one thrower.
    /// </summary>
    internal sealed class SlimeThrower
    {
        private readonly BusinessGooAI _goo;
        private readonly Queue<Cargo> _queue = new Queue<Cargo>();
        private readonly List<Vector3> _used = new List<Vector3>();
        private readonly List<(float x, float z)> _items = new List<(float x, float z)>();
        private readonly List<(float x, float z)> _players = new List<(float x, float z)>();
        private readonly List<(float x, float z)> _usedLocal = new List<(float x, float z)>();
        private string _kind = "";
        private float _last = -99f;

        public SlimeThrower(BusinessGooAI goo) { _goo = goo; }

        public bool Busy => _queue.Count > 0;

        private static void Log(string text) { if (ModLog.DebugOn) ModLog.Debug(text); }

        public void Begin(string kind, IEnumerable<Cargo> cargo)
        {
            _kind = kind;
            _queue.Clear();
            _used.Clear();
            _usedLocal.Clear();
            foreach (var c in cargo) if (c.Valid) _queue.Enqueue(c);
            _last = -99f;
            SnapshotDeck();
        }

        /// <summary>What has not left yet, so a hit or a flee can put it down in the old way.</summary>
        public List<Cargo> TakeRemaining()
        {
            var list = new List<Cargo>(_queue);
            _queue.Clear();
            return list;
        }

        /// <summary>Call on each AI tick. Throws at most one thing each gap. True when the queue is empty.</summary>
        public bool Tick()
        {
            if (_queue.Count == 0) return true;
            if (!CargoSpit.GapElapsed(Time.time, _last)) return false;
            var c = _queue.Dequeue();
            _last = Time.time;
            if (c.Valid) SendOne(c);
            return _queue.Count == 0;
        }

        /// <summary>Once per delivery: where the loose items and the players are, in ship-local metres. The spot search reads this.</summary>
        private void SnapshotDeck()
        {
            _items.Clear();
            _players.Clear();
            var round = StartOfRound.Instance;
            var ship = round != null ? round.elevatorTransform : null;
            if (round == null || ship == null) return;
            var mine = new HashSet<GrabbableObject>();
            foreach (var c in _queue) if (c.Item != null) mine.Add(c.Item);
            foreach (var g in Object.FindObjectsOfType<GrabbableObject>())
            {
                if (g == null || mine.Contains(g) || g.isHeld || g.isHeldByEnemy || g.isPocketed || !g.isInShipRoom) continue;
                var l = ship.InverseTransformPoint(g.transform.position);
                _items.Add((l.x, l.z));
            }
            if (round.allPlayerScripts == null) return;
            foreach (var pl in round.allPlayerScripts)
            {
                if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                var l = ship.InverseTransformPoint(pl.transform.position);
                _players.Add((l.x, l.z));
            }
        }

        private void SendOne(Cargo c)
        {
            var round = StartOfRound.Instance;
            var sync = _goo.Sync;
            if (round == null || sync == null || round.elevatorTransform == null) return;
            bool hasDoor = CargoDoor.TryGet(_goo, round, out var door);
            bool doorOpen = hasDoor && round.shipHasLanded && !round.hangarDoorsClosed;
            bool inZone = hasDoor && !_goo.IsTooBig
                && SlimeThrow.InDoorwayZone(Flat(_goo.transform.position, door.Threshold), EquipmentDrop.BodyRadius(_goo), _goo.OnDeckOrRamp(round));
            bool lineClear = false;
            Vector3 mouth = Mouth(hasDoor ? door.Threshold : _goo.transform.position);
            if (doorOpen) lineClear = !Blocked(mouth, door.Threshold + Vector3.up, round) && !PlayerInDoorway(door);
            Vector3 spot = default;
            bool found = hasDoor && FindInside(door, round, false, out spot);
            var from = SlimeThrow.Decide(inZone, doorOpen, lineClear, found);
            if (from == ThrowFrom.ThroughDoor)
            {
                if (FindInside(door, round, true, out var clearSpot)) spot = clearSpot;
                else from = ThrowFrom.OverHull;
            }
            float peak = 0f;
            if (from == ThrowFrom.OverHull)
            {
                if (!found && !(hasDoor && ShipWalkMap.NearestShipFloor(door.Threshold - door.Outward * 1.5f, out spot))) spot = ShipWalkMap.InsideDoor(round);
                mouth = _goo.transform.position + Vector3.up * (0.8f * EquipmentDrop.BodyHeight(_goo));
                var ship = round.elevatorTransform;
                if (ShipHullBox.TryGetTop(round, out float top))
                {
                    var a = ship.InverseTransformPoint(mouth);
                    var b = ship.InverseTransformPoint(spot);
                    peak = LaunchPath.PeakClearing(Vector3.Distance(a, b), a.y, b.y, top);
                }
            }
            Send(c, round, mouth, spot, peak, true);
            _used.Add(spot);
            var local = round.elevatorTransform.InverseTransformPoint(spot);
            _usedLocal.Add((local.x, local.z));
            SlimeThrow.Tally.Count(from);
            Log(SlimeThrow.Line(_kind, c.Name, from, local.x, local.y, local.z));
            Finish(c);
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static void Finish(Cargo c)
        {
            if (c.Item != null) FinishedCargo.Add(c.Item);
            else FinishedCargo.AddBody(c.Player);
        }

        /// <summary>
        /// Take-off or recall: the ship is leaving, so everything is pulled onto clear ship floor inside the doorway now,
        /// with no gap, no arc and no door check. This is not a throw. It never uses the outside door point.
        /// </summary>
        public void PullAboardNow(string kind, IEnumerable<Cargo> cargo, string why)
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
                bool found = hasDoor && FindInside(door, round, false, out spot);
                if (!found && hasDoor && ShipWalkMap.NearestShipFloor(door.Threshold - door.Outward * 1.5f, out var near)) { spot = near; found = true; }
                if (!found) spot = ShipWalkMap.InsideDoor(round);
                var from = c.Item != null ? c.Item.transform.position : _goo.transform.position + Vector3.up;
                Send(c, round, from, spot, 0f, false);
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
            var from = Mouth(door.Threshold);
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

        private Vector3 Mouth(Vector3 target)
        {
            var p = _goo.transform.position;
            var toward = target - p;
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

        /// <summary>
        /// Looks for walkable ship floor inside the doorway for one thrown thing. It is clear of the door lane and the stations,
        /// of every loose item, spot in use and player (<see cref="SlimeThrow.SpotFree"/>). With strict, the line from the threshold must be clear.
        /// The first pass keeps the full gap between things. A crowded deck takes a second pass with a small gap.
        /// </summary>
        private bool FindInside(CargoDoorInfo door, StartOfRound round, bool strict, out Vector3 spot)
        {
            var ship = round.elevatorTransform;
            foreach (float gap in new[] { SlimeThrow.EdgeGap, SlimeThrow.CrowdedEdgeGap })
            {
                bool Rejected(Vector3 s)
                {
                    if (strict && Blocked(door.Threshold + Vector3.up, s + Vector3.up * 0.5f, round)) return true;
                    var l = ship.InverseTransformPoint(s);
                    return !SlimeThrow.SpotFree(l.x, l.z, (_, _) => ShipStackSpots.BlockedWhy(round, s, SlimeThrow.ItemRadius).Length > 0,
                        _items, _usedLocal, _players, gap);
                }
                if (FindFloor(door, round, _used, Rejected, out spot)) return true;
            }
            spot = default;
            return false;
        }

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

        /// <summary>
        /// Sends the ClientRpc that moves one thing to a ship spot. Every peer credits it and flags it as in the ship.
        /// A throw winds up first. A pull aboard does not.
        /// </summary>
        private void Send(Cargo c, StartOfRound round, Vector3 fromWorld, Vector3 spotWorld, float peak, bool wind)
        {
            var sync = _goo.Sync!;
            var ship = round.elevatorTransform;
            var landing = ship.InverseTransformPoint(spotWorld);
            if (c.Item != null)
            {
                if (wind) sync.ThrowCargoClientRpc(c.Item.NetworkObject, ship.InverseTransformPoint(fromWorld), landing, peak, SlimeThrow.WindUpSeconds);
                else sync.SpitCargoClientRpc(c.Item.NetworkObject, ship.InverseTransformPoint(fromWorld), landing, peak);
            }
            else sync.SpitBodyClientRpc(c.Player, landing);
        }
    }
}
