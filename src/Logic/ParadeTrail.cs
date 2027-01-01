using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The path the leader walked, as its landing points, oldest first. A follower aims at the point a set distance behind the head.
    /// The list grows to a fixed size and then drops old points, so a step allocates nothing.
    /// </summary>
    public sealed class ParadeTrail
    {
        private readonly List<(float x, float y, float z)> _pts = new List<(float x, float y, float z)>(32);
        public const float MinPointGap = 0.05f;
        public int Count => _pts.Count;

        public void Clear() => _pts.Clear();

        /// <summary>Adds the newest point (the head). A point on top of the last one is dropped.</summary>
        public void Add(float x, float y, float z)
        {
            if (_pts.Count > 0)
            {
                var l = _pts[_pts.Count - 1];
                if (Flat(l.x, l.z, x, z) < MinPointGap) { _pts[_pts.Count - 1] = (l.x, y, l.z); return; }
            }
            _pts.Add((x, y, z));
        }

        public (float x, float y, float z) Head => _pts[_pts.Count - 1];

        /// <summary>Length of the trail in metres.</summary>
        public float Length
        {
            get
            {
                float d = 0f;
                for (int i = 1; i < _pts.Count; i++) d += Flat(_pts[i - 1].x, _pts[i - 1].z, _pts[i].x, _pts[i].z);
                return d;
            }
        }

        /// <summary>
        /// The point <paramref name="distance"/> metres behind the head, along the trail. False when the trail is shorter
        /// (the point then is the oldest one). False too for an empty trail.
        /// </summary>
        public bool PointBehind(float distance, out (float x, float y, float z) point)
        {
            point = default;
            if (_pts.Count == 0) return false;
            point = _pts[_pts.Count - 1];
            float left = Math.Max(0f, distance);
            for (int i = _pts.Count - 1; i > 0; i--)
            {
                var a = _pts[i]; var b = _pts[i - 1];
                float seg = Flat(a.x, a.z, b.x, b.z);
                if (seg >= left)
                {
                    float t = seg < 1e-5f ? 0f : left / seg;
                    point = (a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
                    return true;
                }
                left -= seg;
                point = b;
            }
            return left <= 1e-4f;
        }

        /// <summary>Drops the points older than <paramref name="tailDistance"/> metres behind the head. Keeps at least two points.</summary>
        public void Trim(float tailDistance)
        {
            float d = 0f;
            for (int i = _pts.Count - 1; i > 0; i--)
            {
                d += Flat(_pts[i].x, _pts[i].z, _pts[i - 1].x, _pts[i - 1].z);
                if (d > tailDistance)
                {
                    if (i - 1 > 0) _pts.RemoveRange(0, i - 1);
                    return;
                }
            }
        }

        private static float Flat(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
