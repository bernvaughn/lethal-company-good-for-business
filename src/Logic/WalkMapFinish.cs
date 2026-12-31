using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Everything the walk map still has to know once its graph is linked. Plain data, made on a worker thread.</summary>
    public sealed class WalkMapFinishResult
    {
        public int[] Comp = System.Array.Empty<int>();
        public float[] Widths = System.Array.Empty<float>();
        public bool HasExtent;
        public (float X, float Y, float Z) ShipLo, ShipHi;
        public int ShipNodes, GroundNodes, Decks;
        public float MinX, MaxX, MinZ, MaxZ;
        /// <summary>Ship nodes with at least 6 links, by component, and in node order.</summary>
        public Dictionary<int, List<int>> ShipByComp = new Dictionary<int, List<int>>();
        public List<int> DeckNodes = new List<int>();
        /// <summary>The node nearest the seed point, or -1.</summary>
        public int Start = -1;
        public List<int>? Path;
        public NoRouteReason Why;
        /// <summary>True when the ground was not joined and a bridge over a gap was looked for.</summary>
        public bool BridgeTried, Bridged;
        public int BridgeFrom, BridgeGround;
        public float BridgeNearest;
    }

    /// <summary>
    /// The last part of a walk map build: components, free widths, ship extent, decks, the seed node, the route out and the ground bridge.
    /// It uses the graph and the node list only, with no game types, so it runs on a worker thread. The worker owns the graph until it ends.
    /// The old code did this in the final main-thread step: <c>FindGroundBridge</c> alone took 72 to 358 ms on a 19,000 node map with no ground joined.
    /// </summary>
    public static class WalkMapFinish
    {
        public static WalkMapFinishResult Compute(WalkGraph graph, IReadOnlyList<FloorNode> list, (float X, float Y, float Z) seedLocal, bool withGround, float bridgeGap)
        {
            var r = new WalkMapFinishResult();
            int count = graph.Count;
            var comp = new int[count];
            for (int i = 0; i < count; i++) comp[i] = -1;
            int id = 0;
            for (int i = 0; i < count; i++)
            {
                if (comp[i] >= 0) continue;
                foreach (int j in graph.Reachable(i)) comp[j] = id;
                id++;
            }
            r.Comp = comp;
            var widths = new float[count];
            var steps = ShipOpenings.FreeWidthsSteps(graph, widths);
            while (steps.MoveNext()) { }
            r.Widths = widths;

            bool first = true;
            r.MinX = float.MaxValue; r.MinZ = float.MaxValue; r.MaxX = float.MinValue; r.MaxZ = float.MinValue;
            foreach (var n in list)
            {
                if (n.X < r.MinX) r.MinX = n.X;
                if (n.X > r.MaxX) r.MaxX = n.X;
                if (n.Z < r.MinZ) r.MinZ = n.Z;
                if (n.Z > r.MaxZ) r.MaxZ = n.Z;
                if (n.Kind == FloorKind.Ship)
                {
                    r.ShipNodes++;
                    if (first) { r.ShipLo = r.ShipHi = (n.X, n.Y, n.Z); first = false; r.HasExtent = true; }
                    else
                    {
                        r.ShipLo = (System.Math.Min(r.ShipLo.X, n.X), System.Math.Min(r.ShipLo.Y, n.Y), System.Math.Min(r.ShipLo.Z, n.Z));
                        r.ShipHi = (System.Math.Max(r.ShipHi.X, n.X), System.Math.Max(r.ShipHi.Y, n.Y), System.Math.Max(r.ShipHi.Z, n.Z));
                    }
                }
                else if (n.Kind == FloorKind.Ground) r.GroundNodes++;
            }

            for (int i = 0; i < count; i++)
            {
                if (graph[i].Kind != FloorKind.Ship || graph.Degree(i) < 6) continue;
                if (!r.ShipByComp.TryGetValue(comp[i], out var l)) r.ShipByComp[comp[i]] = l = new List<int>();
                l.Add(i);
                r.DeckNodes.Add(i);
            }
            r.Decks = graph.DeckCount();
            r.Start = WalkSeed.Pick(graph, seedLocal.X, seedLocal.Y + 0.1f, seedLocal.Z);
            if (!withGround) return r;
            r.Path = graph.RouteOut(r.Start, out var why);
            r.Why = why;
            if (r.Path == null && why == NoRouteReason.GroundUnreachable && r.Start >= 0)
            {
                // The ground is there but no walk joins it (a sand bank, a step, a gap). Look wider: bridge the nearest gap.
                r.BridgeTried = true;
                if (graph.FindGroundBridge(r.Start, bridgeGap, 2f, out int from, out int gnd, out float nearest, 3f))
                {
                    graph.AddEdge(from, gnd);
                    r.Bridged = true;
                    r.BridgeFrom = from;
                    r.BridgeGround = gnd;
                    r.Path = graph.RouteOut(r.Start, out why);
                    r.Why = why;
                }
                r.BridgeNearest = nearest;
            }
            return r;
        }
    }
}
