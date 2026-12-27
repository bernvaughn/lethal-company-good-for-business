using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public struct LandingSpot
    {
        public float X, Y, Z, Width;
        public bool Roof, InShip, UnderDeck, Open;
        public (float x, float z) Flat => (X, Z);
    }

    public enum JumpRefusal { None, SameFloor, TooFar, OutsideShip, Roof, Narrow, Slime, Player, Furniture, Arc, UnderDeck }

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
        /// <summary>Reach that does not depend on the slime: the upper floor edge to the open lower floor, and back.</summary>
        public const float MinReach = 8f;
        public const int LastResortAfterTries = 3;
        public const float LastResortCooldownSeconds = 60f;
        public const float LastResortDefaultSeconds = 30f;
        public const int LastResortCandidates = 6;
        /// <summary>One idle goal in six is on another floor.</summary>
        public const double OtherFloorShare = 1.0 / 6.0;
        public static bool WantsOtherFloor(double roll) => roll < OtherFloorShare;
        public const float LevelBin = 0.3f;
        public const int LevelMinNodes = 12;
        public static float Reach(float radius) => MinReach + 2f * radius;

        /// <summary>The floor level on the far side of fromY that lies nearest targetY. Stair rows hold too few nodes to count as a level.</summary>
        public static bool FloorLevel(IReadOnlyList<float> ys, float fromY, float targetY, out float level)
        {
            level = 0f;
            var bins = new Dictionary<int, (int count, float sum)>();
            foreach (float y in ys)
            {
                int b = (int)Math.Round(y / LevelBin);
                bins.TryGetValue(b, out var e);
                bins[b] = (e.count + 1, e.sum + y);
            }
            bool found = false;
            float best = float.MaxValue;
            foreach (var e in bins.Values)
            {
                if (e.count < LevelMinNodes) continue;
                float y = e.sum / e.count;
                if (!OtherFloor(fromY, y) || (y > fromY) != (targetY > fromY)) continue;
                float d = Math.Abs(y - targetY);
                if (d >= best) continue;
                best = d;
                level = y;
                found = true;
            }
            return found;
        }

        /// <summary>For each cell, true when another node lies at least MinRise above it in the same or a next cell.</summary>
        public static bool[] UnderDeckFlags(IReadOnlyList<(int ix, int iz, float y)> nodes)
        {
            var top = new Dictionary<(int, int), float>();
            foreach (var n in nodes)
                if (!top.TryGetValue((n.ix, n.iz), out var t) || n.y > t) top[(n.ix, n.iz)] = n.y;
            var flags = new bool[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                for (int dx = -1; dx <= 1 && !flags[i]; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (top.TryGetValue((n.ix + dx, n.iz + dz), out var t) && t - n.y >= MinRise) { flags[i] = true; break; }
            }
            return flags;
        }

        /// <summary>
        /// One of the first few clear open-floor spots on the other floor, nearest the anchor first, picked at random.
        /// Never a side room, a doorway, a spot under a slime or a player, or a blocked spot. -1 when none is clear.
        /// </summary>
        public static int LastResort(IReadOnlyList<LandingSpot> spots, (float x, float y, float z) from, (float x, float z) anchor,
            float radius, IReadOnlyList<(float x, float z, float r)> slimes, IReadOnlyList<(float x, float z, float r)> players,
            Func<LandingSpot, bool> bodyClear, Random rng)
        {
            var order = new List<(float d, int i)>();
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                if (!OtherFloor(from.y, s.Y) || s.UnderDeck || s.Roof || !s.InShip || !s.Open) continue;
                if (s.Width < 2f * radius + 0.4f) continue;
                if (!HopTargets.IsClear(s.Flat, radius + 0.3f, slimes) || !HopTargets.IsClear(s.Flat, radius, players)) continue;
                order.Add((DistanceSquared(s.Flat, anchor), i));
            }
            if (order.Count == 0) return -1;
            order.Sort((a, b) => a.d.CompareTo(b.d));
            var clear = new List<int>();
            for (int k = 0; k < order.Count && k < MaxChecks && clear.Count < LastResortCandidates; k++)
                if (bodyClear(spots[order[k].i])) clear.Add(order[k].i);
            return clear.Count == 0 ? -1 : clear[rng.Next(clear.Count)];
        }

        public static int FirstOtherFloorCorner(float fromY, IReadOnlyList<(float x, float y, float z)> corners)
        {
            for (int i = 0; i < corners.Count; i++)
                if (OtherFloor(fromY, corners[i].y)) return i;
            return -1;
        }

        public static int Pick(IReadOnlyList<LandingSpot> spots, (float x, float y, float z) from,
            (float x, float z) target, float radius, float reach,
            IReadOnlyList<(float x, float z, float r)> players, IReadOnlyList<(float x, float z, float r)> slimes,
            Func<LandingSpot, bool> bodyClear, Func<LandingSpot, bool> arcClear, JumpTally tally, bool stuck = false, float squeezeFactor = 1f)
        {
            var order = new List<(float distance, int index)>();
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                if (!OtherFloor(from.y, s.Y)) tally.Add(JumpRefusal.SameFloor);
                else if (DistanceSquared((from.x, from.z), s.Flat) > reach * reach) tally.Add(JumpRefusal.TooFar);
                else if (!s.InShip) tally.Add(JumpRefusal.OutsideShip);
                else if (s.Roof) tally.Add(JumpRefusal.Roof);
                else if (s.UnderDeck) tally.Add(JumpRefusal.UnderDeck);
                else if (s.Width < Squeeze.MinSpotWidth(radius, squeezeFactor)) tally.Add(JumpRefusal.Narrow);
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

    public enum FloorChangeReason { Wander, Leaving, Home, Job }

    /// <summary>
    /// Decides when a slime may make the last-resort floor jump. It needs a real reason, enough counted refusals, enough time
    /// spent trying, and no floor change in the last minute. A refusal caused by another slime or a player does not count.
    /// </summary>
    public sealed class LastResortGate
    {
        private (float x, float z) _target;
        private bool _has;
        private float _first;
        private float _lastChange = float.NegativeInfinity;
        public int Count { get; private set; }

        public void Reset() { Count = 0; _has = false; }

        public void NoteFloorChange(float now) { _lastChange = now; Reset(); }

        /// <summary>Notes one refused try. A new target restarts the count and the clock.</summary>
        public void Fail((float x, float z) target, float now, JumpRefusal top)
        {
            if (!_has || Math.Abs(target.x - _target.x) > 1.5f || Math.Abs(target.z - _target.z) > 1.5f)
            {
                Count = 0;
                _first = now;
            }
            _target = target;
            _has = true;
            if (top == JumpRefusal.Slime || top == JumpRefusal.Player) return;
            Count++;
        }

        public float Seconds(float now) => _has ? now - _first : 0f;

        public bool Due(float now, FloorChangeReason reason, bool headingOutAtDoor, float afterSeconds) =>
            reason != FloorChangeReason.Wander && !headingOutAtDoor && _has
            && Count >= FloorJump.LastResortAfterTries
            && now - _first >= afterSeconds
            && now - _lastChange >= FloorJump.LastResortCooldownSeconds;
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
