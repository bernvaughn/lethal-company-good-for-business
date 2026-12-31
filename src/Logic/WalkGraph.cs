using System;
using System.Collections;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Ship is a floor of the ship. Ground is a floor on the nav mesh outside it. Link is any other walkable floor between them, such as a ramp.</summary>
    public enum FloorKind { Ship, Ground, Link }

    public struct FloorNode
    {
        public int Ix, Iz;
        public float X, Y, Z;
        public FloorKind Kind;
        /// <summary>True when a ship collider lies above the node (a ceiling). The roof has none.</summary>
        public bool Covered;
        /// <summary>Side in metres of the biggest flat square the node is part of. 0 means not measured.</summary>
        public float Width;
    }

    /// <summary>What the floor filter dropped.</summary>
    public struct FilterStats { public int Raw, RawShip, Thin, Roof, CutOff, Kept; }

    /// <summary>
    /// Keeps only real floor of the ship. Rule, in order, for ship nodes (ground and link nodes always stay):
    /// 1. Width: the node is part of a flat block of at least 2 x 2 cells (every cell holds a node within maxStep of its height).
    ///    A one-cell run stays only as a stair: it has a lower neighbour (by 0.1 m or more) and, on the opposite side, a neighbour that is not lower.
    /// 2. Roof: a node with no ceiling above it, higher than the highest covered node plus maxStep, goes.
    /// 3. Reach: only the part of the map that joins the start point (the inside of the door), or the ground, stays.
    /// </summary>
    public static class FloorFilter
    {
        public const int MaxBlock = 6; // 3 m at ship resolution, enough for a scale-12 landing
        public const float StairSlope = 0.1f;

        public static List<FloorNode> Apply(IReadOnlyList<FloorNode> raw, float cell, float maxStep, Func<FloorNode, FloorNode, bool>? blocked,
            (float x, float y, float z)? start, out FilterStats stats)
        {
            var job = new Job(raw, cell, maxStep, blocked, start);
            var steps = job.Steps();
            while (steps.MoveNext()) { }
            stats = job.Stats;
            return job.Result;
        }

        /// <summary>The filter as a job that yields every <see cref="SliceEvery"/> units, so a caller can spread it over frames.</summary>
        public sealed class Job
        {
            private readonly IReadOnlyList<FloorNode> _raw;
            private readonly float _cell, _maxStep;
            private readonly Func<FloorNode, FloorNode, bool>? _blocked;
            private readonly (float x, float y, float z)? _start;
            public FilterStats Stats;
            public List<FloorNode> Result { get; private set; } = new List<FloorNode>();

            public Job(IReadOnlyList<FloorNode> raw, float cell, float maxStep, Func<FloorNode, FloorNode, bool>? blocked, (float x, float y, float z)? start)
            { _raw = raw; _cell = cell; _maxStep = maxStep; _blocked = blocked; _start = start; }

            public IEnumerator Steps()
            {
                var raw = _raw; float cell = _cell, maxStep = _maxStep; var blocked = _blocked; var start = _start;
                int tick = 0;
                var stats = new FilterStats { Raw = raw.Count };
                foreach (var r in raw) if (r.Kind == FloorKind.Ship) stats.RawShip++;
                var cells = new Dictionary<long, List<int>>();
                for (int i = 0; i < raw.Count; i++)
                {
                    long k = ((long)raw[i].Ix << 32) ^ (uint)raw[i].Iz;
                    if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<int>();
                    l.Add(i);
                    if ((i + 1) % FloodEvery == 0) yield return null;
                }
                yield return null;
                var width = new float[raw.Count];
                var keep = new bool[raw.Count];
                for (int i = 0; i < raw.Count; i++)
                {
                    var n = raw[i];
                    if (n.Kind != FloorKind.Ship) { width[i] = cell * MaxBlock; keep[i] = true; continue; }
                    int block = BlockSize(cells, raw, n, maxStep);
                    if (block >= 2) { width[i] = block * cell; keep[i] = true; }
                    else if (IsStair(cells, raw, n, maxStep, blocked)) { width[i] = 2 * cell; keep[i] = true; }
                    else stats.Thin++;
                    if (++tick % SliceEvery == 0) yield return null;
                }

                float topCovered = float.NegativeInfinity;
                for (int i = 0; i < raw.Count; i++)
                    if (keep[i] && raw[i].Kind == FloorKind.Ship && raw[i].Covered) topCovered = Math.Max(topCovered, raw[i].Y);
                yield return null;
                if (topCovered > float.NegativeInfinity)
                    for (int i = 0; i < raw.Count; i++)
                        if (keep[i] && raw[i].Kind == FloorKind.Ship && !raw[i].Covered && raw[i].Y > topCovered + maxStep) { keep[i] = false; stats.Roof++; }
                yield return null;

                var mid = new List<FloorNode>();
                for (int i = 0; i < raw.Count; i++)
                {
                    if (!keep[i]) continue;
                    var n = raw[i];
                    n.Width = width[i];
                    mid.Add(n);
                    if ((i + 1) % FloodEvery == 0) yield return null;
                }
                yield return null;
                var g = WalkGraph.Empty(cell, mid.Count);
                var fill = g.Fill(mid);
                while (fill.MoveNext()) yield return null;
                yield return null;
                var link = g.Link(maxStep, (a, b) => blocked != null && blocked(mid[a], mid[b]));
                while (link.MoveNext()) yield return null;
                yield return null;
                int startNode = start.HasValue ? WalkSeed.Pick(g, start.Value.x, start.Value.y + 0.1f, start.Value.z) : -1;
                bool anyCovered = false;
                foreach (var n in mid) if (n.Covered) { anyCovered = true; break; }
                var inKept = new bool[mid.Count];
                var seen = new bool[mid.Count];
                yield return null;
                for (int i = 0; i < mid.Count; i++)
                {
                    if (seen[i]) continue;
                    // The flood has its own stack, so a big component yields in the middle of it.
                    var comp = new List<int> { i };
                    var stack = new Stack<int>();
                    stack.Push(i);
                    seen[i] = true;
                    bool ok = !anyCovered && startNode < 0;
                    int flood = 0;
                    while (stack.Count > 0)
                    {
                        int j = stack.Pop();
                        if (mid[j].Kind != FloorKind.Ship) ok = true;
                        else if (startNode >= 0 ? j == startNode : mid[j].Covered) ok = true;
                        foreach (int m in g.Neighbours(j))
                            if (!seen[m]) { seen[m] = true; comp.Add(m); stack.Push(m); }
                        if (++flood % FloodEvery == 0) yield return null;
                    }
                    if (ok) foreach (int j in comp) inKept[j] = true;
                    if (++tick % SliceEvery == 0) yield return null;
                }
                var result = new List<FloorNode>();
                for (int i = 0; i < mid.Count; i++)
                {
                    if (inKept[i]) result.Add(mid[i]);
                    else stats.CutOff++;
                }
                stats.Kept = result.Count;
                Stats = stats;
                Result = result;
            }
        }

        /// <summary>How many units of work a job does between two yields.</summary>
        public const int SliceEvery = 16;

        /// <summary>Work units a flood fill does between two yields.</summary>
        public const int FloodEvery = 1024;

        /// <summary>Nodes the link step joins between two yields. Each node costs several edge rays, so this is small.</summary>
        public const int LinkEvery = 32;

        private static List<int>? Cell(Dictionary<long, List<int>> cells, int ix, int iz) =>
            cells.TryGetValue(((long)ix << 32) ^ (uint)iz, out var l) ? l : null;

        private static bool HasNear(Dictionary<long, List<int>> cells, IReadOnlyList<FloorNode> raw, int ix, int iz, float y, float maxStep)
        {
            var l = Cell(cells, ix, iz);
            if (l == null) return false;
            foreach (int i in l) if (Math.Abs(raw[i].Y - y) <= maxStep) return true;
            return false;
        }

        /// <summary>The side, in cells, of the biggest flat square (up to MaxBlock) that holds the node. 1 when none of 2 x 2.</summary>
        private static int BlockSize(Dictionary<long, List<int>> cells, IReadOnlyList<FloorNode> raw, FloorNode n, float maxStep)
        {
            for (int k = MaxBlock; k >= 2; k--)
                for (int ox = 0; ox < k; ox++)
                    for (int oz = 0; oz < k; oz++)
                    {
                        bool all = true;
                        for (int a = 0; a < k && all; a++)
                            for (int b = 0; b < k && all; b++)
                                if (!HasNear(cells, raw, n.Ix - ox + a, n.Iz - oz + b, n.Y, maxStep)) all = false;
                        if (all) return k;
                    }
            return 1;
        }

        private static bool IsStair(Dictionary<long, List<int>> cells, IReadOnlyList<FloorNode> raw, FloorNode n, float maxStep, Func<FloorNode, FloorNode, bool>? blocked)
        {
            var lower = new List<(int dx, int dz)>();
            var other = new List<(int dx, int dz)>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    var l = Cell(cells, n.Ix + dx, n.Iz + dz);
                    if (l == null) continue;
                    foreach (int i in l)
                    {
                        float dy = raw[i].Y - n.Y;
                        if (Math.Abs(dy) > maxStep || blocked != null && blocked(n, raw[i])) continue;
                        if (dy <= -StairSlope) lower.Add((dx, dz)); else other.Add((dx, dz));
                    }
                }
            foreach (var a in lower)
                foreach (var b in other)
                    if (a.dx * b.dx + a.dz * b.dz < 0) return true;
            return false;
        }
    }

    public enum NoRouteReason { None, NoStartFloor, NoGround, GroundUnreachable }

    /// <summary>
    /// A walk map of floor nodes on a grid. Several nodes may share a cell, one per deck.
    /// Two nodes in neighbouring cells join when their floors differ by at most maxStep and nothing blocks the line.
    /// Pure logic: the game side measures the floors and the walls.
    /// </summary>
    public sealed class WalkGraph
    {
        private readonly FloorNode[] _nodes;
        private readonly List<int>[] _adj;
        private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        private readonly float _cell;

        public int Count => _nodes.Length;
        /// <summary>How many neighbours a node has. A node beside a wall or on a stair has few.</summary>
        public int Degree(int i) => _adj[i].Count;
        public FloorNode this[int i] => _nodes[i];
        public float CellSize => _cell;
        /// <summary>The nodes joined to node i by a graph edge.</summary>
        public IReadOnlyList<int> Neighbours(int i) => _adj[i];

        /// <summary>The nodes within flat distance flat and height dy of a point.</summary>
        public List<int> NodesWithin(float x, float y, float z, float flat, float dy)
        {
            var result = new List<int>();
            int cx = (int)Math.Floor(x / _cell), cz = (int)Math.Floor(z / _cell);
            int reach = (int)Math.Ceiling(flat / _cell) + 1;
            for (int ox = -reach; ox <= reach; ox++)
                for (int oz = -reach; oz <= reach; oz++)
                {
                    if (!_cells.TryGetValue(Key(cx + ox, cz + oz), out var list)) continue;
                    foreach (int i in list)
                    {
                        float hx = _nodes[i].X - x, hz = _nodes[i].Z - z;
                        if (hx * hx + hz * hz > flat * flat || Math.Abs(_nodes[i].Y - y) > dy) continue;
                        result.Add(i);
                    }
                }
            return result;
        }

        public WalkGraph(float cellSize, float maxStep, IReadOnlyList<FloorNode> nodes, Func<int, int, bool> blocked) : this(cellSize, nodes)
        {
            var link = Link(maxStep, blocked);
            while (link.MoveNext()) { }
        }

        private WalkGraph(float cellSize, IReadOnlyList<FloorNode> nodes) : this(cellSize, nodes.Count)
        {
            var fill = Fill(nodes);
            while (fill.MoveNext()) { }
        }

        private WalkGraph(float cellSize, int count)
        {
            _cell = cellSize;
            _nodes = new FloorNode[count];
            _adj = new List<int>[count];
        }

        /// <summary>An empty graph for <paramref name="count"/> nodes. Run <see cref="Fill"/> to the end, then <see cref="Link"/>.</summary>
        public static WalkGraph Empty(float cellSize, int count) => new WalkGraph(cellSize, count);

        /// <summary>Takes the nodes in slices, so a big map does not make one long step.</summary>
        public IEnumerator Fill(IReadOnlyList<FloorNode> nodes)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                _nodes[i] = nodes[i];
                _adj[i] = new List<int>();
                long key = Key(nodes[i].Ix, nodes[i].Iz);
                if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<int>();
                list.Add(i);
                if ((i + 1) % FloorFilter.FloodEvery == 0) yield return null;
            }
        }

        /// <summary>A graph with its nodes and no edges yet. Run <see cref="Link"/> to the end before any query.</summary>
        public static WalkGraph Unlinked(float cellSize, IReadOnlyList<FloorNode> nodes) => new WalkGraph(cellSize, nodes);

        /// <summary>Joins the neighbouring nodes. Yields every <see cref="FloorFilter.LinkEvery"/> nodes.</summary>
        public IEnumerator Link(float maxStep, Func<int, int, bool> blocked)
        {
            for (int a = 0; a < _nodes.Length; a++)
            {
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (!_cells.TryGetValue(Key(_nodes[a].Ix + dx, _nodes[a].Iz + dz), out var near)) continue;
                        foreach (int b in near)
                        {
                            if (b <= a) continue;
                            if (Math.Abs(_nodes[a].Y - _nodes[b].Y) > maxStep) continue;
                            if (blocked(a, b)) continue;
                            _adj[a].Add(b);
                            _adj[b].Add(a);
                        }
                    }
                if ((a + 1) % FloorFilter.LinkEvery == 0) yield return null;
            }
        }

        /// <summary>Joins two nodes by hand. Used for the bridge over a small gap between the ship and the ground.</summary>
        public void AddEdge(int a, int b)
        {
            if (a == b || _adj[a].Contains(b)) return;
            _adj[a].Add(b);
            _adj[b].Add(a);
        }

        /// <summary>
        /// The fallback when no ground node joins the ship: the closest pair of a node the start can walk to and a ground node it cannot,
        /// within maxGap flat metres and maxDrop metres of height. False when no ground lies that near.
        /// </summary>
        public bool FindGroundBridge(int start, float maxGap, float maxDrop, out int from, out int ground, out float nearestGround, float maxDropDown = -1f)
        {
            if (maxDropDown < maxDrop) maxDropDown = maxDrop;
            // Link nodes whose component holds a ground node count as ground.
            var linkGround = new HashSet<int>();
            var seenLink = new HashSet<int>();
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_nodes[i].Kind != FloorKind.Link || seenLink.Contains(i)) continue;
                var comp = Reachable(i);
                bool hasGround = false;
                foreach (int j in comp) { seenLink.Add(j); if (_nodes[j].Kind == FloorKind.Ground) hasGround = true; }
                if (hasGround) foreach (int j in comp) if (_nodes[j].Kind == FloorKind.Link) linkGround.Add(j);
            }
            from = ground = -1;
            nearestGround = float.MaxValue;
            var reach = Reachable(start);
            if (reach.Count == 0) return false;
            float best = float.MaxValue;
            int span = (int)Math.Ceiling(maxGap / _cell) + 1;
            // Coarse buckets (one gap wide) of the ground the start cannot walk to: a floor node with none near is skipped at once.
            float bucket = Math.Max(maxGap, _cell);
            var buckets = new HashSet<long>();
            for (int b = 0; b < _nodes.Length; b++)
                if ((_nodes[b].Kind == FloorKind.Ground || linkGround.Contains(b)) && !reach.Contains(b))
                    buckets.Add(Key((int)Math.Floor(_nodes[b].X / bucket), (int)Math.Floor(_nodes[b].Z / bucket)));
            foreach (int a in reach)
            {
                if (_nodes[a].Kind == FloorKind.Ground) continue;
                int bx = (int)Math.Floor(_nodes[a].X / bucket), bz = (int)Math.Floor(_nodes[a].Z / bucket);
                bool any = false;
                for (int ox = -1; ox <= 1 && !any; ox++)
                    for (int oz = -1; oz <= 1 && !any; oz++) any = buckets.Contains(Key(bx + ox, bz + oz));
                if (!any) continue;
                // Only the cells within the gap: the same pair as a scan of every node, without the scan.
                for (int dx = -span; dx <= span; dx++)
                    for (int dz = -span; dz <= span; dz++)
                    {
                        if (!_cells.TryGetValue(Key(_nodes[a].Ix + dx, _nodes[a].Iz + dz), out var near)) continue;
                        foreach (int b in near)
                        {
                            if (_nodes[b].Kind != FloorKind.Ground && !linkGround.Contains(b) || reach.Contains(b)) continue;
                            float fx = _nodes[a].X - _nodes[b].X, fz = _nodes[a].Z - _nodes[b].Z;
                            float flat = (float)Math.Sqrt(fx * fx + fz * fz);
                            nearestGround = Math.Min(nearestGround, flat);
                            float dy = Math.Abs(_nodes[a].Y - _nodes[b].Y);
                            float limit = _nodes[b].Y < _nodes[a].Y ? maxDropDown : maxDrop;
                            if (flat > maxGap || dy > limit) continue;
                            float cost = flat + 2f * dy;
                            if (cost >= best) continue;
                            best = cost; from = a; ground = b;
                        }
                    }
            }
            if (from < 0) nearestGround = NearestOutside(reach, linkGround);
            return from >= 0;
        }

        /// <summary>The flat distance from the start's floor to the nearest ground it cannot walk to. Sampled (at most 150 floor nodes), so it is a close figure for the log, not exact.</summary>
        private float NearestOutside(HashSet<int> reach, HashSet<int> linkGround)
        {
            var targets = new List<int>();
            for (int b = 0; b < _nodes.Length; b++)
                if ((_nodes[b].Kind == FloorKind.Ground || linkGround.Contains(b)) && !reach.Contains(b)) targets.Add(b);
            if (targets.Count == 0) return float.MaxValue;
            int stride = Math.Max(1, reach.Count / 150), k = 0;
            float nearest = float.MaxValue;
            foreach (int a in reach)
            {
                if (_nodes[a].Kind == FloorKind.Ground || k++ % stride != 0) continue;
                foreach (int b in targets)
                {
                    float fx = _nodes[a].X - _nodes[b].X, fz = _nodes[a].Z - _nodes[b].Z;
                    nearest = Math.Min(nearest, fx * fx + fz * fz);
                }
            }
            return nearest == float.MaxValue ? nearest : (float)Math.Sqrt(nearest);
        }

        private float _maxWidth = -1f;

        /// <summary>The narrowest floor a body may use. It is clamped to the widest floor of the map and to 1 m, so a big slime still gets a path.</summary>
        private float EffectiveWidth(float minWidth)
        {
            if (minWidth <= 0f) return 0f;
            if (_maxWidth < 0f)
            {
                _maxWidth = 0f;
                foreach (var n in _nodes) if (n.Width > _maxWidth) _maxWidth = n.Width;
            }
            return Math.Min(Math.Min(minWidth, _maxWidth), 1f);
        }

        private bool TooThin(int i, float minWidth)
        {
            float w = EffectiveWidth(minWidth);
            return w > 0f && _nodes[i].Width < w;
        }

        /// <summary>
        /// The floor node to send a body back to when it stands off the map (on a rail, a ledge or the roof).
        /// Nearest by flat distance, a drop costs twice, a climb four times. The search covers the whole map.
        /// </summary>
        public int ReturnNode(float x, float y, float z, float minWidth = 0f)
        {
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (TooThin(i, minWidth)) continue;
                float hx = _nodes[i].X - x, hz = _nodes[i].Z - z;
                float dy = _nodes[i].Y - y;
                float cost = (float)Math.Sqrt(hx * hx + hz * hz) + (dy > 0f ? 4f * dy : -2f * dy);
                if (cost >= bestCost) continue;
                best = i; bestCost = cost;
            }
            return best;
        }

        /// <summary>
        /// The nearest node at least minMove away (3D) that the caller accepts. Never the node under the body.
        /// At most 80 nodes are offered to the check, nearest first.
        /// </summary>
        public int SafeNode(float x, float y, float z, float minMove, float minWidth, Func<FloorNode, bool> isFree)
        {
            var order = new List<(float d, int i)>();
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (TooThin(i, minWidth)) continue;
                float dx = _nodes[i].X - x, dy = _nodes[i].Y - y, dz = _nodes[i].Z - z;
                float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (d < minMove) continue;
                order.Add((d, i));
            }
            order.Sort((p, q) => p.d.CompareTo(q.d));
            for (int k = 0; k < order.Count && k < 80; k++)
                if (isFree(_nodes[order[k].i])) return order[k].i;
            return -1;
        }

        /// <summary>The floor of the map in the cell of (x, z) that lies nearest expectedY, when it is within tol. The hop landing check uses it.</summary>
        public bool FloorNear(float x, float z, float expectedY, float tol, out float y)
        {
            y = 0f;
            if (!_cells.TryGetValue(Key((int)Math.Floor(x / _cell), (int)Math.Floor(z / _cell)), out var list)) return false;
            float best = tol;
            bool found = false;
            foreach (int i in list)
            {
                float d = Math.Abs(_nodes[i].Y - expectedY);
                if (d > best) continue;
                best = d; y = _nodes[i].Y; found = true;
            }
            return found;
        }

        private static long Key(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;

        private float Dist(int a, int b)
        {
            float dx = _nodes[a].X - _nodes[b].X, dy = _nodes[a].Y - _nodes[b].Y, dz = _nodes[a].Z - _nodes[b].Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// The node for a point: the floor the point is standing on. Nodes more than half a metre above the point
        /// only count when nothing else is near. Returns -1 when no node is within maxDist on the floor plane.
        /// </summary>
        public int NearestNode(float x, float y, float z, float maxDist = 1.5f, float minWidth = 0f)
        {
            int cx = (int)Math.Floor(x / _cell), cz = (int)Math.Floor(z / _cell);
            int reach = (int)Math.Ceiling(maxDist / _cell);
            int best = -1;
            float bestCost = float.MaxValue;
            bool bestAbove = true;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dz = -reach; dz <= reach; dz++)
                {
                    if (!_cells.TryGetValue(Key(cx + dx, cz + dz), out var list)) continue;
                    foreach (int i in list)
                    {
                        if (TooThin(i, minWidth)) continue;
                        float hx = _nodes[i].X - x, hz = _nodes[i].Z - z;
                        float h = (float)Math.Sqrt(hx * hx + hz * hz);
                        if (h > maxDist) continue;
                        float dy = _nodes[i].Y - y;
                        bool above = dy > 0.5f;
                        float cost = h + 2f * Math.Abs(dy);
                        if (best >= 0 && (above && !bestAbove || above == bestAbove && cost >= bestCost)) continue;
                        best = i; bestCost = cost; bestAbove = above;
                    }
                }
            return best;
        }

        /// <summary>A* over the graph. Cost is the 3D length. Returns the nodes from start to the goal, or null.</summary>
        public List<int>? FindPath(int start, int goal, float minWidth = 0f)
        {
            if (start < 0 || goal < 0) return null;
            return Search(start, i => i == goal, i => Dist(i, goal), minWidth);
        }

        /// <summary>The cheapest path from start to any node the predicate accepts. Returns null when there is none.</summary>
        public List<int>? FindPath(int start, Func<int, bool> isGoal) => start < 0 ? null : Search(start, isGoal, _ => 0f, 0f);

        // Search buffers are reused. A stamp marks a slot as used in this search, so nothing is cleared per call.
        private float[]? _g;
        private int[]? _from, _stamp, _closedStamp;
        private int _gen;
        private (float f, int n)[] _heap = new (float f, int n)[256];
        private int _heapCount;
        /// <summary>Nodes taken off the open list by the last search. The benchmark counts them.</summary>
        public int LastExpanded { get; private set; }

        private static bool HeapLess((float f, int n) p, (float f, int n) q) => p.f != q.f ? p.f < q.f : p.n < q.n;

        private void HeapPush((float f, int n) item)
        {
            if (_heapCount == _heap.Length) Array.Resize(ref _heap, _heapCount * 2);
            int i = _heapCount++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (!HeapLess(item, _heap[parent])) break;
                _heap[i] = _heap[parent];
                i = parent;
            }
            _heap[i] = item;
        }

        private (float f, int n) HeapPop()
        {
            var top = _heap[0];
            var last = _heap[--_heapCount];
            int i = 0;
            while (true)
            {
                int c = 2 * i + 1;
                if (c >= _heapCount) break;
                if (c + 1 < _heapCount && HeapLess(_heap[c + 1], _heap[c])) c++;
                if (!HeapLess(_heap[c], last)) break;
                _heap[i] = _heap[c];
                i = c;
            }
            if (_heapCount > 0) _heap[i] = last;
            return top;
        }

        private List<int>? Search(int start, Func<int, bool> isGoal, Func<int, float> heuristic, float minWidth)
        {
            int count = _nodes.Length;
            if (_g == null)
            {
                _g = new float[count]; _from = new int[count]; _stamp = new int[count]; _closedStamp = new int[count];
            }
            var g = _g; var from = _from!; var stamp = _stamp!; var closed = _closedStamp!;
            if (++_gen == int.MaxValue) { Array.Clear(stamp, 0, count); Array.Clear(closed, 0, count); _gen = 1; }
            int gen = _gen;
            LastExpanded = 0;
            stamp[start] = gen; g[start] = 0f; from[start] = -1;
            _heapCount = 0;
            HeapPush((heuristic(start), start));
            while (_heapCount > 0)
            {
                int n = HeapPop().n;
                if (closed[n] == gen) continue;
                closed[n] = gen;
                LastExpanded++;
                if (isGoal(n))
                {
                    var path = new List<int>();
                    for (int c = n; c >= 0; c = from[c]) path.Add(c);
                    path.Reverse();
                    return path;
                }
                var adj = _adj[n];
                for (int k = 0; k < adj.Count; k++)
                {
                    int m = adj[k];
                    if (closed[m] == gen || TooThin(m, minWidth)) continue;
                    float ng = g[n] + Dist(n, m);
                    if (stamp[m] == gen && ng >= g[m]) continue;
                    stamp[m] = gen; g[m] = ng; from[m] = n;
                    HeapPush((ng + heuristic(m), m));
                }
            }
            return null;
        }

        /// <summary>The path from the start floor to the nearest ground node. Null with the reason when there is none.</summary>
        public List<int>? RouteOut(int start, out NoRouteReason reason)
        {
            reason = NoRouteReason.None;
            if (start < 0 || start >= _nodes.Length) { reason = NoRouteReason.NoStartFloor; return null; }
            bool anyGround = false;
            foreach (var n in _nodes) if (n.Kind == FloorKind.Ground) { anyGround = true; break; }
            if (!anyGround) { reason = NoRouteReason.NoGround; return null; }
            var path = FindPath(start, i => _nodes[i].Kind == FloorKind.Ground);
            if (path == null) reason = NoRouteReason.GroundUnreachable;
            return path;
        }

        /// <summary>Every node the start can walk to, including itself.</summary>
        public HashSet<int> Reachable(int start)
        {
            var seen = new HashSet<int>();
            if (start < 0 || start >= _nodes.Length) return seen;
            var stack = new Stack<int>();
            stack.Push(start);
            seen.Add(start);
            while (stack.Count > 0)
            {
                int n = stack.Pop();
                foreach (int m in _adj[n]) if (seen.Add(m)) stack.Push(m);
            }
            return seen;
        }

        /// <summary>
        /// The corner points of a path. A node on a straight, level stretch is dropped. A node where the
        /// height changes stays, so a hop never cuts across a stair.
        /// </summary>
        public List<(float x, float y, float z)> Corners(IReadOnlyList<int> path)
        {
            var list = new List<(float x, float y, float z)>();
            for (int i = 0; i < path.Count; i++)
            {
                var n = _nodes[path[i]];
                if (i > 0 && i < path.Count - 1)
                {
                    var p = _nodes[path[i - 1]];
                    var q = _nodes[path[i + 1]];
                    bool level = Math.Abs(n.Y - p.Y) < 0.05f && Math.Abs(q.Y - n.Y) < 0.05f;
                    float cross = (n.X - p.X) * (q.Z - n.Z) - (n.Z - p.Z) * (q.X - n.X);
                    if (level && Math.Abs(cross) < 1e-4f) continue;
                }
                list.Add((n.X, n.Y, n.Z));
            }
            return list;
        }

        /// <summary>How many decks the ship nodes make. A deck is a level with many nodes. The nodes of a stair do not count.</summary>
        public int DeckCount(ISet<int>? only = null)
        {
            var bins = new SortedDictionary<int, int>();
            for (int i = 0; i < _nodes.Length; i++)
            {
                var n = _nodes[i];
                if (n.Kind != FloorKind.Ship || only != null && !only.Contains(i)) continue;
                int b = (int)Math.Floor(n.Y / 0.25f);
                bins.TryGetValue(b, out int c);
                bins[b] = c + 1;
            }
            if (bins.Count == 0) return 0;
            int max = 0;
            foreach (var c in bins.Values) max = Math.Max(max, c);
            int decks = 0, last = int.MinValue;
            foreach (var kv in bins)
            {
                if (kv.Value < Math.Max(3, max * 0.15f)) continue;
                if (last == int.MinValue || (kv.Key - last) * 0.25f > 0.5f) decks++;
                last = kv.Key;
            }
            return decks;
        }
    }
}
