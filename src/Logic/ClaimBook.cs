using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Who holds a claim on an item. Each claim has one owner. Another owner cannot take it or free it.
    /// An owner id of 0 means nobody. No game types.
    /// </summary>
    public sealed class ClaimBook<T> where T : class
    {
        private readonly Dictionary<T, int> _owner = new Dictionary<T, int>();

        public int Count => _owner.Count;

        /// <summary>The owner of the claim, or 0 when nobody holds it.</summary>
        public int HolderOf(T item) => _owner.TryGetValue(item, out var o) ? o : 0;

        /// <summary>True when the item is free or already held by this owner.</summary>
        public bool TryClaim(int owner, T item)
        {
            if (_owner.TryGetValue(item, out var o) && o != owner) return false;
            _owner[item] = owner;
            return true;
        }

        /// <summary>Takes the claim, whoever held it. For an item that the owner picked up or dropped itself.</summary>
        public void Force(int owner, T item) => _owner[item] = owner;

        /// <summary>Frees the claim only when this owner holds it.</summary>
        public bool Release(int owner, T item)
        {
            if (!_owner.TryGetValue(item, out var o) || o != owner) return false;
            _owner.Remove(item);
            return true;
        }

        public int ReleaseAll(int owner)
        {
            var mine = new List<T>();
            foreach (var kv in _owner) if (kv.Value == owner) mine.Add(kv.Key);
            foreach (var k in mine) _owner.Remove(k);
            return mine.Count;
        }

        /// <summary>Frees every claim whose owner is not live. Returns how many it freed.</summary>
        public int Sweep(Func<int, bool> live)
        {
            var dead = new List<T>();
            foreach (var kv in _owner) if (!live(kv.Value)) dead.Add(kv.Key);
            foreach (var k in dead) _owner.Remove(k);
            return dead.Count;
        }

        /// <summary>Frees the claims of items that no longer exist.</summary>
        public int Prune(Func<T, bool> gone)
        {
            var list = new List<T>();
            foreach (var kv in _owner) if (gone(kv.Key)) list.Add(kv.Key);
            foreach (var k in list) _owner.Remove(k);
            return list.Count;
        }
    }
}
