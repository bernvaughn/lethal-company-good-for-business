using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum LadderRefusal { None, TooFar, TooHigh, NoLanding, Arc, CrossesFacility, Repeat }

    public enum LadderFallback { OtherEntrance, Home }

    /// <summary>A climb on a route: the foot (where the walk stops) and the top (where it goes on). Link is true when the mesh joins them.</summary>
    public struct Climb
    {
        public (float x, float y, float z) Foot, Top;
        public bool Link;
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

        /// <summary>A stall escape must move the slime at least ForcedMinMeters. A jump of 0 m is no escape.</summary>
        public static bool IsEscape((float x, float y, float z) from, (float x, float y, float z) landing)
        {
            float dx = landing.x - from.x, dy = landing.y - from.y, dz = landing.z - from.z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz) >= ForcedMinMeters;
        }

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

        /// <summary>
        /// Route corners with no nav mesh: the start, each probe-path corner at the probe's height there (the goal's height when the probe has none),
        /// then the goal as the last corner. With no probe path (corners null or empty) it is the straight line start to goal.
        /// </summary>
        public static List<(float x, float y, float z)> ProbeRouteCorners((float x, float y, float z) from, (float x, float y, float z) to,
            IReadOnlyList<(float x, float z)>? probeCorners, Func<(float x, float z), float?> heightAt)
        {
            var list = new List<(float x, float y, float z)> { from };
            if (probeCorners != null)
                foreach (var c in probeCorners) list.Add((c.x, heightAt(c) ?? to.y, c.z));
            list.Add(to);
            return list;
        }

        /// <summary>The wait after the same refused stall at one place: 15 s, doubled each repeat, at most 300 s.</summary>
        public static float BackoffSeconds(int repeats) => Math.Min(300f, 15f * (float)Math.Pow(2, Math.Max(0, Math.Min(repeats, 5))));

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
        public static int FirstClearPeak((float x, float y, float z) from, (float x, float y, float z) to, IReadOnlyList<float> peaks, Func<(float x, float y, float z), bool> blockedAt, int samples = 12)
        {
            for (int i = 0; i < peaks.Count; i++)
            {
                if (DriveDeadline.Expired) return -1;
                bool clear = true;
                foreach (var s in ArcSamples(from, to, peaks[i], samples))
                    if (DriveDeadline.Expired || blockedAt(s)) { clear = false; break; }
                if (clear) return i;
            }
            return -1;
        }

        /// <summary>The height of the first clear arc, else null. One search: the index is never used again.</summary>
        public static float? ClearPeak((float x, float y, float z) from, (float x, float y, float z) to, float[] peaks, Func<(float x, float y, float z), bool> blockedAt, int samples = 12)
        {
            int i = FirstClearPeak(from, to, peaks, blockedAt, samples);
            return i >= 0 && i < peaks.Length ? peaks[i] : (float?)null;
        }

        public static string StallLine(string kind, HopRefusal last, int count, string at, string choice) =>
            string.Format(CultureInfo.InvariantCulture, "Slime stalled ({0}): {1} x {2} at {3}, {4}", kind, count, last, at, choice);

        /// <summary>A "ladder jump" to a climb top farther than the reach plus the landing ring is no ladder jump. Flat distance.</summary>
        public static bool BeyondReach((float x, float y, float z) from, (float x, float y, float z) top, float reach) =>
            Flat(from, top) > reach + WideRadius;

        public static LadderRefusal CanStart((float x, float y, float z) from, (float x, float y, float z) foot, (float x, float y, float z) top, float reach, float maxRise)
        {
            float dx = from.x - foot.x, dz = from.z - foot.z;
            if (Math.Sqrt(dx * dx + dz * dz) > reach) return LadderRefusal.TooFar;
            if (Math.Abs(top.y - foot.y) > maxRise) return LadderRefusal.TooHigh;
            return LadderRefusal.None;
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

        public static LadderFallback FallbackChoice(bool hasOther, bool alreadySwapped) =>
            hasOther && !alreadySwapped ? LadderFallback.OtherEntrance : LadderFallback.Home;

        public static string JumpLine(string kind, string from, string to, float rise, float dist, string goal) =>
            string.Format(CultureInfo.InvariantCulture, "Slime ladder jump ({0}): from {1} to {2}, rise {3:0.0} m, {4:0.0} m, for {5}", kind, from, to, rise, dist, goal);

        public static string RepeatLine(string kind, string to, string goal) =>
            string.Format(CultureInfo.InvariantCulture, "Slime ladder jump repeat ({0}): to {1}, {2} jumps in {3:0} s, for {4}; the target is unreachable this landing", kind, to, LadderRepeat.Count, LadderRepeat.WindowSeconds, goal);

        public const float WideRadius = 5f, MinClimbRise = 1f, LaterCornerRise = 1f;
        public const int MaxCandidates = 120;

        /// <summary>The center first, then 8 points on each ring radius, all in the flat plane at the center height.</summary>
        public static List<(float x, float y, float z)> RingPoints((float x, float y, float z) center, params float[] radii)
        {
            var list = new List<(float x, float y, float z)> { center };
            foreach (float r in radii)
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4;
                    list.Add((center.x + (float)Math.Cos(a) * r, center.y, center.z + (float)Math.Sin(a) * r));
                }
            return list;
        }

        /// <summary>
        /// Where to try to land: the climb end and rings of 1.5, 3 and 5 m round it, then each later route corner
        /// that is at least 1 m above the start, with the same rings. Capped at 120 points.
        /// </summary>
        public static List<(float x, float y, float z)> LandingCandidates((float x, float y, float z) start, (float x, float y, float z) climbEnd, IReadOnlyList<(float x, float y, float z)> corners)
        {
            var radii = new[] { 1.5f, LandingRadius, WideRadius };
            var list = RingPoints(climbEnd, radii);
            bool past = false;
            foreach (var c in corners)
            {
                if (!past) { if (Flat(c, climbEnd) < 0.5f && Math.Abs(c.y - climbEnd.y) < 0.5f) past = true; continue; }
                if (c.y < start.y + LaterCornerRise) continue;
                list.AddRange(RingPoints(c, radii));
                if (list.Count >= MaxCandidates) break;
            }
            if (list.Count > MaxCandidates) list.RemoveRange(MaxCandidates, list.Count - MaxCandidates);
            return list;
        }

        /// <summary>A jump at a climb must gain at least 1 m. A drop or a sideways hop is no climb.</summary>
        public static bool GainsClimb(float rise, bool atClimb) => !atClimb || rise >= MinClimbRise;

        public struct LandingPick
        {
            public bool Found;
            public (float x, float y, float z) Point;
            public int Tried;
            public float NearestFloor;
            public bool SawFloor;
            public bool ArcRefused;
            /// <summary>The height of the clear arc found for Point.</summary>
            public float Peak;
            /// <summary>The first points tried (at most MaxLoggedPoints), for the refusal line.</summary>
            public List<(float x, float y, float z)> TriedPoints;
        }

        public const int MaxLoggedPoints = 6;

        /// <summary>
        /// The first candidate that has floor (floorAt gives its floor point), gains the climb and has a clear arc.
        /// Counts the points tried and how near the nearest floor was to the climb end.
        /// </summary>
        public static LandingPick PickLanding((float x, float y, float z) start, (float x, float y, float z) climbEnd, IReadOnlyList<(float x, float y, float z)> candidates, bool atClimb,
            Func<(float x, float y, float z), (float x, float y, float z)?> floorAt, Func<(float x, float y, float z), float?> arcPeak)
        {
            var pick = new LandingPick { NearestFloor = float.MaxValue, TriedPoints = new List<(float x, float y, float z)>() };
            foreach (var c in candidates)
            {
                if (DriveDeadline.Expired) break;
                pick.Tried++;
                if (pick.TriedPoints.Count < MaxLoggedPoints) pick.TriedPoints.Add(c);
                var f = floorAt(c);
                if (!f.HasValue) continue;
                var land = f.Value;
                pick.SawFloor = true;
                float d = Flat(land, climbEnd);
                if (d < pick.NearestFloor) pick.NearestFloor = d;
                if (!GainsClimb(land.y - start.y, atClimb)) continue;
                var peak = arcPeak(land);
                if (!peak.HasValue) { pick.ArcRefused = true; continue; }
                pick.Peak = peak.Value;
                pick.Found = true;
                pick.Point = land;
                return pick;
            }
            return pick;
        }

        private static string P((float x, float y, float z) v) => string.Format(CultureInfo.InvariantCulture, "({0:0.0}, {1:0.0}, {2:0.0})", v.x, v.y, v.z);

        public static string RefusedLine(string kind, LadderRefusal reason, string other) =>
            string.Format(CultureInfo.InvariantCulture, "Slime ladder jump refused ({0}): {1}, trying {2}", kind, reason, other);

        public static string RefusedLine(string kind, LadderRefusal reason, (float x, float y, float z) start, (float x, float y, float z) climbEnd, int tried, float nearestFloor, string other,
            IReadOnlyList<(float x, float y, float z)>? points = null) =>
            string.Format(CultureInfo.InvariantCulture, "Slime ladder jump refused ({0}): {1}, start {2}, climb end {3}, rise {4:0.0} m, {5} points tried{8}, nearest floor {6}, trying {7}",
                kind, reason, P(start), P(climbEnd), climbEnd.y - start.y, tried, nearestFloor >= float.MaxValue ? "n/a" : nearestFloor.ToString("0.0", CultureInfo.InvariantCulture) + " m", other,
                points == null || points.Count == 0 ? "" : " (" + string.Join(", ", System.Linq.Enumerable.Select(points, P)) + ")");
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

    /// <summary>
    /// The same ladder jump (a target within 1 m) made three times in two minutes is a loop: the target is capped for the rest of the landing.
    /// </summary>
    public sealed class LadderRepeat
    {
        public const int Count = 3;
        public const float WindowSeconds = 120f, Meters = 1f;

        private readonly List<((float x, float y, float z) top, float time)> _jumps = new List<((float x, float y, float z) top, float time)>();
        private readonly List<(float x, float y, float z)> _capped = new List<(float x, float y, float z)>();
        private int _landing = int.MinValue;

        private static bool Near((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
            return dx * dx + dy * dy + dz * dz <= Meters * Meters;
        }

        private void Sync(int landing)
        {
            if (landing == _landing) return;
            _landing = landing;
            _jumps.Clear();
            _capped.Clear();
        }

        public void Note((float x, float y, float z) top, float now, int landing)
        {
            Sync(landing);
            _jumps.RemoveAll(j => now - j.time > WindowSeconds);
            _jumps.Add((top, now));
        }

        /// <summary>True when this jump must not be made. The target stays capped until the landing changes.</summary>
        public bool Blocked((float x, float y, float z) top, float now, int landing)
        {
            Sync(landing);
            foreach (var c in _capped) if (Near(c, top)) return true;
            int n = 0;
            foreach (var j in _jumps) if (now - j.time <= WindowSeconds && Near(j.top, top)) n++;
            if (n < Count) return false;
            _capped.Add(top);
            return true;
        }
    }
}
