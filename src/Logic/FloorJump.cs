using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public struct LandingSpot
    {
        public float X, Y, Z, Width;
        public bool Roof, InShip;
        public (float x, float z) Flat => (X, Z);
    }

    public enum JumpRefusal { None, SameFloor, TooFar, OutsideShip, Roof, Narrow, Slime, Player, Furniture, Arc }

    public sealed class JumpTally
    {
        private readonly int[] _counts = new int[Enum.GetValues(typeof(JumpRefusal)).Length];
        public JumpRefusal Top { get; private set; }
        public void Add(JumpRefusal reason)
        {
            if (++_counts[(int)reason] > _counts[(int)Top]) Top = reason;
        }

        public override string ToString()
        {
            var entries = new List<string>();
            for (int i = 1; i < _counts.Length; i++)
                if (_counts[i] > 0) entries.Add($"{(JumpRefusal)i} {_counts[i]}");
            return string.Join(", ", entries);
        }
    }

    public static class FloorJump
    {
        public const float MinRise = 2f;
        public const int MaxChecks = 32;
        public static bool OtherFloor(float fromY, float y) => Math.Abs(y - fromY) >= MinRise;
        public static float Reach(float radius) => 3f + 2f * radius;

        public static int FirstOtherFloorCorner(float fromY, IReadOnlyList<(float x, float y, float z)> corners)
        {
            for (int i = 0; i < corners.Count; i++)
                if (OtherFloor(fromY, corners[i].y)) return i;
            return -1;
        }

        public static int Pick(IReadOnlyList<LandingSpot> spots, (float x, float y, float z) from,
            (float x, float z) target, float radius, float reach,
            IReadOnlyList<(float x, float z, float r)> players, IReadOnlyList<(float x, float z, float r)> slimes,
            Func<LandingSpot, bool> bodyClear, Func<LandingSpot, bool> arcClear, JumpTally tally, bool stuck = false)
        {
            var order = new List<(float distance, int index)>();
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                if (!OtherFloor(from.y, s.Y)) tally.Add(JumpRefusal.SameFloor);
                else if (DistanceSquared((from.x, from.z), s.Flat) > reach * reach) tally.Add(JumpRefusal.TooFar);
                else if (!s.InShip) tally.Add(JumpRefusal.OutsideShip);
                else if (s.Roof) tally.Add(JumpRefusal.Roof);
                else if (s.Width < 2f * radius) tally.Add(JumpRefusal.Narrow);
                else if (!HopTargets.IsClear(s.Flat, radius + 0.3f, slimes)) tally.Add(JumpRefusal.Slime);
                else if (!HopTargets.IsClear(s.Flat, radius, players)) tally.Add(JumpRefusal.Player);
                else order.Add((DistanceSquared(s.Flat, target), i));
            }
            order.Sort((a, b) => a.distance.CompareTo(b.distance));
            int fallback = -1;
            for (int i = 0; i < order.Count && i < MaxChecks; i++)
            {
                int index = order[i].index;
                var s = spots[index];
                if (!bodyClear(s)) tally.Add(JumpRefusal.Furniture);
                else if (arcClear(s)) return index;
                else
                {
                    tally.Add(JumpRefusal.Arc);
                    // Remember the nearest clear floor for the last resort. Never relax a landing check.
                    if (stuck && fallback < 0) fallback = index;
                }
            }
            return fallback;
        }

        private static float DistanceSquared((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        // At one fifth of the trip from the high end, clear the rail by 1.3 m.
        public static float Peak(float fromY, float toY) =>
            Math.Min(8f, (0.2f * Math.Abs(toY - fromY) + 1.3f) / 0.64f);

        public static float Duration(float flat, float rise) =>
            Math.Clamp(0.8f + 0.06f * flat + 0.05f * Math.Abs(rise), LaunchPath.MinSeconds, LaunchPath.MaxSeconds);

        public static float ArcHeight(float t, float peak) => HopArc.Height(t, peak);
    }

    public sealed class FloorStall
    {
        private float _best = float.MaxValue;
        private float _since;
        public void Reset() => _best = float.MaxValue;

        public void Note(float distance, float now)
        {
            if (distance > _best - 0.5f) return;
            _best = distance;
            _since = now;
        }

        public bool Due(float now, float seconds) => _best != float.MaxValue && now - _since >= seconds;
    }
}
