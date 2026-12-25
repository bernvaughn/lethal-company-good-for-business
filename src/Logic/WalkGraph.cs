using System;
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

        public WalkGraph(float cellSize, float maxStep, IReadOnlyList<FloorNode> nodes, Func<int, int, bool> blocked)
        {
            _cell = cellSize;
            _nodes = new FloorNode[nodes.Count];
            _adj = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                _nodes[i] = nodes[i];
                _adj[i] = new List<int>();
                long key = Key(nodes[i].Ix, nodes[i].Iz);
                if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<int>();
                list.Add(i);
            }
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
            }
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
        public int NearestNode(float x, float y, float z, float maxDist = 1.5f)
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
        public List<int>? FindPath(int start, int goal)
        {
            if (start < 0 || goal < 0) return null;
            return Search(start, i => i == goal, i => Dist(i, goal));
        }

        /// <summary>The cheapest path from start to any node the predicate accepts. Returns null when there is none.</summary>
        public List<int>? FindPath(int start, Func<int, bool> isGoal) => start < 0 ? null : Search(start, isGoal, _ => 0f);

        private List<int>? Search(int start, Func<int, bool> isGoal, Func<int, float> heuristic)
        {
            var g = new float[_nodes.Length];
            var from = new int[_nodes.Length];
            var closed = new bool[_nodes.Length];
            for (int i = 0; i < g.Length; i++) { g[i] = float.MaxValue; from[i] = -1; }
            g[start] = 0f;
            var open = new SortedSet<(float f, int n)>(Comparer<(float f, int n)>.Create((p, q) => p.f != q.f ? p.f.CompareTo(q.f) : p.n.CompareTo(q.n)));
            open.Add((heuristic(start), start));
            while (open.Count > 0)
            {
                var top = open.Min;
                open.Remove(top);
                int n = top.n;
                if (closed[n]) continue;
                closed[n] = true;
                if (isGoal(n))
                {
                    var path = new List<int>();
                    for (int c = n; c >= 0; c = from[c]) path.Add(c);
                    path.Reverse();
                    return path;
                }
                foreach (int m in _adj[n])
                {
                    if (closed[m]) continue;
                    float ng = g[n] + Dist(n, m);
                    if (ng >= g[m]) continue;
                    g[m] = ng;
                    from[m] = n;
                    open.Add((ng + heuristic(m), m));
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
