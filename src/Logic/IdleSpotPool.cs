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
        private readonly List<int> _claimed = new List<int>(); // indexes that hold a claim: the clearance test reads only these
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
            _claimed.Clear();
            ClaimVersion++;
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
            for (int i = _claimed.Count - 1; i >= 0; i--)
            {
                int idx = _claimed[i];
                if (_claim[idx] != id) continue;
                _claim[idx] = 0UL;
                _claimed.RemoveAt(i);
                ClaimVersion++;
            }
        }

        /// <summary>Counted work, for the benchmark and the log.</summary>
        public int AcceptCalls { get; private set; }
        public int SpotsScanned { get; private set; }
        /// <summary>Rises each time a claim is given back. A slime told "Full" asks again only after this changed.</summary>
        public int ClaimVersion { get; private set; }

        /// <summary>
        /// An unclaimed spot of this region that fits the radius, lies between minDist and maxDist (flat) from the slime and is clear
        /// of the other claims. The cheap tests (claim, region, radius, distance, claim clearance) run first. The costly
        /// <paramref name="accept"/> test runs only on a spot that passed them, at most <paramref name="maxAccepts"/> times per call.
        /// The slime's earlier claim is released first. A random start keeps a herd from choosing the same spot.
        /// </summary>
        public TakeResult Take(ulong id, (float x, float z) from, int region, float radius, float minDist, float maxDist, Random rng,
            int maxAccepts, out Spot spot, Func<Spot, bool>? accept = null)
        {
            spot = default;
            if (!_ready || _spots.Count == 0 || id == 0UL) return TakeResult.Full;
            Release(id);
            int n = _spots.Count;
            int start = rng.Next(n);
            int accepts = 0;
            bool candidate = false;
            for (int k = 0; k < n; k++)
            {
                int i = (start + k) % n;
                SpotsScanned++;
                var s = _spots[i];
                if (_claim[i] != 0UL || s.Region != region || s.MaxRadius < radius) continue;
                float dx = s.X - from.x, dz = s.Z - from.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < minDist * minDist || d2 > maxDist * maxDist) continue;
                if (NearClaim(i, radius)) continue;
                candidate = true;
                if (accept != null)
                {
                    if (accepts >= maxAccepts) return TakeResult.OutOfTries;
                    accepts++;
                    AcceptCalls++;
                    if (!accept(s)) continue;
                }
                _claim[i] = id;
                _claimed.Add(i);
                spot = s;
                return TakeResult.Taken;
            }
            return candidate ? TakeResult.NoneAccepted : TakeResult.Full;
        }

        /// <summary>The old form: no cap on the costly test.</summary>
        public bool TryTake(ulong id, (float x, float z) from, int region, float radius, float minDist, float maxDist, Random rng, out Spot spot, Func<Spot, bool>? accept = null)
            => Take(id, from, region, radius, minDist, maxDist, rng, int.MaxValue, out spot, accept) == TakeResult.Taken;

        /// <summary>The slime keeps its spot but is not counted as moving: used when it dozes on the spot.</summary>
        public int ClaimedBy(ulong id)
        {
            int c = 0;
            for (int i = 0; i < _claimed.Count; i++) if (_claim[_claimed[i]] == id) c++;
            return c;
        }

        private bool NearClaim(int index, float radius)
        {
            var a = _spots[index];
            float need = ClaimClear + radius;
            for (int k = 0; k < _claimed.Count; k++)
            {
                int j = _claimed[k];
                if (j == index) continue;
                var b = _spots[j];
                if (b.Region != a.Region) continue;
                float dx = a.X - b.X, dz = a.Z - b.Z;
                if (dx * dx + dz * dz < need * need) return true;
            }
            return false;
        }
    }

    /// <summary>The result of one pool call. Full: no spot passed the cheap tests. NoneAccepted: the costly test refused each spot it saw. OutOfTries: the cap ended the call.</summary>
    public enum TakeResult { Taken, Full, NoneAccepted, OutOfTries }

    /// <summary>A fixed number of costly spot tests per frame, shared by every slime. Pure: the caller passes the frame number.</summary>
    public sealed class SpotTryBudget
    {
        public const int PerFrame = 8, PerCall = 4;
        private int _frame = -1, _left;
        public int Used { get; private set; }

        /// <summary>A slime with no budget rests 0.5 to 1 s, then tries again. From a 0..1 roll.</summary>
        public static float WaitSeconds(double roll01) => 0.5f + 0.5f * (float)Math.Max(0.0, Math.Min(1.0, roll01));

        /// <summary>The accept tests this call may run: the smaller of the call cap and what is left of the frame budget. 0 = wait.</summary>
        public int Grant(int frame)
        {
            if (frame != _frame) { _frame = frame; _left = PerFrame; }
            return Math.Min(PerCall, _left);
        }

        /// <summary>Takes back what the call used.</summary>
        public void Spend(int accepts) { _left = Math.Max(0, _left - accepts); Used += accepts; }
    }
}
