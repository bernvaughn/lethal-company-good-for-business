using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The napping hosts that still want a rider, each with the time its next invite is due. Oldest due first, so no sleeper starves.
    /// At most <c>cap</c> hosts leave the queue per call. Time is whatever clock the caller passes. No game types.
    /// </summary>
    public sealed class StackInviteQueue
    {
        private readonly Dictionary<ulong, float> _due = new Dictionary<ulong, float>();

        public int Count => _due.Count;
        public bool Contains(ulong id) => _due.ContainsKey(id);

        /// <summary>A host that starts a nap: its first invite is due now.</summary>
        public void Enroll(ulong id, float now) { if (!_due.ContainsKey(id)) _due[id] = now; }

        /// <summary>After a try: the next invite in 15 to 30 s.</summary>
        public void Requeue(ulong id, float now, float roll) => _due[id] = now + StackRules.NextInvite(roll);

        public void Remove(ulong id) => _due.Remove(id);
        public void Clear() => _due.Clear();

        /// <summary>The hosts due now, oldest first, at most <paramref name="cap"/>. A host taken is not removed: the caller requeues or removes it.</summary>
        public void TakeDue(float now, int cap, List<ulong> into)
        {
            into.Clear();
            foreach (var kv in _due)
            {
                if (kv.Value > now) continue;
                int at = into.Count;
                if (at == cap && !Older(kv, into, cap - 1)) continue;
                if (at == cap) into.RemoveAt(cap - 1);
                int i = into.Count;
                while (i > 0 && Before(kv.Key, kv.Value, into[i - 1])) i--;
                into.Insert(i, kv.Key);
            }
        }

        private bool Before(ulong id, float due, ulong other) => due < _due[other] || (due == _due[other] && id < other);
        private bool Older(KeyValuePair<ulong, float> kv, List<ulong> into, int last) => Before(kv.Key, kv.Value, into[last]);
    }
}
