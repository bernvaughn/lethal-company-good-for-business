using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum LadderRefusal { None, TooFar, TooHigh, NoLanding, Arc }

    public enum LadderFallback { OtherEntrance, Home }

    /// <summary>A climb on a route: the foot (where the walk stops) and the top (where it goes on). Link is true when the mesh joins them.</summary>
    public struct Climb
    {
        public (float x, float y, float z) Foot, Top;
        public bool Link;
        public float Rise => Top.y - Foot.y;
    }

    /// <summary>
    /// A slime whose route goes up or down a ladder, an off-mesh link or any step too big for a hop jumps between the two ends.
    /// Forgiving by design: from anywhere near the foot, to any floor near the top. No Unity types.
    /// </summary>
    public static class LadderJump
    {
        public const float ReachDefault = 12f, ReachMin = 2f, ReachMax = 30f;
        public const float MaxRiseDefault = 25f, MaxRiseMin = 2f, MaxRiseMax = 50f;
        public const float LandingRadius = 3f;
        public const float StepLimit = 1.5f;
        public const int MaxTries = 3;
        public const int StallRefusals = 5;
        public const float StallSpotMeters = 1.5f;
        /// <summary>A collider counts for the arc only when its two largest sides are both at least this (a railing or a ladder is thin).</summary>
        public const float BigLargest = 4f, BigMiddle = 1.5f;

        /// <summary>A climb is steep: the rise is at least this many times the flat distance (45 degrees). A long gentle slope is walked, not jumped.</summary>
        public const float MinSteepness = 1f;

        public static bool IsSteep((float x, float y, float z) foot, (float x, float y, float z) top, float stepLimit)
        {
            float rise = Math.Abs(top.y - foot.y);
            if (rise <= stepLimit) return false;
            float dx = top.x - foot.x, dz = top.z - foot.z;
            return rise >= MinSteepness * (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The first corner pair whose rise (up or down) is more than the step limit and steep enough to be a ladder, link or ledge.</summary>
        public static bool FindClimb(IReadOnlyList<(float x, float y, float z)> corners, float stepLimit, out Climb climb)
        {
            climb = default;
            for (int i = 0; i + 1 < corners.Count; i++)
            {
                if (!IsSteep(corners[i], corners[i + 1], stepLimit)) continue;
                climb = new Climb { Foot = corners[i], Top = corners[i + 1], Link = true };
                return true;
            }
            return false;
        }

        public const float ForcedMinMeters = 1f;

        private static float Flat((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// For a stalled slime: the farthest point along the route that lies within the reach (flat) of the slime.
        /// The last corner inside the reach, or the point on the next segment at the reach limit. False when it is closer than 1 m.
        /// </summary>
        public static bool ForcedTarget((float x, float y, float z) from, IReadOnlyList<(float x, float y, float z)> corners, float reach, out (float x, float y, float z) target)
        {
            target = default;
            bool found = false;
            var prev = from;
            foreach (var c in corners)
            {
                if (Flat(from, c) <= reach) { target = c; found = true; prev = c; continue; }
                float lo = 0f, hi = 1f;
                for (int i = 0; i < 20; i++)
                {
                    float m = (lo + hi) / 2f;
                    var p = (prev.x + (c.x - prev.x) * m, prev.y + (c.y - prev.y) * m, prev.z + (c.z - prev.z) * m);
                    if (Flat(from, p) <= reach) lo = m; else hi = m;
                }
                target = (prev.x + (c.x - prev.x) * lo, prev.y + (c.y - prev.y) * lo, prev.z + (c.z - prev.z) * lo);
                found = true;
                break;
            }
            return found && Flat(from, target) >= ForcedMinMeters;
        }

        /// <summary>Route points within the flat reach, farthest first, every 2 m along the route. The first is the ForcedTarget. None is nearer than ForcedMinMeters.</summary>
        public static List<(float x, float y, float z)> ForcedTargets((float x, float y, float z) from, IReadOnlyList<(float x, float y, float z)> corners, float reach)
        {
            var list = new List<(float x, float y, float z)>();
            if (!ForcedTarget(from, corners, reach, out var far)) return list;
            list.Add(far);
            var prev = from;
            var all = new List<(float x, float y, float z)>();
            foreach (var c in corners)
            {
                float len = (float)Math.Sqrt((c.x - prev.x) * (c.x - prev.x) + (c.z - prev.z) * (c.z - prev.z));
                int n = (int)(len / 2f);
                for (int k = 1; k <= n; k++)
                {
                    float m = k * 2f / len;
                    if (m >= 1f) break;
                    all.Add((prev.x + (c.x - prev.x) * m, prev.y + (c.y - prev.y) * m, prev.z + (c.z - prev.z) * m));
                }
                all.Add(c);
                prev = c;
            }
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var p = all[i];
                float f = Flat(from, p);
                if (f > reach || f < ForcedMinMeters) continue;
                if (Flat(p, far) < 1f) continue;
                list.Add(p);
            }
            return list;
        }

        public const float PeakStep = 2f;
        public const int PeakCount = 5;

        /// <summary>The base arc height, then four higher ones (+2 m each): the arc goes over an obstruction, not through it.</summary>
        public static float[] ArcPeaks(float fromY, float toY)
        {
            float b = FloorJump.Peak(fromY, toY);
            var peaks = new float[PeakCount];
            for (int i = 0; i < PeakCount; i++) peaks[i] = b + i * PeakStep;
            return peaks;
        }

        /// <summary>The index of the first peak whose arc samples are all clear, else -1.</summary>
        public static int FirstClearPeak((float x, float y, float z) from, (float x, float y, float z) to, IReadOnlyList<float> peaks, Func<(float x, float y, float z), bool> blockedAt)
        {
            for (int i = 0; i < peaks.Count; i++)
            {
                bool clear = true;
                foreach (var s in ArcSamples(from, to, peaks[i]))
                    if (blockedAt(s)) { clear = false; break; }
                if (clear) return i;
            }
            return -1;
        }

        public static string StallLine(string kind, HopRefusal last, int count, string at, string choice) =>
            string.Format(CultureInfo.InvariantCulture, "Slime stalled ({0}): {1} x {2} at {3}, {4}", kind, count, last, at, choice);

        public static LadderRefusal CanStart((float x, float y, float z) from, (float x, float y, float z) foot, (float x, float y, float z) top, float reach, float maxRise)
        {
            float dx = from.x - foot.x, dz = from.z - foot.z;
            if (Math.Sqrt(dx * dx + dz * dz) > reach) return LadderRefusal.TooFar;
            if (Math.Abs(top.y - foot.y) > maxRise) return LadderRefusal.TooHigh;
            return LadderRefusal.None;
        }

        /// <summary>The link end first, then 8 points on rings of 1.5 m and 3 m round it (all within the landing radius).</summary>
        public static List<(float x, float z)> LandingRing((float x, float y, float z) top, float radius)
        {
            var list = new List<(float x, float z)> { (top.x, top.z) };
            foreach (float ring in new[] { radius * 0.5f, radius })
                for (int k = 0; k < 8; k += ring < radius ? 2 : 1)
                {
                    double a = k * Math.PI / 4;
                    list.Add((top.x + (float)Math.Cos(a) * ring, top.z + (float)Math.Sin(a) * ring));
                }
            return list;
        }

        /// <summary>Points along the arc, as in the ship floor jump: a lerp plus the arc height. The game checks each.</summary>
        public static List<(float x, float y, float z)> ArcSamples((float x, float y, float z) from, (float x, float y, float z) to, float peak, int n = 12)
        {
            var list = new List<(float, float, float)>();
            for (int k = 1; k <= n; k++)
            {
                float t = k / (n + 1f);
                if (t < 0.1f || t > 0.9f) continue;
                float h = FloorJump.ArcHeight(t, peak);
                list.Add((from.x + (to.x - from.x) * t, from.y + (to.y - from.y) * t + h, from.z + (to.z - from.z) * t));
            }
            return list;
        }

        /// <summary>Only solid terrain or a building blocks the arc. Railings, the ladder, props, items, creatures, slimes and the ship never do.</summary>
        public static bool ArcBlocks(ColliderFacts f, float middleExtent) =>
            BuildingClearance.Counts(f) && f.LargestExtent >= BigLargest && middleExtent >= BigMiddle;

        public static LadderFallback FallbackChoice(bool hasOther, bool alreadySwapped, bool inFacility) =>
            hasOther && !alreadySwapped ? LadderFallback.OtherEntrance : LadderFallback.Home;

        public static string JumpLine(string kind, string from, string to, float rise, float dist) =>
            string.Format(CultureInfo.InvariantCulture, "Slime ladder jump ({0}): from {1} to {2}, rise {3:0.0} m, {4:0.0} m", kind, from, to, rise, dist);

        public static string RefusedLine(string kind, LadderRefusal reason, string other) =>
            string.Format(CultureInfo.InvariantCulture, "Slime ladder jump refused ({0}): {1}, trying {2}", kind, reason, other);
    }

    /// <summary>Counts NoFloor, FloorStep, PathBlocked or BodyBlocked (a too narrow opening) refusals in a row at one place. Any hop or another refusal resets.</summary>
    public sealed class StallWatch
    {
        private (float x, float z) _at;
        public int Count { get; private set; }
        public HopRefusal LastKind { get; private set; }

        public static bool Counts(HopRefusal why) =>
            why == HopRefusal.NoFloor || why == HopRefusal.FloorStep || why == HopRefusal.PathBlocked || why == HopRefusal.BodyBlocked;

        public void Note(HopRefusal why, (float x, float z) at)
        {
            if (!Counts(why)) { Count = 0; return; }
            LastKind = why;
            if (Count > 0)
            {
                float dx = at.x - _at.x, dz = at.z - _at.z;
                if (Math.Sqrt(dx * dx + dz * dz) > LadderJump.StallSpotMeters) Count = 0;
            }
            if (Count == 0) _at = at;
            Count++;
        }

        public void Reset() => Count = 0;
        public bool Due => Count >= LadderJump.StallRefusals;
    }

    /// <summary>Failed jump tries per climb (keyed by the top point, within 2 m). Gives up at 3.</summary>
    public sealed class LadderTries
    {
        private (float x, float y, float z) _top;
        public int Count { get; private set; }

        /// <summary>Counts a failure. True when the slime must give up this climb.</summary>
        public bool Fail((float x, float y, float z) top)
        {
            float dx = top.x - _top.x, dz = top.z - _top.z, dy = top.y - _top.y;
            if (Count == 0 || Math.Sqrt(dx * dx + dy * dy + dz * dz) > 2f) { _top = top; Count = 0; }
            Count++;
            return Count >= LadderJump.MaxTries;
        }

        public void Reset() => Count = 0;
    }
}
