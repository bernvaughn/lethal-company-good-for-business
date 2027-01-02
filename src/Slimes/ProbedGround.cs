using System.Collections.Generic;
using System.Threading.Tasks;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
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
        private static readonly RaycastHit[] Hits = new RaycastHit[128];
        private static readonly List<(float y, Vector3 n, bool old, string note)> Cols = new List<(float y, Vector3 n, bool old, string note)>();
        private static readonly List<(float y, Vector3 n)> RoomHits = new List<(float y, Vector3 n)>();

        private static ProbeGrid _grid = ProbeGrid.Empty;
        private static int _gridId = int.MinValue;
        private static SliceRunner? _job;
        private static int _jobId, _pumpedFrame = -1;
        private static bool _jobLanded;

        /// <summary>The grid of this landing. An older landing's grid is not read: its cells lie somewhere else.</summary>
        private static ProbeGrid Grid => _gridId == SlimeLaunch.LandingId ? _grid : ProbeGrid.Empty;

        /// <summary>True while a grid is being built over frames.</summary>
        public static bool Building => _job != null;

        /// <summary>True when this landing's grid is built and holds ground. Until then every probe sample fails.</summary>
        /// <summary>True when every build of this phase failed and none runs now: no grid will come.</summary>
        public static bool GaveUp => _job == null && _builds >= MaxBuildsPerPhase && !GridReady;

        public static bool GridReady => _gridId == SlimeLaunch.LandingId && _builtId == _gridId && _builtOk;
        private static int _builtId = int.MinValue;
        private static bool _builtLanded;
        private static bool _builtOk;
        private const int MaxBuildsPerPhase = 3;
        private static int _builds, _lastFailureFrame;
        private static float _retryAt;
        private static int _activeId = int.MinValue;

        private static float? _started;
        private static int _jobs, _frames;
        private static double _work, _longest;

        public static void BeginLanding()
        {
            if (ModLog.DebugOn && GoodForBusinessPlugin.ModConfig.LaunchOnLanding.Value)
                _writer.DeferUntilPlan();
            _started = null;
            _columnTime = null;
            _jobs = _frames = _builds = 0;
            _work = _longest = 0;
            _job = null;
            _activeId = int.MinValue;
        }

        public static string TimingLine(float elapsed, float waited, string reason)
        {
            float? delay = _started - (LandedShipPose.DescentStarted ? LandedShipPose.DescentStartTime : SlimeLaunch.LandingStartTime);
            string columns = !ModLog.DebugOn ? "off"
                : _columnTime ?? (_job != null ? "pending" : "idle");
            return LandingProbeWait.Line(elapsed, waited, reason, delay, _jobs, _frames, _work, _longest, columns);
        }

        /// <summary>True when the moon has no nav mesh near the ship, so the probe stands in for it.</summary>
        public static bool Active(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            if (round.inShipPhase || round.shipIsLeaving || (!round.shipHasLanded && !LandedShipPose.DescentStarted)) return false;
            if (_activeId == id) return true;
            var point = ShipPoint(round);
            if (NavMesh.SamplePosition(point, out _, 6f, NavMesh.AllAreas)) return false;
            _activeId = id;
            ModLog.Debug($"Ground probe active: no nav mesh within 6 m of {point}, landed {round.shipHasLanded}.");
            return true;
        }

        private static Vector3 ShipPoint(StartOfRound round)
        {
            if (round.groundOutsideShipSpawnPosition != null)
            {
                // In the descent the ship is still in the air and its door ground point rides with it. The landed pose says where it will stand.
                var gp = round.groundOutsideShipSpawnPosition;
                if (!round.shipHasLanded && LandedShipPose.HasPose && round.elevatorTransform != null && gp.IsChildOf(round.elevatorTransform))
                    return LandedShipPose.ToWorld(round, round.elevatorTransform.InverseTransformPoint(gp.position));
                return gp.position;
            }
            if (round.shipLandingPosition != null) return round.shipLandingPosition.position;
            return round.elevatorTransform != null ? round.elevatorTransform.position : Vector3.zero;
        }

        /// <summary>Builds the grid when it is due: once in the descent, once more when the ship has landed.</summary>
        public static void Ensure(StartOfRound round)
        {
            if (round == null || round.elevatorTransform == null || !Active(round)) return;
            int id = SlimeLaunch.LandingId;
            bool landed = round.shipHasLanded;
            if (_job != null)
            {
                if (_jobId != id) _job = null; // a new landing: the old job is of no use
                else return; // the job pumps under its own grant, never inside this call
            }
            if (_builtId == id && _builtOk && (_builtLanded || !landed)) return;
            // Touchdown gets its own attempts because the ground may load after the descent.
            if (_builtId != id || _builtLanded != landed) _builds = 0;
            if (_builds >= MaxBuildsPerPhase) return;
            if (_builds > 0 && (Time.realtimeSinceStartup < _retryAt || Time.frameCount <= _lastFailureFrame + 1)) return;
            _builds++;
            _started ??= Time.time;
            _jobs++;
            _jobId = id; _jobLanded = landed;
            _job = new SliceRunner(Build(round, id, landed));
        }

        /// <summary>Runs the grid job for this frame, once per frame, within the shared time budget.</summary>
        public static void Pump()
        {
            ForeignStructures.Pump();
            if (_job == null || _pumpedFrame == Time.frameCount) return;
            _pumpedFrame = Time.frameCount;
            var job = _job;
            double before = job.TotalMs;
            int frames = job.Frames;
            SliceTime.Run(job, SliceTime.Probe);
            _work += job.TotalMs - before;
            _frames += job.Frames - frames;
            _longest = System.Math.Max(_longest, job.LongestMs);
            if (!job.Done) return;
            _job = null;
            if (job.Error != null || !_builtOk)
            {
                _lastFailureFrame = Time.frameCount;
                _retryAt = Time.realtimeSinceStartup + 1f;
                if (_builds == MaxBuildsPerPhase)
                    ModLog.Warn($"Ground probe gave up after {_builds} builds ({(_jobLanded ? "landed" : "descent")}).");
            }
            if (job.Error != null)
            {
                ModLog.WarnEvery($"Ground probe problem (job {_jobs}, {job.Summary()}): {job.Error.Message}");
                _builtId = _jobId; _builtLanded = _jobLanded; _builtOk = false;
                return;
            }
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (!_builtOk && !_jobLanded)
                ModLog.Debug($"Ground probe failed (descent): {_logStats}, {job.Summary()}.");
            else if (ModLog.DebugOn)
                ModLog.Debug($"Ground probe used ({(_jobLanded ? "landed" : "descent")}): {_logStats}, {job.Summary()}.");
        }

        private static string _logStats = "";

        /// <summary>Ground nodes of the last probe grid, for the Gordion landing line.</summary>
        public static int LastGroundNodes { get; private set; }

        public static bool IsGround(Vector3 p)
        {
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return false;
            Ensure(round);
            return Grid.IsGround(p.x, p.z, p.y);
        }

        /// <summary>Ground at the point at any height the probe saw in its column, within the tolerance.</summary>
        public static bool IsGroundAny(Vector3 p, float tol)
        {
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return false;
            Ensure(round);
            return Grid.IsGroundAny(p.x, p.z, p.y, tol);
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
                    if (Grid.IsGround(w.x, w.z)) count++;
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
            if (!Grid.Nearest(p.x, p.z, r, out var x, out var y, out var z)) return false;
            hit = new Vector3(x, y, z);
            return true;
        }

        /// <summary>Probed ground cells within r of the point, nearest first. Empty when the probe is off.</summary>
        public static List<(float x, float y, float z)> GroundNear(Vector3 p, float r)
        {
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return new List<(float, float, float)>();
            Ensure(round);
            return Grid.GroundWithin(p.x, p.z, r);
        }

        /// <summary>Corners of a walk over probed ground, or false when the probe is off or has no route.</summary>
        public static bool TryPath(Vector3 from, Vector3 to, out List<(float x, float z)> corners)
        {
            corners = new List<(float x, float z)>();
            var round = StartOfRound.Instance;
            if (round == null || !Active(round)) return false;
            Ensure(round);
            return Grid.Path(from.x, from.z, to.x, to.z, out corners);
        }

        private static System.Collections.IEnumerator Build(StartOfRound round, int id, bool landed)
        {
            var ship = round.elevatorTransform;
            var centre = round.shipLandingPosition != null ? round.shipLandingPosition.position : ship.position;
            var cfg = GoodForBusinessPlugin.ModConfig;
            float reach = Mathf.Max(cfg.TooBigLaunchMaxMeters.Value, Mathf.Max(cfg.LaunchMaxMeters.Value, 40f));
            float hull = 20f;
            if (ShipHullBox.TryGet(round, out var hmin, out var hmax)) hull = Mathf.Max(hmax.x - hmin.x, hmax.z - hmin.z) * 0.5f;
            int half = Mathf.Min(MaxHalf, Mathf.CeilToInt(hull + reach + 2f));
            ForeignStructures.Request(round);
            while (ForeignStructures.Pending) yield return SliceRunner.Wait("structures wait");
            yield return "setup";
            var seed = ShipPoint(round);
            var desk = Object.FindObjectOfType<DepositItemsDesk>();
            var deskPoints = DeskPoints(desk);
            yield return "sell desk";
            int mask = FloorMask.Of(round);
            int oldMask = round.collidersAndRoomMaskAndDefault;
            var offLayers = new Dictionary<int, int>();
            var local = round.shipLandingPosition != null && !landed ? round.shipLandingPosition : ship;
            bool haveHull = ShipHullBox.TryGet(round, out hmin, out hmax);
            if (landed)
            {
                if (deskPoints.Count > 0) ModLog.Debug($"Keep-out: sell counter and wall hatch, {deskPoints.Count} points, {DeskKeepMeters:0} m round each (first at ({deskPoints[0].x:0}, {deskPoints[0].z:0})).");
                if (haveHull) ModLog.Debug($"Keep-out: ship hull box {hmax.x - hmin.x:0.0} x {hmax.z - hmin.z:0.0} m, plus 0.5 m (the ship's door path and ramp are kept clear in the spot check).");
            }

            int newLayerWins = 0;
            float refFloor = float.NaN;
            bool record = ModLog.DebugOn;
            var notes = new Dictionary<int, string[]>();
            ProbeHit[]? lastAlts = null;
            ProbeCell SampleCell(int ix, int iz)
            {
                float x = centre.x + ix, z = centre.z + iz;
                var origin = new Vector3(x, centre.y + 15f, z);
                int n = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, 60f, Physics.AllLayers, QueryTriggerInteraction.Collide);
                bool have = false, water = false;
                float bestY = float.MinValue, waterY = float.MinValue;
                Vector3 normal = Vector3.up;
                bool inCasino = CasinoWatch.InteriorColumn(x, z, out float roomMin, out float roomMax);
                RoomHits.Clear();
                Cols.Clear();
                bool anyTop = false; int topLayer = 0; float topY = float.MinValue;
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
                    int layer = col.gameObject.layer;
                    if ((mask & (1 << layer)) == 0)
                    {
                        if (h.point.y > topY && h.point.y > bestY) { anyTop = true; topLayer = layer; topY = h.point.y; }
                        continue;
                    }
                    if (col.GetComponentInParent<GrabbableObject>() != null || col.GetComponentInParent<EnemyAI>() != null
                        || col.GetComponentInParent<PlayerControllerB>() != null) continue;
                    if (inCasino) RoomHits.Add((h.point.y, h.normal));
                    Cols.Add((h.point.y, h.normal, (oldMask & (1 << layer)) != 0, record ? $"{layer}:{col.name}" : ""));
                    if (h.point.y > bestY) { bestY = h.point.y; normal = h.normal; have = true; }
                }
                if (Cols.Count > 0)
                {
                    var ysAll = new List<float>(Cols.Count);
                    foreach (var c in Cols) ysAll.Add(c.y);
                    // The floor is the standable hit nearest the real dock floor (the seed's), never the landing point's height.
                    int pick = ProbeSurface.Pick(ysAll, float.IsNaN(refFloor) ? centre.y : refFloor);
                    bestY = Cols[pick].y; normal = Cols[pick].n; have = true;
                    if (!Cols[pick].old) newLayerWins++;
                }
                // Every standable hit of the column, lowest first, for the step-aware flood.
                ProbeHit[]? alts = null;
                string[]? altNotes = null;
                if (Cols.Count > 1)
                {
                    var order = new List<int>();
                    for (int i = 0; i < Cols.Count; i++)
                    {
                        if (!float.IsNaN(refFloor) && Cols[i].y < refFloor - 6f) continue; // a sea bed, not a floor
                        order.Add(i);
                    }
                    order.Sort((a, b) => Cols[a].y.CompareTo(Cols[b].y));
                    if (order.Count > 1)
                    {
                        alts = new ProbeHit[order.Count];
                        altNotes = new string[order.Count];
                        for (int i = 0; i < order.Count; i++) { alts[i] = new ProbeHit { Y = Cols[order[i]].y, NormalY = Cols[order[i]].n.y }; altNotes[i] = Cols[order[i]].note; }
                    }
                }
                lastAlts = alts;
                if (anyTop && topY > bestY + 0.01f) { offLayers.TryGetValue(topLayer, out int oc); offLayers[topLayer] = oc + 1; }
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
                for (int k = 0; k < deskPoints.Count && !keep; k++)
                {
                    float dx = deskPoints[k].x - x, dz = deskPoints[k].z - z;
                    keep = dx * dx + dz * dz < DeskKeepMeters * DeskKeepMeters;
                }
                if (record && alts != null && altNotes != null) notes[ProbeGrid.CellIndex(half, ix, iz)] = altNotes;
                else if (record && Cols.Count == 1) notes[ProbeGrid.CellIndex(half, ix, iz)] = new[] { Cols[0].note };
                return new ProbeCell { Hit = true, Y = bestY, NormalY = normal.y, Water = water && waterY >= bestY - 0.05f, KeepOut = keep, Alts = alts };
            }

            // The seed floor: the real dock under the ship's door point, found before the grid so every column picks relative to it.
            {
                int sx = Mathf.Clamp(Mathf.RoundToInt(seed.x - centre.x), -half, half), sz = Mathf.Clamp(Mathf.RoundToInt(seed.z - centre.z), -half, half);
                SampleCell(sx, sz);
                if (Cols.Count > 0)
                {
                    float bd = float.MaxValue;
                    foreach (var c in Cols) { float d = Mathf.Abs(c.y - seed.y); if (d < bd) { bd = d; refFloor = c.y; } }
                }
                notes.Clear();
            }
            yield return "seed floor";
            var cells = new ProbeCell[(half * 2 + 1) * (half * 2 + 1)];
            int sampled = 0;
            for (int iz = -half; iz <= half; iz++)
                for (int ix = -half; ix <= half; ix++)
                {
                    cells[ProbeGrid.CellIndex(half, ix, iz)] = SampleCell(ix, iz);
                    if (++sampled % 32 == 0) yield return "grid columns";
                }
            yield return "grid finish";
            var grid = ProbeGrid.FromCells(half, 1f, centre.x, centre.z, seed.x, seed.z, cells, refFloor);

            _grid = grid; _gridId = id;
            _builtId = id; _builtLanded = landed; _builtOk = grid.Count > 0;
            var s = grid.Stats;
            _logStats = $"{s.Ground} ground nodes, dropped {s.DroppedEdge} edge, {s.DroppedSlope} slope, {s.DroppedIsland} island, {s.Water} water ({s.WaterTrigger} water trigger, {s.OpenSea} open sea: {s.NoHit} no hit, {s.FarBelow} far below), {s.DroppedKeepOut} keep-out, seed height {s.SeedY:0.0}, reference floor {(float.IsNaN(refFloor) ? "none" : refFloor.ToString("0.0"))}, landing point height {centre.y:0.0}";
            var top = new List<KeyValuePair<int, int>>(offLayers);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            var names = new List<string>();
            for (int i = 0; i < top.Count && i < 3; i++) names.Add($"{LayerMask.LayerToName(top[i].Key)} {top[i].Value}");
            if (landed) ModLog.Debug($"Ground probe floor rule: {newLayerWins} columns now stand on a walkable layer the old mask missed; surfaces still above the floor on other layers: {(names.Count == 0 ? "none" : string.Join(", ", names))}.");
            LastGroundNodes = s.Ground;
            if (record)
            {
                var data = new ProbeFixtureData
                {
                    Half = half, Cell = 1f, OriginX = centre.x, OriginZ = centre.z,
                    SeedX = seed.x, SeedZ = seed.z, SeedFloorY = refFloor, Cells = cells
                };
                string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "GoodForBusiness");
                string path = System.IO.Path.Combine(dir, $"probe-{scene}-{(landed ? "landed" : "descent")}.txt");
                // The job owns these arrays. Once published they are read-only. Serialize retries in file order.
                _columnTime = "pending";
                _writes.Enqueue((id, path, _writer.Enqueue(data, notes, path)));
            }
        }

        private static string? _columnTime;
        private static readonly ProbeFixtureWriter _writer = new ProbeFixtureWriter();
        private static readonly Queue<(int id, string path, Task<double> task)> _writes = new Queue<(int, string, Task<double>)>();

        // Drain completed writes on the Unity thread. Never wait for the worker.
        public static void LogColumnWrites(bool release)
        {
            if (release) _writer.Release();
            while (_writes.Count > 0 && _writes.Peek().task.IsCompleted)
            {
                var (id, path, task) = _writes.Dequeue();
                string time = task.IsFaulted ? "failed" : $"{task.Result:0.0} ms";
                if (id == SlimeLaunch.LandingId) _columnTime = time;
                if (task.IsFaulted)
                    ModLog.Warn($"Ground probe column write failed for {path}: {task.Exception?.GetBaseException().Message}");
                else
                    ModLog.Debug($"Landing {id} ground probe column write {time} to {path}.");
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
