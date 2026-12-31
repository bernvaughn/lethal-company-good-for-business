using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The slimes of a landing plan launch a few per frame, in the planned order, instead of all in one frame.
    /// Each keeps its planned delay, less the time that passed since the plan was made.
    /// </summary>
    public sealed class LaunchQueue<T>
    {
        private readonly List<(T item, float delay)> _items = new List<(T, float)>();
        private int _next;

        public LaunchQueue(IReadOnlyList<T> inOrder, IReadOnlyList<float> delays)
        {
            if (inOrder.Count != delays.Count) throw new ArgumentException("one delay for each item");
            for (int i = 0; i < inOrder.Count; i++) _items.Add((inOrder[i], delays[i]));
        }

        public int Count => _items.Count - _next;
        public bool Empty => _next >= _items.Count;

        /// <summary>The next item and its remaining delay (never below zero), or false when the queue is empty.</summary>
        public bool TryTake(float secondsSincePlan, out T item, out float delay)
        {
            if (Empty) { item = default!; delay = 0f; return false; }
            var e = _items[_next++];
            item = e.item;
            delay = Math.Max(0f, e.delay - secondsSincePlan);
            return true;
        }

        public void Clear() => _next = _items.Count;
    }
}
