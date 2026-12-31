using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// One slime's planned route, kept between hops. The slime plans once per goal and then walks the stored corners. It plans again
    /// only when the goal moved, the map build changed, or the slime left the route by more than <see cref="OffRouteMetres"/>.
    /// Corners the slime has passed are dropped from the view it gets.
    /// </summary>
    public sealed class RouteFollow
    {
        public const float GoalMoveMetres = 0.5f, OffRouteMetres = 1.0f, MaxRise = 0.8f;

        private readonly List<(float x, float y, float z)> _corners = new List<(float, float, float)>();
        private int _build = int.MinValue, _kind = -1, _passed;
        private (float x, float y, float z) _goal;
        private bool _has;

        public bool Has => _has;
        public int Plans { get; private set; }

        public void Clear() { _has = false; _corners.Clear(); _passed = 0; }

        // A plan that found no route is not repeated for a while: an unreachable goal makes the search expand the whole map.
        public const float NoRouteSeconds = 1.5f;
        private int _failBuild = int.MinValue, _failKind = -1;
        private (float x, float y, float z) _failGoal;
        private float _failUntil;

        public void NoteNoRoute(int build, int kind, (float x, float y, float z) goal, float now)
        {
            _failBuild = build; _failKind = kind; _failGoal = goal; _failUntil = now + NoRouteSeconds;
            Clear();
        }

        public bool RecentlyFailed(int build, int kind, (float x, float y, float z) goal, float now)
        {
            if (now >= _failUntil || build != _failBuild || kind != _failKind) return false;
            float dx = goal.x - _failGoal.x, dz = goal.z - _failGoal.z;
            return dx * dx + dz * dz <= GoalMoveMetres * GoalMoveMetres;
        }

        /// <summary>Stores a fresh plan. <paramref name="kind"/> tells apart route-out, to-deck and so on.</summary>
        public void Set(int build, int kind, (float x, float y, float z) goal, IEnumerable<(float x, float y, float z)> corners)
        {
            _corners.Clear();
            _corners.AddRange(corners);
            _build = build; _kind = kind; _goal = goal; _passed = 0; _has = _corners.Count > 0;
            Plans++;
        }

        /// <summary>
        /// Fills <paramref name="view"/> with the corners still ahead of the slime. False when the stored plan does not fit
        /// (other goal, other build, or the slime is far off the route): the caller plans again.
        /// </summary>
        public bool TryFollow(int build, int kind, (float x, float y, float z) goal, (float x, float y, float z) pos, List<(float x, float y, float z)> view)
        {
            if (!_has || build != _build || kind != _kind) return false;
            float dx = goal.x - _goal.x, dz = goal.z - _goal.z, dy = goal.y - _goal.y;
            if (dx * dx + dz * dz > GoalMoveMetres * GoalMoveMetres || Math.Abs(dy) > MaxRise) return false;
            // The nearest segment from the corner the slime last passed. The route never goes back.
            int best = -1; float bestD = float.MaxValue;
            int from = Math.Max(0, _passed - 1);
            for (int i = from; i < _corners.Count; i++)
            {
                var a = _corners[i];
                var b = i + 1 < _corners.Count ? _corners[i + 1] : a;
                float d = SegmentDist(pos, a, b);
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0 || bestD > OffRouteMetres) return false;
            _passed = best;
            view.Clear();
            for (int i = best + 1; i < _corners.Count; i++) view.Add(_corners[i]);
            if (view.Count == 0) view.Add(_corners[_corners.Count - 1]);
            return true;
        }

        private static float SegmentDist((float x, float y, float z) p, (float x, float y, float z) a, (float x, float y, float z) b)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - a.x) * abx + (p.z - a.z) * abz) / len2));
            float qx = a.x + abx * t, qy = a.y + (b.y - a.y) * t, qz = a.z + abz * t;
            if (Math.Abs(p.y - qy) > MaxRise) return float.MaxValue;
            float dx = p.x - qx, dz = p.z - qz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
