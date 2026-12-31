using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Remembers the corner list of a walk-map route between the same two nodes, and for a failed search the fact that there is no route.
    /// A new map build clears it. The oldest entry goes first when the cache is full. Pure logic: the key is plain numbers.
    /// </summary>
    public sealed class RouteCache<T> where T : class
    {
        public const int Capacity = 256;

        private readonly Dictionary<long, LinkedListNode<Entry>> _map = new Dictionary<long, LinkedListNode<Entry>>();
        private readonly LinkedList<Entry> _order = new LinkedList<Entry>();
        private int _build = int.MinValue;

        private struct Entry { public long Key; public T? Value; }

        public int Count => _map.Count;
        public int Hits { get; private set; }
        public int Misses { get; private set; }

        /// <summary>The key of one route. The width goes in 0.25 m steps, so slimes of near sizes share a route.</summary>
        public static long Key(int start, int goal, float minWidth) =>
            ((long)start << 36) ^ ((long)goal << 8) ^ (uint)Math.Min(255, Math.Max(0, (int)Math.Ceiling(minWidth * 4f)));

        /// <summary>True when the route is known. <paramref name="route"/> is null for a known "no route".</summary>
        public bool TryGet(int build, long key, out T? route)
        {
            Sync(build);
            if (_map.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                route = node.Value.Value;
                Hits++;
                return true;
            }
            route = null;
            Misses++;
            return false;
        }

        public void Put(int build, long key, T? route)
        {
            Sync(build);
            if (_map.TryGetValue(key, out var old)) { _order.Remove(old); _map.Remove(key); }
            if (_map.Count >= Capacity)
            {
                var last = _order.Last!;
                _map.Remove(last.Value.Key);
                _order.RemoveLast();
            }
            _map[key] = _order.AddFirst(new Entry { Key = key, Value = route });
        }

        private void Sync(int build)
        {
            if (build == _build) return;
            _build = build;
            _map.Clear();
            _order.Clear();
        }
    }

    /// <summary>
    /// One shared queue for walk-map and nav-mesh plans with a hard cost cap per frame. A slime asks once; if the frame has no room it
    /// gets "wait" and asks again next frame. A slime gets at most one plan per frame. The queue never blocks the hop arc: a slime that
    /// has a route keeps walking it.
    /// </summary>
    public sealed class PlanQueue
    {
        /// <summary>Hard cap of plan time per frame, in ms.</summary>
        public const double PlanMs = 1.0;

        private int _frame = int.MinValue;
        private double _spent;
        private readonly HashSet<ulong> _planned = new HashSet<ulong>();
        private readonly List<(ulong slime, int lastAsk)> _waiting = new List<(ulong, int)>();
        public int Deferred { get; private set; }
        /// <summary>A waiting slime that has not asked again for this many frames has left the queue (it died or rested).</summary>
        public const int StaleFrames = 4;

        private void Roll(int frame)
        {
            if (frame == _frame) return;
            _frame = frame; _spent = 0; _planned.Clear();
        }

        /// <summary>True when this slime may plan now. The slime that has waited longest goes first.</summary>
        public bool TryBegin(int frame, ulong slime)
        {
            Roll(frame);
            while (_waiting.Count > 0 && frame - _waiting[0].lastAsk > StaleFrames) _waiting.RemoveAt(0);
            int at = _waiting.FindIndex(w => w.slime == slime);
            if (at >= 0) _waiting[at] = (slime, frame);
            bool headOrFree = _waiting.Count == 0 || _waiting[0].slime == slime;
            if (_planned.Contains(slime) || _spent >= PlanMs || !headOrFree)
            {
                if (at < 0) _waiting.Add((slime, frame));
                Deferred++;
                return false;
            }
            if (at >= 0) _waiting.RemoveAt(at);
            return true;
        }

        /// <summary>Records the ms a plan took. The plan that ran has used its turn this frame.</summary>
        public void End(int frame, ulong slime, double ms)
        {
            Roll(frame);
            _spent += ms;
            _planned.Add(slime);
        }

        public double SpentThisFrame(int frame) { Roll(frame); return _spent; }
        public void Clear() { _waiting.Clear(); _planned.Clear(); _spent = 0; _frame = int.MinValue; }
    }
}
