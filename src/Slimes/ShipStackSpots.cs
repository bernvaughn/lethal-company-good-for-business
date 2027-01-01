using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Where a stack may stand inside the ship, and how high the ceiling is over a spot.
    /// The keep-clear list (stations, door lane) is built once per walk map build and re-read every <see cref="ScanSeconds"/>.
    /// Headroom is a sphere cast up plus the undersides of ship renderers (lamps, the monitor wall), cached per spot until the build changes.
    /// </summary>
    internal static class ShipStackSpots
    {
        private const float ScanSeconds = 10f;
        private const float MaxCast = 12f;
        private static readonly ShipStackSpot Keep = new ShipStackSpot();
        private static readonly List<float[]> Boxes = new List<float[]>();
        private static readonly Dictionary<(int, int, int, int), float> Cache = new Dictionary<(int, int, int, int), float>();
        private static readonly Dictionary<(int, int, int, int, int), bool> BlockedCache = new Dictionary<(int, int, int, int, int), bool>();
        private static readonly Dictionary<(int, int, int, int), string> Source = new Dictionary<(int, int, int, int), string>();
        private static readonly List<string> Labels = new List<string>();
        private static int _build = -1, _hash;
        private static float _nextScan;

        /// <summary>Counted work for the benchmark and the log.</summary>
        public static int HeadroomCasts { get; private set; }
        public static int KeepClearBuilds { get; private set; }
        public static int BlockedChecks { get; private set; }
        /// <summary>Bumps when the keep-clear list changed. A stack that formed under an older version is checked again.</summary>
        public static int Version { get; private set; }

        public static void Reset() { Keep.Clear(); Labels.Clear(); Boxes.Clear(); Cache.Clear(); BlockedCache.Clear(); Source.Clear(); _build = -1; _hash = 0; _nextScan = 0f; }

        private static void Ensure(StartOfRound round)
        {
            var ship = round.elevatorTransform;
            if (ship == null) return;
            int build = ShipWalkMap.BuildId;
            if (build == _build && Time.time < _nextScan) return;
            _nextScan = Time.time + ScanSeconds;
            bool newBuild = build != _build;
            _build = build;
            if (newBuild) { Cache.Clear(); Source.Clear(); BlockedCache.Clear(); CollectBoxes(ship); }
            Rebuild(round, ship);
        }

        private static bool IsSlimeOrItem(Component c) =>
            c.GetComponentInParent<BusinessGooAI>() != null || c.GetComponentInParent<BabySlime>() != null || c.GetComponentInParent<GrabbableObject>() != null;

        private static void Rebuild(StartOfRound round, Transform ship)
        {
            var list = new List<(float, float)>();
            var names = new List<string>();
            foreach (var t in ship.GetComponentsInChildren<InteractTrigger>(true))
            {
                if (t == null || IsSlimeOrItem(t)) continue;
                var l = ship.InverseTransformPoint(t.transform.position);
                list.Add((l.x, l.z));
                names.Add("Trigger:" + t.name);
            }
            AddOne(list, names, "Terminal", ship, Object.FindObjectOfType<Terminal>());
            AddOne(list, names, "Lever", ship, Object.FindObjectOfType<StartMatchLever>());
            foreach (var c in Object.FindObjectsOfType<ItemCharger>()) AddOne(list, names, "Charger", ship, c);
            foreach (var s in Object.FindObjectsOfType<UnlockableSuit>()) AddOne(list, names, "Suit", ship, s);
            if (round.rightmostSuitPosition != null)
            {
                var rack = ship.InverseTransformPoint(round.rightmostSuitPosition.position);
                list.Add((rack.x, rack.z));
                names.Add("SuitRack");
            }
            int hash = list.Count;
            foreach (var (x, z) in list) hash = hash * 31 + Mathf.RoundToInt(x * 10f) * 7 + Mathf.RoundToInt(z * 10f);
            Keep.Clear();
            Labels.Clear();
            foreach (var (x, z) in list) Keep.AddStation(x, z);
            Labels.AddRange(names);
            if (ShipExit.TryThresholdWorld(round, out var thr) && round.shipInnerRoomBounds != null)
            {
                var a = ship.InverseTransformPoint(thr);
                var c = ship.InverseTransformPoint(round.shipInnerRoomBounds.bounds.center);
                Keep.SetLane(a.x, a.z, c.x, c.z);
            }
            KeepClearBuilds++;
            if (hash != _hash) { _hash = hash; Version++; }
        }

        private static void AddOne(List<(float, float)> list, List<string> names, string label, Transform ship, Component? c)
        {
            if (c == null) return;
            var l = ship.InverseTransformPoint(c.transform.position);
            list.Add((l.x, l.z));
            names.Add(label);
        }

        /// <summary>Which keep-clear place holds this spot, for the log: "Station:Terminal", "Station:Trigger:<name>", "DoorLane" or "Opening". Empty when none.</summary>
        public static string BlockedWhy(StartOfRound round, Vector3 world, float radius)
        {
            Ensure(round);
            var ship = round.elevatorTransform;
            if (ship == null) return "";
            var l = ship.InverseTransformPoint(world);
            switch (Keep.BlockedBy(l.x, l.z, radius, out int at))
            {
                case KeepClearKind.Station: return "Station:" + (at >= 0 && at < Labels.Count ? Labels[at] : "?");
                case KeepClearKind.Lane: return "DoorLane";
            }
            return ShipWalkMap.Ready && ShipWalkMap.OverlapsOpening(world, radius + ShipStackSpot.PlayerWidth / 2f) ? "Opening" : "";
        }

        private static void CollectBoxes(Transform ship)
        {
            Boxes.Clear();
            foreach (var r in ship.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || IsSlimeOrItem(r)) continue;
                var b = r.bounds;
                if (b.size.x < 0.2f && b.size.z < 0.2f) continue;
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var l = ship.InverseTransformPoint(corner);
                    minX = Mathf.Min(minX, l.x); maxX = Mathf.Max(maxX, l.x);
                    minY = Mathf.Min(minY, l.y); maxY = Mathf.Max(maxY, l.y);
                    minZ = Mathf.Min(minZ, l.z); maxZ = Mathf.Max(maxZ, l.z);
                }
                Boxes.Add(new[] { minX, maxX, minY, maxY, minZ, maxZ });
            }
        }

        /// <summary>True when a base of this radius at this world spot would stand in a keep-clear place, or narrow a walkway below a player.</summary>
        public static bool Blocked(StartOfRound round, Vector3 world, float radius)
        {
            Ensure(round);
            var ship = round.elevatorTransform;
            if (ship == null) return true;
            var l = ship.InverseTransformPoint(world);
            var key = (_build, Version, Mathf.RoundToInt(l.x * 10f), Mathf.RoundToInt(l.z * 10f), Mathf.RoundToInt(radius * 10f));
            if (BlockedCache.TryGetValue(key, out bool known)) return known;
            BlockedChecks++;
            bool blocked = BlockedNow(world, l, radius);
            if (ShipWalkMap.Ready) BlockedCache[key] = blocked; // the walkway test needs the map: no answer is kept without it
            return blocked;
        }

        /// <summary>The cached answers for a spot, with no physics and no keep-clear rebuild. Unknown gives false for both.</summary>
        public static void TryCached(StartOfRound round, Vector3 world, float radius, out bool blocked, out bool hasHeadroom, out float headroom)
        {
            blocked = false; hasHeadroom = false; headroom = 0f;
            var ship = round.elevatorTransform;
            if (ship == null) return;
            var l = ship.InverseTransformPoint(world);
            if (BlockedCache.TryGetValue((_build, Version, Mathf.RoundToInt(l.x * 10f), Mathf.RoundToInt(l.z * 10f), Mathf.RoundToInt(radius * 10f)), out bool b)) blocked = b;
            hasHeadroom = Cache.TryGetValue((_build, Mathf.RoundToInt(l.x * 10f), Mathf.RoundToInt(l.y * 10f), Mathf.RoundToInt(l.z * 10f)), out headroom);
        }

        /// <summary>Where the cached ceiling at this spot came from: "cast" (a solid) or "renderer" (a lamp or monitor wall box).</summary>
        public static string HeadroomSource(StartOfRound round, Vector3 foot)
        {
            var ship = round.elevatorTransform;
            if (ship == null) return "none";
            var l = ship.InverseTransformPoint(foot);
            return Source.TryGetValue((_build, Mathf.RoundToInt(l.x * 10f), Mathf.RoundToInt(l.y * 10f), Mathf.RoundToInt(l.z * 10f)), out var s) ? s : "unknown";
        }

        private static bool BlockedNow(Vector3 world, Vector3 l, float radius)
        {
            if (Keep.Blocked(l.x, l.z, radius)) return true;
            return ShipWalkMap.Ready && ShipWalkMap.OverlapsOpening(world, radius + ShipStackSpot.PlayerWidth / 2f);
        }

        /// <summary>Free metres above the feet at this spot, cached per build and spot (0.1 m).</summary>
        public static float Headroom(StartOfRound round, Vector3 foot, float radius)
        {
            Ensure(round);
            var ship = round.elevatorTransform;
            if (ship == null) return 0f;
            var l = ship.InverseTransformPoint(foot);
            var key = (_build, Mathf.RoundToInt(l.x * 10f), Mathf.RoundToInt(l.y * 10f), Mathf.RoundToInt(l.z * 10f));
            if (Cache.TryGetValue(key, out float cached)) return cached;
            HeadroomCasts++;
            float cast = MaxCast;
            float r = Mathf.Max(0.1f, radius * 0.9f);
            var origin = foot + Vector3.up * (0.3f + r);
            if (Physics.SphereCast(origin, r, Vector3.up, out var hit, MaxCast, ShipClearance.BodyMask(round), QueryTriggerInteraction.Ignore))
                cast = hit.point.y - foot.y;
            float head = ShipStackSpot.Headroom(cast, l.y, l.x, l.z, radius, Boxes);
            Cache[key] = head;
            Source[key] = head < cast - 0.01f ? "renderer" : "cast";
            return head;
        }
    }
}
