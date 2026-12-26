using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What the host sees of one bee hive.</summary>
    public struct HiveView
    {
        public int Id;
        public bool Exists;
        public bool Held;
        public bool InShip;
        public bool BeesAlive;

        /// <summary>A hive a slime may take: it is there, its bees live, and no player has taken it.</summary>
        public bool IsFree => Exists && BeesAlive && !Held && !InShip;
    }

    /// <summary>Host only. Tracks which hive each Bee Lover slime has claimed, so two slimes never take one hive.</summary>
    public sealed class BeeHuntClaims
    {
        private readonly Dictionary<int, int> _bySlime = new Dictionary<int, int>();
        private readonly Dictionary<int, List<int>> _many = new Dictionary<int, List<int>>();

        /// <summary>Returns a free hive that no other slime claimed, or null. A slime that used its day gets null.</summary>
        public int? TryClaim(int slimeId, bool usedToday, IEnumerable<HiveView> hives)
        {
            if (usedToday || _bySlime.ContainsKey(slimeId)) return null;
            foreach (var h in hives)
            {
                if (!h.IsFree || IsClaimed(h.Id)) continue;
                _bySlime[slimeId] = h.Id;
                return h.Id;
            }
            return null;
        }

        /// <summary>Ends the trip and drops the claim. True only if the hive is still free, so the day is spent.</summary>
        public bool Finish(int slimeId, HiveView now)
        {
            if (!_bySlime.TryGetValue(slimeId, out var id)) return false;
            _bySlime.Remove(slimeId);
            return now.Id == id && now.IsFree;
        }

        /// <summary>A too-big slime takes every free hive that no other slime claimed. Null when it used its day or there is none.</summary>
        public List<int>? TryClaimAll(int slimeId, bool usedToday, IEnumerable<HiveView> hives)
        {
            if (usedToday || _bySlime.ContainsKey(slimeId) || _many.ContainsKey(slimeId)) return null;
            var ids = new List<int>();
            foreach (var h in hives)
                if (h.IsFree && !IsClaimed(h.Id) && !ids.Contains(h.Id)) ids.Add(h.Id);
            if (ids.Count == 0) return null;
            _many[slimeId] = ids;
            return new List<int>(ids);
        }

        /// <summary>Ends a multi-hive trip and drops the claims. Returns the claimed ids that are still free.</summary>
        public List<int> FinishAll(int slimeId, IEnumerable<HiveView> now)
        {
            var result = new List<int>();
            if (!_many.TryGetValue(slimeId, out var ids)) return result;
            _many.Remove(slimeId);
            foreach (var h in now)
                if (h.IsFree && ids.Contains(h.Id) && !result.Contains(h.Id)) result.Add(h.Id);
            return result;
        }

        public void Release(int slimeId) { _bySlime.Remove(slimeId); _many.Remove(slimeId); }

        public void Reset() { _bySlime.Clear(); _many.Clear(); }

        public bool IsClaimed(int hiveId)
        {
            foreach (var v in _bySlime.Values)
                if (v == hiveId) return true;
            foreach (var l in _many.Values)
                if (l.Contains(hiveId)) return true;
            return false;
        }
    }
}
