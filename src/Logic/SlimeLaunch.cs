using System;
using System.Collections.Generic;
using System.Globalization;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>What a grown slime that fits the door does on landing.</summary>
    public enum DoorPlan { StayAboard, PopOut, PopOutNearShip }

    /// <summary>What a too-big slime does after it lands: stay near the ship, or roam where it landed.</summary>
    public enum TooBigPlan { NearShip, Roam }

    /// <summary>The kind tables for launching slimes from the ship.</summary>
    public static class LaunchRules
    {
        /// <summary>Door-size slimes. On the Company moon the on-ship kinds are flung off too, so they wander there.</summary>
        public static DoorPlan DoorSizePlan(SlimeType kind, bool onCompanyMoon)
        {
            switch (kind)
            {
                case SlimeType.Lantern:
                case SlimeType.Scout:
                case SlimeType.Porter:
                case SlimeType.Scavenger:
                case SlimeType.Forager:
                case SlimeType.BeeLover:
                case SlimeType.Rescue:
                    return DoorPlan.PopOut;
                case SlimeType.Distraction:
                    return DoorPlan.PopOutNearShip;
                default:
                    return onCompanyMoon ? DoorPlan.PopOut : DoorPlan.StayAboard;
            }
        }

        /// <summary>Too-big slimes whose job is at the ship stay close to it. The rest roam where they landed.</summary>
        public static TooBigPlan TooBigPlanFor(SlimeType kind)
        {
            switch (kind)
            {
                case SlimeType.Distraction:
                case SlimeType.Lantern:
                case SlimeType.Porter:
                case SlimeType.Scavenger:
                case SlimeType.Forager:
                case SlimeType.Cooking:
                case SlimeType.Scout:
                    return TooBigPlan.NearShip;
                default:
                    return TooBigPlan.Roam;
            }
        }
    }

    /// <summary>Picks where a launched slime lands.</summary>
    public static class LaunchSpots
    {
        public const float ApartExtra = 1.0f;

        /// <summary>
        /// Picks a ground point in the ring [minR, maxR] around the centre that is clear of other slimes.
        /// Returns false when none fits (no ground, or all points crowded or out of the ring). The caller then uses the fallback.
        /// </summary>
        public static bool Pick((float x, float z) center, float minR, float maxR, IReadOnlyList<(float x, float z)> candidates,
            IReadOnlyList<(float x, float z, float r)> others, float myRadius, Random rng, out (float x, float z) spot)
            => Pick(p => Dist(p, center), minR, maxR, candidates, others, myRadius, rng, out spot);

        /// <summary>Same, with a custom distance (for example the distance from the ship's hull).</summary>
        public static bool Pick(Func<(float x, float z), float> distance, float minR, float maxR, IReadOnlyList<(float x, float z)> candidates,
            IReadOnlyList<(float x, float z, float r)> others, float myRadius, Random rng, out (float x, float z) spot, (float x, float z)? aim = null)
        {
            spot = default;
            if (candidates == null || candidates.Count == 0 || maxR < minR) return false;
            var fit = new List<(float x, float z)>();
            foreach (var c in candidates)
            {
                float d = distance(c);
                if (d < minR || d > maxR) continue;
                bool clear = true;
                if (others != null)
                    foreach (var o in others)
                        if (Dist(c, (o.x, o.z)) < o.r + myRadius + ApartExtra) { clear = false; break; }
                if (clear) fit.Add(c);
            }
            if (fit.Count == 0) return false;
            if (aim.HasValue)
            {
                // A slime with a place to be (the Casino Slime and the casino entrance) takes the free spot nearest to it.
                spot = fit[0];
                float best = Dist(spot, aim.Value);
                foreach (var c in fit) { float d = Dist(c, aim.Value); if (d < best) { best = d; spot = c; } }
                return true;
            }
            spot = fit[rng.Next(fit.Count)];
            return true;
        }

        /// <summary>The candidates outside every circle. When none is outside, all of them (another spot is not free).</summary>
        public static List<(float x, float z)> AvoidCircles(IReadOnlyList<(float x, float z)> candidates, IReadOnlyList<((float x, float z) c, float r)> circles)
        {
            var all = new List<(float x, float z)>(candidates);
            if (circles == null || circles.Count == 0) return all;
            var outside = all.FindAll(p => { foreach (var c in circles) if (Dist(p, c.c) < c.r) return false; return true; });
            return outside.Count > 0 ? outside : all;
        }

        /// <summary>Points on rings around a centre, for sampling the nav mesh. The count is angles x radii.</summary>
        public static List<(float x, float z)> RingPoints((float x, float z) center, float minR, float maxR, int angles, int radii)
        {
            var list = new List<(float x, float z)>();
            if (angles < 1 || radii < 1 || maxR < minR) return list;
            for (int ri = 0; ri < radii; ri++)
            {
                float r = radii == 1 ? maxR : minR + (maxR - minR) * ri / (radii - 1);
                for (int ai = 0; ai < angles; ai++)
                {
                    double a = Math.PI * 2.0 * (ai + 0.5 * (ri % 2)) / angles;
                    list.Add((center.x + (float)(Math.Cos(a) * r), center.z + (float)(Math.Sin(a) * r)));
                }
            }
            return list;
        }

        /// <summary>True when a point is ground: the first solid under it is not part of the ship, and it is at least minD from the hull.</summary>
        public static bool IsGround(bool hitIsShip, float hullDistance, float minD) => !hitIsShip && hullDistance >= minD;

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>When the too-big launch fires: late in the descent, so the arc is seen and ends on the ground at about touchdown.</summary>
    public static class TooBigLaunchTiming
    {
        public const float DefaultDescentSeconds = 18f;
        public const float MinDescentSeconds = 3f;
        public const float MaxDescentSeconds = 60f;

        /// <summary>The measured descent when it is believable, else the default (first landing of a session).</summary>
        public static float ExpectedDescent(float lastMeasured) =>
            lastMeasured >= MinDescentSeconds && lastMeasured <= MaxDescentSeconds ? lastMeasured : DefaultDescentSeconds;
    }

    /// <summary>The rest ring for a too-big slime that stays near the ship.</summary>
    public static class NearShipRing
    {
        /// <summary>The hull distance of the slime's centre, so that its edge is at minEdge..maxEdge.</summary>
        public static (float min, float max) Band(float minEdge, float maxEdge, float radius) =>
            (minEdge + radius, Math.Max(maxEdge, minEdge + 1f) + radius);
    }

    /// <summary>A clear lane straight out from the door and ramp. No too-big slime rests in it.</summary>
    public static class DoorLane
    {
        public const float HalfWidth = 3f;

        /// <summary>
        /// True when a slime of this radius at <paramref name="p"/> overlaps the lane. All values are in ship-local XZ.
        /// <paramref name="dir"/> is a unit vector from the hull centre to the ramp foot.
        /// </summary>
        public static bool Blocks((float x, float z) p, (float x, float z) foot, (float x, float z) dir, float radius)
        {
            float dx = p.x - foot.x, dz = p.z - foot.z;
            float along = dx * dir.x + dz * dir.z;
            float across = dx * dir.z - dz * dir.x;
            return along > -radius && Math.Abs(across) < HalfWidth + radius;
        }
    }

    /// <summary>The arc of a slime thrown from the ship. Pure maths, so every peer draws the same flight.</summary>
    public static class LaunchPath
    {
        public const float MinSeconds = 0.8f;
        public const float MaxSeconds = 3f;
        public const float PeakMax = 14f;

        public static float Duration(float distance)
        {
            if (float.IsNaN(distance) || distance < 0f) distance = 0f;
            return Math.Max(MinSeconds, Math.Min(MaxSeconds, 0.7f + distance * 0.04f));
        }

        /// <summary>Extra height at mid-flight. It grows with the distance up to a cap.</summary>
        public static float Peak(float distance)
        {
            if (float.IsNaN(distance) || distance < 0f) distance = 0f;
            return Math.Min(PeakMax, 2f + distance * 0.2f);
        }

        // Position adds the peak to the mean height of the endpoints at mid-flight.
        public static float PeakClearing(float distance, float fromY, float toY, float topY) =>
            Math.Min(20f, Math.Max(Peak(distance), topY + 1f - (fromY + toY) * 0.5f));

        public static (float x, float y, float z) Position((float x, float y, float z) from, (float x, float y, float z) to, float t, float duration, float peak)
        {
            float f = duration <= 0f ? 1f : Math.Max(0f, Math.Min(1f, t / duration));
            float lift = 4f * peak * f * (1f - f);
            return (from.x + (to.x - from.x) * f, from.y + (to.y - from.y) * f + lift, from.z + (to.z - from.z) * f);
        }
    }

    /// <summary>
    /// The door flight of a door-size slime in three legs: a low hop to the inside door point, a flat glide through the doorway
    /// to the outside door point, then the arc to the landing spot. Pure maths, so every peer draws the same flight.
    /// </summary>
    public static class DoorRoute
    {
        public const float HopPeak = 0.6f;
        public const float GlideSeconds = 0.25f;
        public const float HopMinSeconds = 0.25f;
        public const float HopMaxSeconds = 0.8f;

        public static float HopSeconds(float distance)
        {
            if (float.IsNaN(distance) || distance < 0f) distance = 0f;
            return Math.Max(HopMinSeconds, Math.Min(HopMaxSeconds, HopMinSeconds + distance * 0.1f));
        }

        public static float Dist((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Leg times. The third leg is the given arc time.</summary>
        public static float[] Durations((float x, float y, float z) from, (float x, float y, float z) inside, float arcSeconds) =>
            new[] { HopSeconds(Dist(from, inside)), GlideSeconds, arcSeconds };

        public static float[] Peaks(float arcPeak) => new[] { HopPeak, 0f, arcPeak };

        public static float Total(float[] durations)
        {
            float sum = 0f;
            foreach (var d in durations) sum += Math.Max(0f, d);
            return sum;
        }

        /// <summary>The position at time t on points[0] to points[3] (four points, three legs). t is clamped to the whole flight.</summary>
        public static (float x, float y, float z) Position((float x, float y, float z)[] points, float[] durations, float[] peaks, float t)
        {
            if (float.IsNaN(t) || t < 0f) t = 0f;
            for (int i = 0; i < durations.Length; i++)
            {
                float d = Math.Max(0f, durations[i]);
                if (t < d || i == durations.Length - 1)
                    return LaunchPath.Position(points[i], points[i + 1], t, d, peaks[i]);
                t -= d;
            }
            return points[points.Length - 1];
        }
    }

    /// <summary>The gap between door launches at landing: the setting, shrunk so the whole launch fits in the cap.</summary>
    public static class LaunchStagger
    {
        public const float MaxTotalSeconds = 4f;
        public const float Default = 0.15f;
        public const float Min = 0f;
        public const float Max = 2f;

        public static float Clamp(float setting) =>
            float.IsNaN(setting) ? Default : Math.Max(Min, Math.Min(Max, setting));

        /// <summary>Seconds between two launches.</summary>
        public static float Gap(int count, float setting)
        {
            float s = Clamp(setting);
            if (count <= 1 || s <= 0f) return 0f;
            return Math.Min(s, MaxTotalSeconds / (count - 1));
        }

        /// <summary>Start delays in input order. The nearest slime to the door goes first; ties keep the input order.</summary>
        public static float[] Plan(IReadOnlyList<float> doorDistances, float setting, float startOffset)
        {
            int n = doorDistances.Count;
            var delays = new float[n];
            if (n == 0) return delays;
            var order = new int[n];
            var key = new float[n];
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
                float d = doorDistances[i];
                key[i] = float.IsNaN(d) || d < 0f ? 0f : d;
            }
            Array.Sort(order, (a, b) => key[a] != key[b] ? key[a].CompareTo(key[b]) : a.CompareTo(b));
            float gap = Gap(n, setting);
            float offset = Math.Max(0f, startOffset);
            for (int rank = 0; rank < n; rank++) delays[order[rank]] = offset + rank * gap;
            return delays;
        }
    }

    /// <summary>
    /// Lets door shots start one after another. Each take pushes the next start back by <see cref="LaunchStagger.Gap"/>, so a crowd
    /// of too-big slimes leaves in a stream and the whole stream takes at most <see cref="LaunchStagger.MaxTotalSeconds"/>.
    /// </summary>
    public sealed class DoorShotGate
    {
        private float _nextAt = float.NegativeInfinity;
        private int _batch;

        /// <summary>
        /// True when a shot may start now. <paramref name="waiting"/> counts the slimes that still need the shot. The gap comes from the
        /// biggest crowd seen in this run of shots, so the whole crowd still leaves inside <see cref="LaunchStagger.MaxTotalSeconds"/>.
        /// </summary>
        public bool TryTake(float now, int waiting, float setting)
        {
            if (now < _nextAt) return false;
            if (now > _nextAt + 1f) _batch = 0;
            _batch = Math.Max(_batch, waiting);
            _nextAt = now + LaunchStagger.Gap(_batch, setting);
            return true;
        }
    }

    /// <summary>Limits the launch pops: at most <see cref="MaxSounds"/> in any <see cref="WindowSeconds"/> window.</summary>
    public static class LaunchSoundGate
    {
        public const int MaxSounds = 3;
        public const float WindowSeconds = 0.3f;

        /// <summary>True when a sound may play now. Records it in the list. A refused sound is not recorded.</summary>
        public static bool Allow(List<float> recentStartTimes, float now)
        {
            recentStartTimes.RemoveAll(t => now - t >= WindowSeconds || t > now);
            if (recentStartTimes.Count >= MaxSounds) return false;
            recentStartTimes.Add(now);
            return true;
        }
    }

    /// <summary>The fixed time of day when every slime outside heads back to the ship.</summary>
    public static class HeadHome
    {
        public const string DefaultTime = "9:00 PM";
        public const int DefaultMinutes = 21 * 60;
        /// <summary>The HUD clock starts at 6:00 AM.</summary>
        public const int DayStartMinutes = 360;

        /// <summary>Reads "9:00 PM", "21:00" or "9 PM" into minutes after midnight. Returns -1 when the text is bad.</summary>
        public static int ParseClock(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return -1;
            var s = text.Trim().ToUpperInvariant();
            bool pm = false, am = false;
            if (s.EndsWith("PM")) { pm = true; s = s.Substring(0, s.Length - 2).Trim(); }
            else if (s.EndsWith("AM")) { am = true; s = s.Substring(0, s.Length - 2).Trim(); }
            var parts = s.Split(':');
            if (parts.Length < 1 || parts.Length > 2) return -1;
            if (!int.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int h)) return -1;
            int m = 0;
            if (parts.Length == 2 && !int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out m)) return -1;
            if (m < 0 || m > 59) return -1;
            if (pm || am)
            {
                if (h < 1 || h > 12) return -1;
                h %= 12;
                if (pm) h += 12;
            }
            else if (h < 0 || h > 23) return -1;
            return h * 60 + m;
        }

        /// <summary>The game's normalized day time for a clock time. 6:00 AM is 0.</summary>
        public static float Normalized(int minutes, float numberOfHours)
        {
            float hours = numberOfHours <= 0f ? 18f : numberOfHours;
            return (minutes - DayStartMinutes) / (60f * hours);
        }

        public static bool Due(float normalizedTime, float headHomeNormalized, bool timeRunning) =>
            timeRunning && normalizedTime >= headHomeNormalized;
    }

    /// <summary>Logs the launch once per slime per landing.</summary>
    public static class LaunchLog
    {
        public static bool ShouldLog(int lastLoggedLanding, int landingId) => landingId > 0 && landingId != lastLoggedLanding;
    }

    /// <summary>The ship's footprint in ship-local XZ: a rectangle. Distances are measured from its edge.</summary>
    public static class ShipHull
    {
        /// <summary>0 inside the box, else the flat distance to its nearest edge or corner.</summary>
        public static float Distance((float x, float z) p, (float x, float z) min, (float x, float z) max)
        {
            float dx = Math.Max(Math.Max(min.x - p.x, 0f), p.x - max.x);
            float dz = Math.Max(Math.Max(min.z - p.z, 0f), p.z - max.z);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The point on the ray from the box centre at this angle whose hull distance is d (found by bisection).</summary>
        public static (float x, float z) PointAt((float x, float z) min, (float x, float z) max, double angle, float d)
        {
            float cx = (min.x + max.x) * 0.5f, cz = (min.z + max.z) * 0.5f;
            float reach = Math.Max(max.x - min.x, max.z - min.z) + d + 2f;
            float dx = (float)Math.Cos(angle), dz = (float)Math.Sin(angle);
            float lo = 0f, hi = reach;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Distance((cx + dx * mid, cz + dz * mid), min, max) < d) lo = mid; else hi = mid;
            }
            return (cx + dx * hi, cz + dz * hi);
        }

        /// <summary>
        /// Points around the box at hull distance between minD and maxD. Each ring has one distance; each angle is a ray from
        /// the box centre, and the point on it is found by bisection so its hull distance is that of the ring.
        /// </summary>
        public static List<(float x, float z)> RingPoints((float x, float z) min, (float x, float z) max, float minD, float maxD, int angles, int rings)
        {
            var list = new List<(float x, float z)>();
            if (angles < 1 || rings < 1 || maxD < minD) return list;
            for (int ri = 0; ri < rings; ri++)
            {
                float d = rings == 1 ? (minD + maxD) * 0.5f : minD + (maxD - minD) * ri / (rings - 1);
                for (int ai = 0; ai < angles; ai++)
                    list.Add(PointAt(min, max, Math.PI * 2.0 * (ai + 0.5 * (ri % 2)) / angles, d));
            }
            return list;
        }
    }

    /// <summary>What the door-size launch asks of the rule.</summary>
    public struct DoorLaunchInput
    {
        public bool Enabled, Landed, DoorsClosed, InShipPhase, Leaving, Recall;
        public int LandingKey, DoneKey;
        public bool Aboard, Hopping, OnShipParent, Captured, Away, InFacility, PorterActive, ScavActive;
        public DoorPlan Plan;
    }

    public enum DoorLaunchStep { Wait, Launch, Skip }

    /// <summary>The door-size launch rule. It keys on the landing and the door state, not on a door-opening edge.</summary>
    public static class DoorLaunch
    {
        /// <summary>-1 when the slime joined after the descent (no landing was seen), else the landing id.</summary>
        public static int LandingKey(int landingId) => landingId == 0 ? -1 : landingId;

        public static DoorLaunchStep Decide(DoorLaunchInput i, out string? reason)
        {
            reason = null;
            if (!i.Enabled || !i.Landed || i.DoorsClosed || i.InShipPhase || i.Leaving || i.LandingKey == i.DoneKey) return DoorLaunchStep.Wait;
            if (i.Hopping || !i.OnShipParent) return DoorLaunchStep.Wait;
            if (i.Plan == DoorPlan.StayAboard) reason = "kind stays aboard";
            else if (i.Captured) reason = "captured";
            else if (i.Away) reason = "away";
            else if (i.InFacility) reason = "in the facility";
            else if (i.PorterActive) reason = "Porter job running";
            else if (i.ScavActive) reason = "Scavenger job running";
            else if (i.Recall) reason = "ship recall";
            else if (!i.Aboard) reason = "not aboard";
            if (reason != null) return DoorLaunchStep.Skip;
            return DoorLaunchStep.Launch;
        }

        /// <summary>True while a launch is still due for this slime this landing, so the walk route and jobs must not start.</summary>
        public static bool Pending(bool enabled, DoorPlan plan, bool inShipPhase, int landingKey, int doneKey) =>
            enabled && plan != DoorPlan.StayAboard && !inShipPhase && landingKey != doneKey;
    }
}
