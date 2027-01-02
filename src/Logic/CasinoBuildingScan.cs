namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Decides when the casino building needs its full collider and transform walk again. The walk is costly and the building rarely changes,
    /// so it runs once per (building, hierarchy size) key, and again after <see cref="Reset"/>.
    /// </summary>
    public sealed class CasinoBuildingScan
    {
        private bool _have;
        private int _id, _count;

        /// <summary>How many full scans this instance asked for.</summary>
        public int FullScans { get; private set; }

        /// <summary>True when the caller must walk the building now. The key is remembered, so the next call with the same key gives false.</summary>
        public bool NeedsScan(int buildingId, int hierarchyCount)
        {
            if (_have && _id == buildingId && _count == hierarchyCount) return false;
            _have = true; _id = buildingId; _count = hierarchyCount;
            FullScans++;
            return true;
        }

        /// <summary>Forget the key: the next look scans.</summary>
        public void Reset() { _have = false; }
    }
}
