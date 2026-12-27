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
                case SlimeType.BeeLover:
                case SlimeType.Prospector:
                case SlimeType.Rescue:
                case SlimeType.Battery:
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
                case SlimeType.Battery:
                case SlimeType.Porter:
                case SlimeType.Scavenger:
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
            IReadOnlyList<(float x, float z, float r)> others, float myRadius, Random rng, out (float x, float z) spot)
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
            spot = fit[rng.Next(fit.Count)];
            return true;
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

        /// <summary>True from <paramref name="lead"/> seconds before the expected touchdown, or at once when the ship has landed.</summary>
        public static bool Due(bool landed, float sinceStart, float expected, float lead) =>
            landed || sinceStart >= expected - Math.Max(0f, lead);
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

        /// <summary>
        /// Points around the box at hull distance between minD and maxD. Each ring has one distance; each angle is a ray from
        /// the box centre, and the point on it is found by bisection so its hull distance is that of the ring.
        /// </summary>
        public static List<(float x, float z)> RingPoints((float x, float z) min, (float x, float z) max, float minD, float maxD, int angles, int rings)
        {
            var list = new List<(float x, float z)>();
            if (angles < 1 || rings < 1 || maxD < minD) return list;
            float cx = (min.x + max.x) * 0.5f, cz = (min.z + max.z) * 0.5f;
            float reach = Math.Max(max.x - min.x, max.z - min.z) + maxD + 2f;
            for (int ri = 0; ri < rings; ri++)
            {
                float d = rings == 1 ? (minD + maxD) * 0.5f : minD + (maxD - minD) * ri / (rings - 1);
                for (int ai = 0; ai < angles; ai++)
                {
                    double a = Math.PI * 2.0 * (ai + 0.5 * (ri % 2)) / angles;
                    float dx = (float)Math.Cos(a), dz = (float)Math.Sin(a);
                    float lo = 0f, hi = reach;
                    for (int i = 0; i < 40; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (Distance((cx + dx * mid, cz + dz * mid), min, max) < d) lo = mid; else hi = mid;
                    }
                    list.Add((cx + dx * hi, cz + dz * hi));
                }
            }
            return list;
        }
    }

    /// <summary>What the door-size launch asks of the rule.</summary>
    public struct DoorLaunchInput
    {
        public bool Enabled, Landed, DoorsClosed, InShipPhase, Leaving, Recall;
        public int LandingKey, DoneKey;
        public bool Aboard, Hopping, OnShipParent, Captured, Away, InFacility, Errand, PorterActive, ScavActive;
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
            else if (i.Errand) reason = "on an errand";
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
