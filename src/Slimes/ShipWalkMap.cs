using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A walk map of the ship and the ground around it, in ship-local space. It comes from the real colliders and
    /// the nav mesh, so it fits the standard ship, a wider ship and a ship with a second deck. It gives the way out of the ship
    /// and the way up the stairs. Built once when the ship is still, cleared when it moves.
    /// </summary>
    internal enum FloorPick { Any, Own, Other }

    internal static class ShipWalkMap
    {
        private const float Cell = 0.5f;
        private const float MaxStep = 0.55f;
        /// <summary>The floor steps a landing body check ignores: a step the slime can walk is not furniture.</summary>
        public const float StepAllowance = MaxStep;
        private const float Margin = 4f;
        private const int StateNone = 0, StateOrbit = 1, StateLanded = 2;

        private static WalkGraph? _graph;
        private static int _state;
        private static Transform? _ship;
        private static int[] _comp = new int[0];
        private static readonly List<int> DeckNodes = new List<int>();
        private static readonly Dictionary<int, List<int>> ShipByComp = new Dictionary<int, List<int>>();
        private static readonly RaycastHit[] Hits = new RaycastHit[48];
        private static readonly RaycastHit[] LineHits = new RaycastHit[32];
        private static Transform? _doorPanels;
        private static bool[]? _underDeck;
        private static bool[]? _levelNode;
        private static float[]? _freeWidth;
        private static readonly Dictionary<(int, int, int), HashSet<int>> Regions = new Dictionary<(int, int, int), HashSet<int>>();

        public static bool Ready => _graph != null;
        public static bool HasRoute { get; private set; }
        /// <summary>Ground nodes of the last landed walk map, for the Gordion landing line.</summary>
        public static int LastGroundNodes { get; private set; }
        public static string NoRouteWhy { get; private set; } = "not built";
        /// <summary>The end of the route, outside the ship. World space.</summary>
        public static Vector3 GroundEnd => _ship != null ? _ship.TransformPoint(_groundLocal) : Vector3.zero;
        private static Vector3 _groundLocal;
        private static Vector3 _shipLo, _shipHi;
        private static bool _hasExtent;

        /// <summary>Counts up with every published map. A cache of the map's surroundings is good for one build.</summary>
        public static int BuildId { get; private set; }

        private static SliceRunner? _job;
        private static bool _jobLanded;
        private static int _pumpedFrame = -1;
        private static float _touchdownAt = float.NegativeInfinity;
        private static string _logHead = "", _logTail = "";

        /// <summary>True while the landed map is still being built over frames.</summary>
        public static bool Building => _job != null && _jobLanded;

        /// <summary>True from touchdown until the landed map is ready, for at most WalkMapWaitSeconds. Slimes that need the map wait then.</summary>
        public static bool Waiting => Building && Time.time < _touchdownAt + GoodForBusinessPlugin.ModConfig.WalkMapWaitSeconds.Value;

        /// <summary>Host. Starts the map when the ship has just stopped, clears it when the ship moves, and gives a running build its slice of this frame. Cheap on every other call.</summary>
        public static void Refresh(StartOfRound round)
        {
            var ship = round.elevatorTransform;
            if (ship == null) return;
            bool leaving = round.shipIsLeaving;
            int want = leaving ? StateNone : round.shipHasLanded && !round.inShipPhase ? StateLanded : round.inShipPhase ? StateOrbit : StateNone;
            if (ship != _ship && _state != StateNone) Clear();
            if (want != _state)
            {
                if (want == StateNone) { Clear(); return; }
                _job = null;
                _ship = ship;
                _state = want;
                bool landed = want == StateLanded;
                _jobLanded = landed;
                if (landed)
                {
                    _touchdownAt = Time.time;
                    HasRoute = false;
                    NoRouteWhy = "building";
                }
                _job = new SliceRunner(BuildSteps(round, landed));
                // The orbit map is sliced like the landed one: the take-off frame no longer builds it at once (it took 239 ms).
            }
            Pump();
        }

        /// <summary>Runs the landed build for this frame, once per frame, within the shared budget.</summary>
        private static void Pump()
        {
            if (_job == null || _pumpedFrame == Time.frameCount) return;
            _pumpedFrame = Time.frameCount;
            ProbedGround.Pump();
            SliceTime.Run(_job);
            if (_job.Done) Finish();
        }

        private static void Finish()
        {
            var job = _job;
            _job = null;
            if (job == null) return;
            if (job.Error != null)
            {
                ModLog.WarnEvery($"Walk map problem: {job.Error.Message}");
                _graph = null;
                HasRoute = false;
                NoRouteWhy = "build failed";
                return;
            }
            if (Log && _logHead.Length > 0) ModLog.Debug($"{_logHead} {job.Summary()}.{_logTail}");
        }

        private static void Clear()
        {
            BridgeStrips.FlushSummary();
            _job = null;
            _graph = null;
            _state = StateNone;
            _ship = null;
            HasRoute = false;
            NoRouteWhy = "not built";
            ShipByComp.Clear();
            DeckNodes.Clear();
            _underDeck = null;
            _levelNode = null;
            _freeWidth = null;
            Regions.Clear();
            OpeningClaims.Shared.Clear();
            _exit = null;
        }

        private static bool Log => ModLog.DebugOn;

        private static bool IsDoorPanel(Collider c) => _doorPanels != null && c.transform.IsChildOf(_doorPanels);

        private static bool Solid(Vector3 a, Vector3 b, int mask)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return false;
            int n = Physics.RaycastNonAlloc(a, d / len, LineHits, len, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!IsDoorPanel(LineHits[i].collider)) return true;
            return false;
        }

        private static long NodeKey(FloorNode n) =>
            ((long)n.Ix & 0xFFFFF) << 40 | ((long)n.Iz & 0xFFFFF) << 20 | ((long)Mathf.RoundToInt(n.Y * 100f) & 0xFFFFF);

        private static IEnumerator BuildSteps(StartOfRound round, bool withGround)
        {
            var ship = round.elevatorTransform;
            var door = ShipClearance.Door;   // the panels only: they open and close and are not solid
            _doorPanels = door != null && door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            _logHead = "";
            var cfg = GoodForBusinessPlugin.ModConfig;

            // The extent: every solid collider of the ship itself (never a slime, item or player parented to it), in ship-local space.
            bool any = false;
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            var colliders = ship.GetComponentsInChildren<Collider>();
            yield return "ship collider list"; // the list call is one step of its own, so a slow one is named
            for (int c = 0; c < colliders.Length; c++)
            {
                var col = colliders[c];
                if (col != null && !col.isTrigger && col.enabled && ShipHullBox.IsShipPart(col, ship))
                {
                    var b = col.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = ship.InverseTransformPoint(new Vector3(
                            (i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                        if (!any) { lo = hi = corner; any = true; continue; }
                        lo = Vector3.Min(lo, corner);
                        hi = Vector3.Max(hi, corner);
                    }
                }
                if ((c + 1) % 64 == 0) yield return "colliders";
            }
            if (!any) { _graph = null; NoRouteWhy = "ship has no colliders"; yield break; }

            // A hard limit on the reach from the hull box.
            bool clamped = false;
            if (withGround && ShipHullBox.TryGet(round, out var hmin, out var hmax))
            {
                var box = WalkMapBounds.Clamp((lo.x, lo.z), (hi.x, hi.z), hmin, hmax, cfg.WalkMapMaxMeters.Value, out clamped);
                lo.x = box.lo.x; lo.z = box.lo.z; hi.x = box.hi.x; hi.z = box.hi.z;
                if (clamped)
                    ModLog.Warn($"Walk map reach cut to {cfg.WalkMapMaxMeters.Value:0} m past the ship hull box (the ship's colliders reached {box.hi.x - box.lo.x:0} x {box.hi.z - box.lo.z:0} m after the cut).");
            }

            if (withGround)
            {
                ProbedGround.Ensure(round);
                yield return "ground probe start";
                while (ProbedGround.Building) yield return SliceRunner.Pause;
            }
            int mask = ShipClearance.BodyMask(round);
            int floorMask = FloorMask.Of(round);
            float m = withGround ? Margin : 0.5f;
            int x0 = Mathf.FloorToInt((lo.x - m) / Cell), x1 = Mathf.CeilToInt((hi.x + m) / Cell);
            int z0 = Mathf.FloorToInt((lo.z - m) / Cell), z1 = Mathf.CeilToInt((hi.z + m) / Cell);
            _hiY = hi.y + 0.5f;
            float top = hi.y + 0.5f, depth = hi.y - lo.y + 2.5f;

            var limits = new WalkMapLimits(cfg.WalkMapMaxNodes.Value);
            var nodes = new List<FloorNode>();
            var columns = WalkMapBounds.RingOrder(x0, x1, z0, z1);
            yield return null;
            for (int c = 0; c < columns.Count; c++)
            {
                int ix = columns[c].ix, iz = columns[c].iz;
                var origin = ship.TransformPoint(new Vector3((ix + 0.5f) * Cell, top, (iz + 0.5f) * Cell));
                int n = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, depth, floorMask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    var h = Hits[k];
                    if (h.normal.y < 0.6f || IsDoorPanel(h.collider)) continue;
                    bool onShip = h.collider.transform.IsChildOf(ship);
                    if (!onShip && !withGround) continue;
                    if (!limits.Accept(nodes.Count, onShip ? FloorKind.Ship : FloorKind.Link)) continue; // the cap: only the ground goes
                    if (Solid(h.point + Vector3.up * 0.05f, h.point + Vector3.up * 0.8f, floorMask)) continue; // under a roof or a low ceiling
                    var kind = FloorKind.Ship;
                    if (!onShip) kind = NavMesh.SamplePosition(h.point, out _, 0.6f, NavMesh.AllAreas) || ProbedGround.IsGround(h.point) || ProbedGround.IsGroundAny(h.point, 0.6f) ? FloorKind.Ground : FloorKind.Link;
                    var l = ship.InverseTransformPoint(h.point);
                    bool covered = onShip && CeilingAbove(h.point, ship, floorMask);
                    nodes.Add(new FloorNode { Ix = ix, Iz = iz, X = l.x, Y = l.y, Z = l.z, Kind = kind, Covered = covered });
                }
                if ((c + 1) % 64 == 0) yield return "floor raycasts";
            }
            if (limits.Hit)
                ModLog.Warn($"Walk map hit its cap of {cfg.WalkMapMaxNodes.Value} nodes: ground farthest from the ship was left out (WalkMapMaxNodes).");

            // Each pair of nodes gets one edge ray, however many graphs ask for it.
            var edgeCache = new Dictionary<(long, long), bool>();
            bool Blocked(FloorNode a, FloorNode b)
            {
                long ka = NodeKey(a), kb = NodeKey(b);
                var key = ka < kb ? (ka, kb) : (kb, ka);
                if (!edgeCache.TryGetValue(key, out bool blocked)) edgeCache[key] = blocked = BlockedBetween(ship, a, b, mask);
                return blocked;
            }

            var insideDoor = ship.InverseTransformPoint(InsideDoor(round));
            var filter = new FloorFilter.Job(nodes, Cell, MaxStep, Blocked, (insideDoor.x, insideDoor.y, insideDoor.z));
            var filterSteps = filter.Steps();
            while (filterSteps.MoveNext()) yield return "floor filter";
            var list = filter.Result;
            var graph = WalkGraph.Unlinked(Cell, list);
            var link = graph.Link(MaxStep, (a, b) => Blocked(list[a], list[b]));
            while (link.MoveNext()) yield return "link graph";
            edgeCache.Clear();

            // Labels, in the open: nothing is published until the whole map is ready.
            var comp = new int[graph.Count];
            for (int i = 0; i < comp.Length; i++) comp[i] = -1;
            int id = 0;
            for (int i = 0; i < comp.Length; i++)
            {
                if (comp[i] >= 0) continue;
                foreach (int j in graph.Reachable(i)) comp[j] = id;
                id++;
                yield return null;
            }
            yield return "label components";
            var widths = new float[graph.Count];
            var widthSteps = ShipOpenings.FreeWidthsSteps(graph, widths);
            while (widthSteps.MoveNext()) yield return widthSteps.Current;
            yield return "free widths done";

            // Publish, route and log in one step, so no reader sees a half map.
            _stats = filter.Stats;
            _graph = graph;
            _freeWidth = widths;
            Regions.Clear();
            BuildId++;
            _hasExtent = false;
            foreach (var n in list)
            {
                if (n.Kind != FloorKind.Ship) continue;
                var v = new Vector3(n.X, n.Y, n.Z);
                _shipLo = _hasExtent ? Vector3.Min(_shipLo, v) : v;
                _shipHi = _hasExtent ? Vector3.Max(_shipHi, v) : v;
                _hasExtent = true;
            }
            long p0 = System.Diagnostics.Stopwatch.GetTimestamp();
            LabelComponents(graph, comp);
            long p1 = System.Diagnostics.Stopwatch.GetTimestamp();
            RouteAtBuild(round, graph, withGround, list, limits.Hit);
            long p2 = System.Diagnostics.Stopwatch.GetTimestamp();
            double toMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            // This step cannot be cut: its parts are timed so a slow publish names its part (it was a 319 ms frame at touchdown).
            _logTail += System.FormattableString.Invariant($" Publish step {(p2 - p0) * toMs:0.0} ms: labels {(p1 - p0) * toMs:0.0}, ground count {_routeCountMs:0.0}, route search {_routeSearchMs:0.0}.");
        }

        private static double _routeCountMs, _routeSearchMs;

        private static FilterStats _stats;

        /// <summary>True when a ship collider lies above the point, up to the top of the ship.</summary>
        private static bool CeilingAbove(Vector3 point, Transform ship, int mask)
        {
            var origin = point + Vector3.up * 0.8f;
            float len = Mathf.Max(0.5f, ship.TransformPoint(new Vector3(0f, _hiY, 0f)).y - origin.y);
            int n = Physics.RaycastNonAlloc(origin, Vector3.up, LineHits, len, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!IsDoorPanel(LineHits[i].collider) && LineHits[i].collider.transform.IsChildOf(ship)) return true;
            return false;
        }

        private static float _hiY;

        private static bool BlockedBetween(Transform ship, FloorNode a, FloorNode b, int mask)
        {
            float y = Mathf.Max(a.Y, b.Y) + 0.3f;
            return Solid(ship.TransformPoint(new Vector3(a.X, y, a.Z)), ship.TransformPoint(new Vector3(b.X, y, b.Z)), mask);
        }

        private static void LabelComponents(WalkGraph g, int[] comp)
        {
            _comp = comp;
            _underDeck = null;
            _levelNode = null;
            ShipByComp.Clear();
            DeckNodes.Clear();
            for (int i = 0; i < _comp.Length; i++)
            {
                if (g[i].Kind != FloorKind.Ship || g.Degree(i) < 6) continue;
                if (!ShipByComp.TryGetValue(_comp[i], out var l)) ShipByComp[_comp[i]] = l = new List<int>();
                l.Add(i);
                DeckNodes.Add(i);
            }
            OpeningClaims.Shared.Clear();
            _exit = null;
        }

        private static ExitCrossingResult? _exit;

        /// <summary>
        /// The real exit of the ship: where the walk route from the inside door leaves the inner room. Cached per build.
        /// Null when no map is built.
        /// </summary>
        public static ExitCrossingResult? Exit(StartOfRound round)
        {
            if (_graph == null || _ship == null) return null;
            if (_exit != null) return _exit;
            var box = round.shipInnerRoomBounds != null ? (Bounds?)round.shipInnerRoomBounds.bounds : null;
            if (box.HasValue) { var b = box.Value; b.Expand(0.4f); box = b; }
            var ship = _ship;
            int start = SeedNode(ship.InverseTransformPoint(RawInsideDoor(round)));
            _exit = ExitCrossing.Find(_graph, start, n => box.HasValue ? box.Value.Contains(ship.TransformPoint(new Vector3(n.X, n.Y + 0.5f, n.Z))) : n.Covered);
            return _exit;
        }

        public enum ShotRouteState { Ok, NoExit, NoPath }

        /// <summary>
        /// The walk route from a world point to the node outside the exit: ship-local floor corners and the width of every node on the way.
        /// NoExit means the map has no exit (the caller tries the straight way). NoPath means the point cannot walk to it.
        /// </summary>
        public static ShotRouteState TryShotRoute(StartOfRound round, Vector3 fromWorld, List<P3> corners, List<float> widths, out string why)
        {
            why = "";
            var ex = Exit(round);
            if (_graph == null || _ship == null || ex == null) { why = "no walk map"; return ShotRouteState.NoExit; }
            // The node just outside the one ship exit comes first; the walk-map crossing is the fallback.
            var one = ShipExit.Get(round);
            int target = one != null ? NodeAt(one.Outside, 1.5f) : -1;
            if (target >= 0 && _graph[target].Kind == FloorKind.Link) target = -1;
            if (target < 0 && !ex.Found) { why = ex.Why; return ShotRouteState.NoExit; }
            int start = NodeAt(_ship.InverseTransformPoint(fromWorld), 1.5f);
            if (start < 0) { why = "the slime is not on the walk map"; return ShotRouteState.NoPath; }
            var path = target >= 0 ? _graph.FindPath(start, target) : null;
            if (path == null && ex.Found)
            {
                if (target >= 0 && Log) ModLog.DebugEvery("Shot route: no walk to the ship exit point, using the walk-map crossing.");
                path = _graph.FindPath(start, ex.ExitNode);
            }
            if (path == null) { why = "the walk map has no way from the slime to the exit"; return ShotRouteState.NoPath; }
            foreach (var c in _graph.Corners(path)) corners.Add(new P3(c.x, c.y, c.z));
            foreach (int i in path) widths.Add(_graph[i].Width);
            return ShotRouteState.Ok;
        }

        /// <summary>The floor just inside the ship door, in world space.</summary>
        public static Vector3 InsideDoor(StartOfRound round)
            => ShipExit.Get(round) != null ? ShipExit.InsideWorld(round) : RawInsideDoor(round);

        /// <summary>The first guess from the game's door object. Only the exit finder uses it, to seed the walk-map crossing.</summary>
        private static Vector3 RawInsideDoor(StartOfRound round)
        {
            var door = ShipClearance.Door;
            Vector3 p = door != null ? door.transform.position : round.elevatorTransform.position;
            if (door != null && door.outsideDoorPoint != null)
            {
                // From the outside door point, 2.5 m inward along the hull axis. Never from the door object, which can sit at the ship origin.
                var ship = round.elevatorTransform;
                var pl = ship.InverseTransformPoint(door.outsideDoorPoint.position);
                var b = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : default;
                var c = ship.InverseTransformPoint(b.center);
                var a = GoodForBusiness.Logic.DoorPointExit.SnapAxis(new GoodForBusiness.Logic.P3(pl.x, pl.y, pl.z), new GoodForBusiness.Logic.P3(c.x, c.y, c.z), new GoodForBusiness.Logic.P3(b.extents.x, b.extents.y, b.extents.z));
                p = ship.TransformPoint(pl - new Vector3(a.x, 0f, a.z) * 2.5f);
            }
            else if (round.shipInnerRoomBounds != null)
            {
                var toCenter = round.shipInnerRoomBounds.bounds.center - p;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 0.01f) p += toCenter.normalized * 2.5f;
            }
            if (ShipClearance.FloorAt(p, null, out float y, out _)) p.y = y;
            return p;
        }

        private static void RouteAtBuild(StartOfRound round, WalkGraph g, bool withGround, List<FloorNode> list, bool capped)
        {
            HasRoute = false;
            var seedAt = round.elevatorTransform.InverseTransformPoint(InsideDoor(round));
            int start = SeedNode(seedAt);
            int ship = 0, ground = 0;
            foreach (var n in list) { if (n.Kind == FloorKind.Ship) ship++; else if (n.Kind == FloorKind.Ground) ground++; }
            if (withGround) LastGroundNodes = ground;
            string head = $"Walk map built ({(withGround ? "landed" : "orbit")}): {list.Count} nodes ({ship} ship, {ground} ground), {g.DeckCount()} deck(s), dropped {_stats.Thin} thin, {_stats.Roof} roof, {_stats.CutOff} cut off{(capped ? ", capped" : "")},";
            _logHead = head;
            _logTail = "";
            if (start >= 0 && Log) ModLog.Debug($"Walk map seed: ship-local ({g[start].X:0.0}, {g[start].Y:0.0}, {g[start].Z:0.0}) from inside door ({seedAt.x:0.0}, {seedAt.y:0.0}, {seedAt.z:0.0}).");
            Thin = false;
            if (withGround)
            {
                long c0 = System.Diagnostics.Stopwatch.GetTimestamp();
                int area = ProbedGround.CountIn(_graphMinX(list), _graphMaxX(list), _graphMinZ(list), _graphMaxZ(list), round) * 4;
                _routeCountMs = (System.Diagnostics.Stopwatch.GetTimestamp() - c0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                var why0 = WalkMapHealth.Check(_stats.RawShip, ship, ground, area, ProbedGround.Active(round));
                if (why0 != null)
                {
                    Thin = true;
                    ModLog.Debug($"Walk map thin: {ship} of {_stats.RawShip} ship nodes kept, {ground} ground nodes vs {area} from the ground probe in the same area ({why0}).");
                }
            }
            if (!withGround) { NoRouteWhy = "in orbit"; return; }
            long r0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var path = g.RouteOut(start, out var why);
            string bridge = "";
            if (path == null && why == NoRouteReason.GroundUnreachable && start >= 0)
            {
                // The ground is there but no walk joins it (a sand bank, a step, a gap). Look wider: bridge the nearest gap of up to 4 m.
                if (g.FindGroundBridge(start, Margin, 2f, out int from, out int gnd, out float nearest, 3f))
                {
                    g.AddEdge(from, gnd);
                    path = g.RouteOut(start, out why);
                    bridge = $" Bridged a gap from ship-local ({g[from].X:0.0}, {g[from].Y:0.0}, {g[from].Z:0.0}) to ground ({g[gnd].X:0.0}, {g[gnd].Y:0.0}, {g[gnd].Z:0.0}).";
                }
                else bridge = $" No ground within {Margin:0} m of the walkable floor (nearest {nearest:0.0} m).";
            }
            _routeSearchMs = (System.Diagnostics.Stopwatch.GetTimestamp() - r0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (path == null)
            {
                NoRouteWhy = why.ToString();
                _logTail = $" No route out of the ship: {why}.{bridge}";
                return;
            }
            HasRoute = true;
            NoRouteWhy = "";
            var last = g[path[path.Count - 1]];
            _groundLocal = new Vector3(last.X, last.Y, last.Z);
            int sill = 0;
            for (int i = 0; i < path.Count && g[path[i]].Kind == FloorKind.Ship; i++) sill = i;
            float len = 0f;
            for (int i = 1; i < path.Count; i++)
                len += Vector3.Distance(new Vector3(g[path[i]].X, g[path[i]].Y, g[path[i]].Z), new Vector3(g[path[i - 1]].X, g[path[i - 1]].Y, g[path[i - 1]].Z));
            var s = g[path[sill]];
            if (len > 25f)
            {
                int links = 0;
                foreach (int pi in path) if (g[pi].Kind == FloorKind.Link) links++;
                var first = g[path[0]];
                string firstLink = "";
                foreach (int pi in path)
                    if (g[pi].Kind == FloorKind.Link)
                    {
                        var shipT = StartOfRound.Instance.elevatorTransform;
                        var wl = shipT.TransformPoint(new Vector3(g[pi].X, g[pi].Y, g[pi].Z));
                        firstLink = $" First link node ship-local ({g[pi].X:0.0}, {g[pi].Y:0.0}, {g[pi].Z:0.0}), probe ground there {(ProbedGround.Sample(wl, 2f, out var pg) ? shipT.InverseTransformPoint(pg).y.ToString("0.0") : "none")}.";
                        break;
                    }
                ModLog.Debug($"Route out of the ship is {len:0.0} m (over 25 m): {links} link nodes (floor that is not ground) on the way, from ship-local ({first.X:0.0}, {first.Y:0.0}, {first.Z:0.0}) to ({last.X:0.0}, {last.Y:0.0}, {last.Z:0.0}).{firstLink}");
            }
            _logTail = $" Route out: {path.Count} nodes, {len:0.0} m, last ship floor ship-local ({s.X:0.0}, {s.Y:0.0}, {s.Z:0.0}), ground ship-local ({last.X:0.0}, {last.Y:0.0}, {last.Z:0.0}).{bridge}";
        }

        /// <summary>True when the last landed walk map was far thinner than the ship and the probed ground.</summary>
        public static bool Thin;

        private static float _graphMinX(List<FloorNode> l) { float m = float.MaxValue; foreach (var n in l) m = Mathf.Min(m, n.X); return m; }
        private static float _graphMaxX(List<FloorNode> l) { float m = float.MinValue; foreach (var n in l) m = Mathf.Max(m, n.X); return m; }
        private static float _graphMinZ(List<FloorNode> l) { float m = float.MaxValue; foreach (var n in l) m = Mathf.Min(m, n.Z); return m; }
        private static float _graphMaxZ(List<FloorNode> l) { float m = float.MinValue; foreach (var n in l) m = Mathf.Max(m, n.Z); return m; }

        private static int SeedNode(Vector3 local) => _graph != null ? WalkSeed.Pick(_graph, local.x, local.y + 0.1f, local.z) : -1;

        private static int NodeAt(Vector3 local, float maxDist) => _graph != null ? _graph.NearestNode(local.x, local.y + 0.1f, local.z, maxDist) : -1;

        private static List<Vector3> ToWorld(IReadOnlyList<int> path)
        {
            var list = new List<Vector3>();
            foreach (var c in _graph!.Corners(path)) list.Add(_ship!.TransformPoint(new Vector3(c.x, c.y, c.z)));
            return list;
        }

        /// <summary>A world box around every ship floor of the map. False when there is no map.</summary>
        public static bool ShipExtent(out Bounds box)
        {
            box = default;
            if (_graph == null || _ship == null || !_hasExtent) return false;
            box = new Bounds(_ship.TransformPoint(_shipLo), Vector3.zero);
            for (int i = 1; i < 8; i++)
                box.Encapsulate(_ship.TransformPoint(new Vector3((i & 1) == 0 ? _shipLo.x : _shipHi.x, (i & 2) == 0 ? _shipLo.y : _shipHi.y, (i & 4) == 0 ? _shipLo.z : _shipHi.z)));
            return true;
        }

        /// <summary>The nearest ship floor on the same deck as the point, within 6 m. Used when no clear spot is found.</summary>
        public static bool NearestShipFloor(Vector3 world, out Vector3 floor, float radius = 0f)
        {
            floor = default;
            if (_graph == null || _ship == null) return false;
            int n = _graph.NearestNode(_ship.InverseTransformPoint(world).x, _ship.InverseTransformPoint(world).y + 0.1f, _ship.InverseTransformPoint(world).z, 6f);
            if (n < 0 || _graph[n].Kind != FloorKind.Ship) return false;
            floor = _ship.TransformPoint(new Vector3(_graph[n].X, _graph[n].Y, _graph[n].Z));
            if (radius > 0f && OverlapsOpening(floor, radius) && OpeningExit(floor, radius, Vector3.zero, _ => true, out var free)) floor = free; // a spot clear of the doorways
            return !ShipDoorGate.IsOuterSpot(floor);
        }

        /// <summary>True when the point stands on a floor of the map: a node within 0.55 m flat, the floor up to 0.3 m above and 0.7 m below the point.</summary>
        public static bool OnFloor(Vector3 world, out float nodeY)
        {
            nodeY = 0f;
            if (_graph == null || _ship == null) return false;
            var l = _ship.InverseTransformPoint(world);
            int n = _graph.NearestNode(l.x, l.y + 0.1f, l.z, 0.55f);
            if (n < 0) return false;
            nodeY = _graph[n].Y;
            float above = l.y - nodeY;
            return above >= -0.3f && above <= 0.7f;
        }

        /// <summary>The floor point to send a slime to when it stands off the map: the nearest real floor, below first. World space.</summary>
        public static bool ReturnPoint(Vector3 world, float radius, out Vector3 point)
        {
            point = default;
            if (_graph == null || _ship == null) return false;
            var l = _ship.InverseTransformPoint(world);
            int n = _graph.ReturnNode(l.x, l.y, l.z, 2f * radius);
            if (n < 0 || _graph[n].Kind != FloorKind.Ship) return false;
            point = _ship.TransformPoint(new Vector3(_graph[n].X, _graph[n].Y, _graph[n].Z));
            if (OverlapsOpening(point, radius) && OpeningExit(point, radius, Vector3.zero, _ => true, out var free)) point = free;
            return !ShipDoorGate.IsOuterSpot(point);
        }

        /// <summary>The nearest ship floor point at least minMove away that the check accepts. World space. The last step of the unstick search.</summary>
        public static bool SafePoint(Vector3 world, float radius, float minMove, System.Func<Vector3, bool> isFree, out Vector3 point)
        {
            point = default;
            if (_graph == null || _ship == null) return false;
            var l = _ship.InverseTransformPoint(world);
            int n = _graph.SafeNode(l.x, l.y, l.z, minMove, 2f * radius,
                node => node.Kind == FloorKind.Ship && !ShipDoorGate.IsOuterSpot(_ship.TransformPoint(new Vector3(node.X, node.Y, node.Z))) && !OverlapsOpening(_ship.TransformPoint(new Vector3(node.X, node.Y, node.Z)), radius) && isFree(_ship.TransformPoint(new Vector3(node.X, node.Y, node.Z))));
            if (n < 0) return false;
            point = _ship.TransformPoint(new Vector3(_graph[n].X, _graph[n].Y, _graph[n].Z));
            return true;
        }

        /// <summary>The map floor under a world x, z that lies nearest expectedY (world), within tol. The hop landing check uses it.</summary>
        public static bool FloorAt(Vector3 world, float expectedY, float tol, out float worldY)
        {
            worldY = 0f;
            if (_graph == null || _ship == null) return false;
            var l = _ship.InverseTransformPoint(new Vector3(world.x, expectedY, world.z));
            if (!_graph.FloorNear(l.x, l.z, l.y, tol, out float y)) return false;
            worldY = _ship.TransformPoint(new Vector3(l.x, y, l.z)).y;
            return true;
        }

        // FloorFilter already removes rails, roofs and cut-off islands. Keep deck heights
        // separate here so that a stair corner can guide a jump without becoming its landing.
        public static List<LandingSpot> LandingSpots(Vector3 from, Vector3 target, float radius = 0f)
        {
            var spots = new List<LandingSpot>();
            if (_graph == null || _ship == null) return spots;
            float highest = float.NegativeInfinity;
            var ys = new List<float>(DeckNodes.Count);
            foreach (int i in DeckNodes)
            {
                if (DriveDeadline.Expired) return spots;
                var n = _graph[i];
                if (n.Covered) highest = Mathf.Max(highest, n.Y);
                ys.Add(_ship.TransformPoint(new Vector3(n.X, n.Y, n.Z)).y);
            }
            if (_underDeck == null)
            {
                // A roof is not a deck: it never makes the floor below it "under a deck".
                var cells = new List<(int, int, float)>(_graph.Count);
                for (int i = 0; i < _graph.Count; i++)
                {
                    if (DriveDeadline.Expired) return spots;
                    var n = _graph[i];
                    bool roof = !n.Covered && n.Y > highest + MaxStep;
                    cells.Add((n.Ix, n.Iz, roof ? float.NegativeInfinity : n.Y));
                }
                _underDeck = FloorJump.UnderDeckFlags(cells);
            }
            // The whole floor level on the far side, not the stair node near a mid-stair route corner.
            if (!FloorJump.FloorLevel(ys, from.y, target.y, out float level)) return spots;
            var picked = new List<int>();
            foreach (int i in DeckNodes)
            {
                if (DriveDeadline.Expired) return spots;
                var n = _graph[i];
                var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                if (!FloorJump.OtherFloor(from.y, w.y) || Mathf.Abs(w.y - level) > FloorJump.LevelBin) continue;
                if (radius > 0f && OverlapsOpening(w, radius)) continue; // never a landing in a doorway
                spots.Add(new LandingSpot
                {
                    X = w.x, Y = w.y, Z = w.z, Width = n.Width,
                    Roof = !n.Covered && n.Y > highest + MaxStep, InShip = n.Kind == FloorKind.Ship,
                    UnderDeck = _underDeck[i]
                });
                picked.Add(i);
            }
            MarkOpen(spots, picked, radius);
            return spots;
        }

        /// <summary>Open floor: the biggest connected group of this level's nodes wide enough for the body, outside the door zone. A side room behind a narrow door is a small group of its own.</summary>
        private static void MarkOpen(List<LandingSpot> spots, List<int> nodes, float radius)
        {
            var at = new Dictionary<(int, int), int>();
            for (int k = 0; k < nodes.Count; k++)
            {
                var n = _graph![nodes[k]];
                var s = spots[k];
                if (n.Width < 2f * radius + 0.4f || ShipClearance.DoorZone(new Vector3(s.X, s.Y, s.Z), radius) || OverlapsOpening(new Vector3(s.X, s.Y, s.Z), radius)) continue;
                at[(n.Ix, n.Iz)] = k;
            }
            var seen = new HashSet<int>();
            List<int> best = new List<int>();
            foreach (var kv in at)
            {
                if (seen.Contains(kv.Value)) continue;
                var group = new List<int> { kv.Value };
                seen.Add(kv.Value);
                for (int h = 0; h < group.Count; h++)
                {
                    var n = _graph![nodes[group[h]]];
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                            if (at.TryGetValue((n.Ix + dx, n.Iz + dz), out int o) && seen.Add(o)) group.Add(o);
                }
                if (group.Count > best.Count) best = group;
            }
            foreach (int k in best)
            {
                var s = spots[k];
                s.Open = true;
                spots[k] = s;
            }
        }

        private static void EnsureLevelNodes()
        {
            if (_levelNode != null || _graph == null) return;
            _levelNode = new bool[_graph.Count];
            var bins = new Dictionary<int, int>();
            foreach (int i in DeckNodes)
            {
                int b = Mathf.RoundToInt(_graph[i].Y / FloorJump.LevelBin);
                bins.TryGetValue(b, out int c);
                bins[b] = c + 1;
            }
            foreach (int i in DeckNodes)
                _levelNode[i] = bins[Mathf.RoundToInt(_graph[i].Y / FloorJump.LevelBin)] >= FloorJump.LevelMinNodes;
        }

        /// <summary>The first point of the walk from here toward dest that is on dest's floor: the stair top going up, the foot going down.</summary>
        public static bool StairEnd(Vector3 from, Vector3 dest, out Vector3 point)
        {
            point = dest;
            if (!TryPath(from, dest, out var corners)) return false;
            foreach (var c in corners)
                if (Mathf.Abs(c.y - dest.y) <= 0.6f) { point = c; return true; }
            return false;
        }

        public static List<Vector3> NodesNear(Vector3 from, float min, float max, float radius)
        {
            var result = new List<Vector3>();
            if (_graph == null || _ship == null) return result;
            var local = _ship.InverseTransformPoint(from);
            int start = NodeAt(local, 1.5f);
            if (start < 0 || !ShipByComp.TryGetValue(_comp[start], out var list)) return result;
            foreach (int i in list)
            {
                var n = _graph[i];
                if (n.Width < 2f * radius || Mathf.Abs(n.Y - local.y) > 0.7f) continue;
                var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                float d = Flat(from, w);
                if (d >= min && d <= max && !OverlapsOpening(w, radius)) result.Add(w);
            }
            return result;
        }

        public static bool Approach(Vector3 from, Vector3 target, out List<Vector3> corners)
        {
            corners = new List<Vector3>();
            if (_graph == null || _ship == null) return false;
            int start = NodeAt(_ship.InverseTransformPoint(from), 1.5f);
            if (start < 0 || !ShipByComp.TryGetValue(_comp[start], out var list)) return false;
            int best = start;
            float distance = Flat(from, target);
            foreach (int i in list)
            {
                var n = _graph[i];
                var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                if (Mathf.Abs(w.y - from.y) > 0.8f || Flat(w, target) >= distance) continue;
                best = i;
                distance = Flat(w, target);
            }
            var path = _graph.FindPath(start, best);
            if (path == null) return false;
            corners = ToWorld(path);
            return true;
        }

        /// <summary>The kind of floor the point stands on, when it is on the map.</summary>
        public static bool OnMap(Vector3 world, out FloorKind kind)
        {
            kind = FloorKind.Link;
            if (_graph == null || _ship == null) return false;
            int n = NodeAt(_ship.InverseTransformPoint(world), 1f);
            if (n < 0) return false;
            kind = _graph[n].Kind;
            return true;
        }

        /// <summary>The way from the point out to the ground, as world corners. False when there is none.</summary>
        public static bool TryRouteOut(Vector3 world, out List<Vector3> corners)
        {
            corners = new List<Vector3>();
            if (_graph == null || _ship == null || !HasRoute) return false;
            var path = _graph.RouteOut(NodeAt(_ship.InverseTransformPoint(world), 1.5f), out _);
            if (path == null) return false;
            corners = ToWorld(path);
            return true;
        }

        /// <summary>True when a walk from the point to the ground exists.</summary>
        public static bool CanLeave(Vector3 world) => TryRouteOut(world, out _)
            || (HasRoute && GoodForBusinessPlugin.ModConfig.JumpBetweenFloors.Value
                && FloorJump.OtherFloor(world.y, InsideDoor(StartOfRound.Instance).y));

        /// <summary>The way from one point to another on the map, as world corners. False when there is none.</summary>
        public static bool TryPath(Vector3 from, Vector3 to, out List<Vector3> corners, float radius = 0f)
        {
            corners = new List<Vector3>();
            if (_graph == null || _ship == null) return false;
            var path = _graph.FindPath(NodeAt(_ship.InverseTransformPoint(from), 1.5f), NodeAt(_ship.InverseTransformPoint(to), 1.5f), 2f * radius);
            if (path == null) return false;
            corners = ToWorld(path);
            return true;
        }

        /// <summary>A random ship floor, on any deck the slime can reach, at least minDist away and clear of the door.</summary>
        public static bool TryPickSpot(Vector3 from, float minDist, Vector3? door, float keepOut, System.Random rng, out Vector3 spot, bool sameFloorOnly = false, FloorPick pick = FloorPick.Any, float radius = 0f)
        {
            spot = default;
            if (_graph == null || _ship == null) return false;
            int start = NodeAt(_ship.InverseTransformPoint(from), 1.5f);
            var list = DeckNodes;
            if (!GoodForBusinessPlugin.ModConfig.JumpBetweenFloors.Value &&
                (start < 0 || !ShipByComp.TryGetValue(_comp[start], out list))) return false;
            if (list.Count == 0) return false;
            if (pick != FloorPick.Any)
            {
                EnsureLevelNodes();
                // Draw without replacement. A full scan does doorway and body tests for every deck node.
                int left = list.Count;
                var swaps = new Dictionary<int, int>();
                float localY = _ship.InverseTransformPoint(from).y;
                while (left > 0)
                {
                    if (DriveDeadline.Expired) return false;
                    int draw = rng.Next(left--);
                    int idx = list[swaps.TryGetValue(draw, out int slot) ? slot : draw];
                    swaps[draw] = swaps.TryGetValue(left, out int tail) ? tail : left;
                    if (!_levelNode![idx]) continue; // a stair node is never a goal
                    var n = _graph[idx];
                    if (ShipDoorGate.IsOuterSpot(_ship.TransformPoint(new Vector3(n.X, n.Y, n.Z)))) continue; // never the deck outside a shut door
                    bool other = FloorJump.OtherFloor(localY, n.Y);
                    if (other != (pick == FloorPick.Other)) continue;
                    if (!other && Mathf.Abs(n.Y - localY) > 0.7f) continue;
                    var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                    if (Flat(w, from) < minDist) continue;
                    if (door.HasValue && Flat(w, door.Value) < keepOut) continue;
                    if (radius > 0f && (OverlapsOpening(w, radius) || (!other && !InRegion(from, w, radius)))) continue;
                    spot = w;
                    return true;
                }
                return false;
            }
            for (int i = 0; i < 12; i++)
            {
                if (DriveDeadline.Expired) return false;
                var n = _graph[list[rng.Next(list.Count)]];
                var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                if (sameFloorOnly && Mathf.Abs(w.y - from.y) > 0.7f) continue;
                if (ShipDoorGate.IsOuterSpot(w)) continue; // never the deck outside a shut door
                if (Flat(w, from) < minDist) continue;
                if (door.HasValue && Flat(w, door.Value) < keepOut) continue;
                if (radius > 0f && (OverlapsOpening(w, radius) || (Mathf.Abs(w.y - from.y) <= 0.7f && !InRegion(from, w, radius)))) continue;
                spot = w;
                return true;
            }
            return false;
        }

        /// <summary>
        /// True when a body of this radius standing at the point overlaps a doorway or narrow opening of the ship,
        /// one narrower than the body. width is the narrowest opening found. False when no map is built.
        /// </summary>
        public static bool OverlapsOpening(Vector3 world, float radius, out float width)
        {
            width = 0f;
            if (_graph == null || _ship == null || _freeWidth == null) return false;
            var l = _ship.InverseTransformPoint(world);
            return ShipOpenings.Overlaps(_graph, _freeWidth, l.x, l.y, l.z, radius, 2f * radius, out width);
        }

        public static bool OverlapsOpening(Vector3 world, float radius) => OverlapsOpening(world, radius, out _);

        /// <summary>
        /// True when a body of this radius can walk from one point to the other without squeezing: both lie in the same
        /// region of nodes wide enough for the body. A point off the map, or on a floor of another level, passes.
        /// </summary>
        public static bool InRegion(Vector3 from, Vector3 to, float radius)
        {
            if (_graph == null || _ship == null || _freeWidth == null) return true;
            var a = _ship.InverseTransformPoint(from);
            var b = _ship.InverseTransformPoint(to);
            int sa = NodeAt(a, 1.5f), sb = NodeAt(b, 1.5f);
            if (sa < 0 || sb < 0) return true;
            float body = Mathf.Round(2f * radius * 10f) / 10f;
            var key = (BuildId, sa, Mathf.RoundToInt(body * 10f));
            if (!Regions.TryGetValue(key, out var region))
                Regions[key] = region = ShipOpenings.Region(_graph, _freeWidth, sa, body);
            return region.Contains(sb);
        }

        /// <summary>
        /// The nearest ship floor spot within 6 m, on the same level, where the body overlaps no opening and the check accepts it.
        /// Spots ahead of the heading come first. World space. At most 80 spots go to the check.
        /// </summary>
        public static bool OpeningExit(Vector3 world, float radius, Vector3 heading, System.Func<Vector3, bool> isFree, out Vector3 spot)
        {
            spot = default;
            if (_graph == null || _ship == null || _freeWidth == null) return false;
            var l = _ship.InverseTransformPoint(world);
            var cands = new List<Vector3>();
            foreach (int i in _graph.NodesWithin(l.x, l.y, l.z, 6f, ShipOpenings.SameLevel))
            {
                var n = _graph[i];
                if (n.Kind != FloorKind.Ship) continue;
                var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                if (OverlapsOpening(w, radius) || ShipDoorGate.IsOuterSpot(w)) continue;
                cands.Add(w);
            }
            var flat = new List<(float x, float z)>(cands.Count);
            foreach (var c in cands) flat.Add((c.x, c.z));
            var order = ShipOpenings.OrderExits(flat, (world.x, world.z), (heading.x, heading.z));
            for (int k = 0; k < order.Count && k < 80; k++)
            {
                if (!isFree(cands[order[k]])) continue;
                spot = cands[order[k]];
                return true;
            }
            return false;
        }

        /// <summary>
        /// A slime on covered ship floor whose target lies outside the region its body reaches without squeezing: the spot in
        /// its own region that lies nearest the target. doorWidth is the narrowest opening that cuts it off. False when the target is reachable.
        /// </summary>
        public static bool KeepRoomSpot(Vector3 from, Vector3 to, float radius, out Vector3 spot, out float doorWidth)
        {
            spot = default;
            doorWidth = 0f;
            if (_graph == null || _ship == null || _freeWidth == null) return false;
            var a = _ship.InverseTransformPoint(from);
            int sa = NodeAt(a, 1.0f);
            if (sa < 0 || _graph[sa].Kind != FloorKind.Ship || !_graph[sa].Covered) return false;
            var b = _ship.InverseTransformPoint(to);
            int sb = NodeAt(b, 1.5f);
            if (sb < 0 || InRegion(from, to, radius)) return false;
            float body = Mathf.Round(2f * radius * 10f) / 10f;
            var region = Regions[(BuildId, sa, Mathf.RoundToInt(body * 10f))];
            float best = float.MaxValue;
            int pick = -1;
            doorWidth = float.MaxValue;
            foreach (int i in region)
            {
                var n = _graph[i];
                foreach (int j in _graph.Neighbours(i))
                    if (!region.Contains(j)) doorWidth = Mathf.Min(doorWidth, _freeWidth[j]);
                if (n.Kind != FloorKind.Ship || Mathf.Abs(n.Y - b.y) > ShipOpenings.SameLevel) continue;
                float dx = n.X - b.x, dz = n.Z - b.z;
                float d = dx * dx + dz * dz;
                if (d >= best) continue;
                var w = _ship.TransformPoint(new Vector3(n.X, n.Y, n.Z));
                if (OverlapsOpening(w, radius) || ShipDoorGate.IsOuterSpot(w)) continue;
                best = d; pick = i;
            }
            if (doorWidth == float.MaxValue) doorWidth = 0f;
            if (pick < 0) return false;
            spot = _ship.TransformPoint(new Vector3(_graph[pick].X, _graph[pick].Y, _graph[pick].Z));
            return true;
        }

        private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }
    }
}
