using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Idle spots computed once per walk map build and landing, then handed out one claim each. An awake idle slime asks the pool
    /// instead of running a floor jump search or a spot search on every hop. A spot has a region (a floor of the ship, or the moon)
    /// and a radius class: the largest body radius it fits.
    /// </summary>
    public sealed class IdleSpotPool
    {
        public struct Spot
        {
            public float X, Y, Z;
            public int Region;
            public float MaxRadius;
        }

        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<ulong> _claim = new List<ulong>(); // 0 = free
        private int _buildId = -1, _landingId = -1;
        private bool _ready;
        public const float ClaimClear = 1.5f;

        public int Count => _spots.Count;
        public bool Ready => _ready;
        public bool IsFor(int buildId, int landingId) => _ready && buildId == _buildId && landingId == _landingId;

        public void Reset(int buildId, int landingId)
        {
            _spots.Clear();
            _claim.Clear();
            _buildId = buildId;
            _landingId = landingId;
            _ready = false;
        }

        public void Add(float x, float y, float z, int region, float maxRadius)
        {
            _spots.Add(new Spot { X = x, Y = y, Z = z, Region = region, MaxRadius = maxRadius });
            _claim.Add(0UL);
        }

        public void MarkReady() => _ready = true;

        /// <summary>Gives back every claim of this slime. Its id is never 0 (ids start at 1; 0 is the free mark).</summary>
        public void Release(ulong id)
        {
            for (int i = 0; i < _claim.Count; i++) if (_claim[i] == id) _claim[i] = 0UL;
        }

        /// <summary>
        /// An unclaimed spot of this region that fits the radius, lies between minDist and maxDist (flat) from the slime and is clear
        /// of the other claims. The slime's earlier claim is released first. A random start keeps a herd from choosing the same spot.
        /// </summary>
        public bool TryTake(ulong id, (float x, float z) from, int region, float radius, float minDist, float maxDist, Random rng, out Spot spot, Func<Spot, bool>? accept = null)
        {
            spot = default;
            if (!_ready || _spots.Count == 0 || id == 0UL) return false;
            Release(id);
            int n = _spots.Count;
            int start = rng.Next(n);
            for (int k = 0; k < n; k++)
            {
                int i = (start + k) % n;
                var s = _spots[i];
                if (_claim[i] != 0UL || s.Region != region || s.MaxRadius < radius) continue;
                float dx = s.X - from.x, dz = s.Z - from.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < minDist * minDist || d2 > maxDist * maxDist) continue;
                if (accept != null && !accept(s)) continue;
                if (NearClaim(i, radius)) continue;
                _claim[i] = id;
                spot = s;
                return true;
            }
            return false;
        }

        /// <summary>The slime keeps its spot but is not counted as moving: used when it dozes on the spot.</summary>
        public int ClaimedBy(ulong id)
        {
            int c = 0;
            for (int i = 0; i < _claim.Count; i++) if (_claim[i] == id) c++;
            return c;
        }

        private bool NearClaim(int index, float radius)
        {
            var a = _spots[index];
            float need = ClaimClear + radius;
            for (int j = 0; j < _spots.Count; j++)
            {
                if (_claim[j] == 0UL || j == index) continue;
                var b = _spots[j];
                if (b.Region != a.Region) continue;
                float dx = a.X - b.X, dz = a.Z - b.Z;
                if (dx * dx + dz * dz < need * need) return true;
            }
            return false;
        }
    }
}
