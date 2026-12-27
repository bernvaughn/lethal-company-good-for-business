using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Ground for a moon with no nav mesh (the Company). A grid of down-casts around the ship is filtered by
    /// ProbeGrid (level, inland, dry, joined to the ship) and by the keep-out rules here (the ship, its deck, the sell desk, blocked
    /// areas). <see cref="Sample"/> asks the nav mesh first, so a moon with a nav mesh behaves as before.
    /// </summary>
    public static class ProbedGround
    {
        private const float DeskKeepMeters = 3f;
        private const int MaxHalf = 110;
        private static readonly RaycastHit[] Hits = new RaycastHit[32];
        private static readonly List<(float y, Vector3 n)> RoomHits = new List<(float y, Vector3 n)>();

        private static ProbeGrid _grid = ProbeGrid.Empty;
        private static int _builtId = int.MinValue;
        private static bool _builtLanded;
        private static bool _builtOk;
        private static float _retryAt;
        private static int _activeId = int.MinValue;
        private static bool _active;

        /// <summary>True when the moon has no nav mesh near the ship, so the probe stands in for it.</summary>
        public static bool Active(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            if (_activeId == id && _active) return true;
            bool on = !NavMesh.SamplePosition(ShipPoint(round), out _, 6f, NavMesh.AllAreas);
            if (on) { _active = true; _activeId = id; }
            else if (_activeId != id) { _active = false; _activeId = id; }
            return _active;
        }

        private static Vector3 ShipPoint(StartOfRound round)
        {
            if (round.groundOutsideShipSpawnPosition != null) return round.groundOutsideShipSpawnPosition.position;
            if (round.shipLandingPosition != null) return round.shipLandingPosition.position;
            return round.elevatorTransform != null ? round.elevatorTransform.position : Vector3.zero;
        }

        /// <summary>Builds the grid when it is due: once in the descent, once more when the ship has landed.</summary>
        public static void Ensure(StartOfRound round)
        {
            if (round == null || round.elevatorTransform == null || !Active(round)) return;
            int id = SlimeLaunch.LandingId;
            bool landed = round.shipHasLanded;
            if (_builtId == id && _builtOk && (_builtLanded || !landed)) return;
            if (_builtId == id && !_builtOk && _builtLanded == landed && Time.realtimeSinceStartup < _retryAt) return;
            Build(round, id, landed);
        }

        public static bool IsGround(Vector3 p)
        {
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return false;
            Ensure(round);
            return _grid.IsGround(p.x, p.z, p.y);
        }

        /// <summary>How many 1 m cells of probed ground lie in a ship-local rectangle (measured in the world, beside the ship). 0 when the probe is off.</summary>
        public static int CountIn(float minX, float maxX, float minZ, float maxZ, StartOfRound round)
        {
            if (!Active(round) || round.elevatorTransform == null) return 0;
            Ensure(round);
            var ship = round.elevatorTransform;
            int count = 0;
            for (float x = minX; x <= maxX; x += 1f)
                for (float z = minZ; z <= maxZ; z += 1f)
                {
                    var w = ship.TransformPoint(new Vector3(x, 0f, z));
                    if (_grid.IsGround(w.x, w.z)) count++;
                }
            return count;
        }

        /// <summary>The nav mesh point within r of p, else (probe active) the nearest probed ground cell within r.</summary>
        public static bool Sample(Vector3 p, float r, out Vector3 hit)
        {
            if (NavMesh.SamplePosition(p, out var h, r, NavMesh.AllAreas)) { hit = h.position; return true; }
            hit = default;
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return false;
            Ensure(round);
            if (!_grid.Nearest(p.x, p.z, r, out var x, out var y, out var z)) return false;
            hit = new Vector3(x, y, z);
            return true;
        }

        /// <summary>Corners of a walk over probed ground, or false when the probe is off or has no route.</summary>
        public static bool TryPath(Vector3 from, Vector3 to, out List<(float x, float z)> corners)
        {
            corners = new List<(float x, float z)>();
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return false;
            Ensure(round);
            return _grid.Path(from.x, from.z, to.x, to.z, out corners);
        }

        private static void Build(StartOfRound round, int id, bool landed)
        {
            float t0 = Time.realtimeSinceStartup;
            var ship = round.elevatorTransform;
            var centre = round.shipLandingPosition != null ? round.shipLandingPosition.position : ship.position;
            var cfg = GoodForBusinessPlugin.ModConfig;
            float reach = Mathf.Max(cfg.TooBigLaunchMaxMeters.Value, Mathf.Max(cfg.LaunchMaxMeters.Value, 40f));
            float hull = 20f;
            if (ShipHullBox.TryGet(round, out var hmin, out var hmax)) hull = Mathf.Max(hmax.x - hmin.x, hmax.z - hmin.z) * 0.5f;
            int half = Mathf.Min(MaxHalf, Mathf.CeilToInt(hull + reach + 2f));
            ForeignStructures.Ensure(round);
            var seed = ShipPoint(round);
            var desk = Object.FindObjectOfType<DepositItemsDesk>();
            var deskPoints = DeskPoints(desk);
            int mask = round.collidersAndRoomMaskAndDefault;
            var local = round.shipLandingPosition != null && !landed ? round.shipLandingPosition : ship;
            bool haveHull = ShipHullBox.TryGet(round, out hmin, out hmax);
            if (landed)
            {
                if (deskPoints.Count > 0) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Keep-out: sell counter and wall hatch, {deskPoints.Count} points, {DeskKeepMeters:0} m round each (first at ({deskPoints[0].x:0}, {deskPoints[0].z:0})).");
                if (haveHull) GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Keep-out: ship hull box {hmax.x - hmin.x:0.0} x {hmax.z - hmin.z:0.0} m, plus 0.5 m (the ship's door path and ramp are kept clear in the spot check).");
            }

            var grid = ProbeGrid.Build(half, 1f, centre.x, centre.z, seed.x, seed.z, (ix, iz) =>
            {
                float x = centre.x + ix, z = centre.z + iz;
                var origin = new Vector3(x, centre.y + 15f, z);
                int n = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, 45f, Physics.AllLayers, QueryTriggerInteraction.Collide);
                bool have = false, water = false, farBelow = false;
                float bestY = float.MinValue, waterY = float.MinValue;
                Vector3 normal = Vector3.up;
                bool inCasino = CasinoWatch.InteriorColumn(x, z, out float roomMin, out float roomMax);
                RoomHits.Clear();
                for (int i = 0; i < n; i++)
                {
                    var h = Hits[i];
                    var col = h.collider;
                    if (col == null) continue;
                    if (col.isTrigger)
                    {
                        var q = col.GetComponent<QuicksandTrigger>() ?? col.GetComponentInParent<QuicksandTrigger>();
                        if (q != null && q.isWater) { water = true; waterY = Mathf.Max(waterY, h.point.y); }
                        continue;
                    }
                    if (col.transform.IsChildOf(ship)) continue;
                    if ((mask & (1 << col.gameObject.layer)) == 0) continue;
                    if (col.GetComponentInParent<GrabbableObject>() != null || col.GetComponentInParent<EnemyAI>() != null
                        || col.GetComponentInParent<PlayerControllerB>() != null) continue;
                    if (inCasino) RoomHits.Add((h.point.y, h.normal));
                    if (h.point.y > bestY) { bestY = h.point.y; normal = h.normal; have = true; }
                }
                if (inCasino && RoomHits.Count > 0)
                {
                    // Under the casino roof the highest hit is the roof. The floor is the lowest hit in the room.
                    var ys = new List<float>(RoomHits.Count);
                    foreach (var r in RoomHits) ys.Add(r.y);
                    if (InteriorFloor.Pick(ys, roomMin, roomMax, out float floorY))
                    {
                        bestY = floorY; have = true;
                        foreach (var r in RoomHits) if (Mathf.Abs(r.y - floorY) < 0.01f) { normal = r.n; break; }
                    }
                }
                if (!have) return new ProbeCell { OpenSea = true };
                var world = new Vector3(x, bestY, z);
                bool keep = false;
                if (haveHull)
                {
                    var l = local.InverseTransformPoint(world);
                    keep |= ShipHull.Distance((l.x, l.z), hmin, hmax) < 0.5f;
                }
                keep |= GoodForBusinessAPI.IsWanderBlocked(world);
                farBelow = !keep && bestY < centre.y - 4f;
                for (int k = 0; k < deskPoints.Count && !keep; k++)
                {
                    float dx = deskPoints[k].x - x, dz = deskPoints[k].z - z;
                    keep = dx * dx + dz * dz < DeskKeepMeters * DeskKeepMeters;
                }
                return new ProbeCell { Hit = true, Y = bestY, NormalY = normal.y, Water = water && waterY >= bestY - 0.05f, KeepOut = keep, OpenSea = farBelow };
            });

            _grid = grid;
            _builtId = id; _builtLanded = landed; _builtOk = grid.Count > 0;
            _retryAt = Time.realtimeSinceStartup + 1f;
            if (cfg.DebugLogging.Value && (grid.Count > 0 || landed))
            {
                var s = grid.Stats;
                GoodForBusinessPlugin.Log.LogInfo(
                    $"[GoodForBusiness] Ground probe used ({(landed ? "landed" : "descent")}): {s.Ground} ground nodes, dropped {s.DroppedEdge} edge, {s.Water} water ({s.WaterTrigger} water trigger, {s.OpenSea} open sea), {s.DroppedKeepOut} keep-out, {(Time.realtimeSinceStartup - t0) * 1000f:0} ms.");
            }
        }

        /// <summary>The sell desk, its trigger, the wall hatch and the bell side. No desk: no zone.</summary>
        private static List<Vector3> DeskPoints(DepositItemsDesk? desk)
        {
            var list = new List<Vector3>();
            if (desk == null) return list;
            list.Add(desk.transform.position);
            if (desk.triggerCollider != null)
            {
                var b = desk.triggerCollider.bounds;
                list.Add(b.center);
                list.Add(b.min);
                list.Add(b.max);
            }
            if (desk.doorWindowAudio != null) list.Add(desk.doorWindowAudio.transform.position);
            if (desk.wallAudio != null) list.Add(desk.wallAudio.transform.position);
            return list;
        }
    }
}
