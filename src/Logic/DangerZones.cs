using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A place a slime keeps clear of: a circle around a monster or hive, or the front sector of a turret.
    /// <see cref="Forward"/> is null for a circle.
    /// </summary>
    public struct DangerZone
    {
        public string Name;
        public (float x, float z) Pos;
        public (float x, float z)? Forward;
        public float Range;
        /// <summary>Half the width of the sector, in degrees. Used only with <see cref="Forward"/>.</summary>
        public float HalfAngleDeg;
        /// <summary>The danger is a fixed object (a hive, a turret), not a monster in the spawned list.</summary>
        public bool Fixed;
        /// <summary>
        /// A turret zone: beyond this distance, a spot out of line of sight counts as safe. 0 means cover never counts.
        /// FairAI's detection ray passes through walls, so cover counts only beyond its range.
        /// </summary>
        public float CoverFrom;
    }

    /// <summary>Pure rules for danger zones. No game types.</summary>
    public static class DangerZones
    {
        /// <summary>A turret fires 30 m ahead, within about a third of its rotation range (15 degrees each way).</summary>
        public const float TurretRange = 30f;
        public const float TurretHalfAngleDeg = 15f;

        public static string MoveOffLine(string kind, string danger, float distance, string? reason = null)
            => "Slime moves off (" + kind + "): " + danger + " " + distance.ToString("0.0", CultureInfo.InvariantCulture) + " m" + (reason != null ? ", " + reason : "");

        public static string LandingLine(int count, string names)
            => "Landing spots avoid " + count + " danger(s): " + names;

        /// <summary>True when the point lies in the zone. A body radius makes the zone larger.</summary>
        public static bool Inside(in DangerZone z, (float x, float z) p, float bodyR)
        {
            float dx = p.x - z.Pos.x, dz = p.z - z.Pos.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d > z.Range + bodyR) return false;
            if (!z.Forward.HasValue) return true;
            if (d <= bodyR + 1f) return true; // right at the muzzle
            return Covers(z.Pos, z.Forward.Value, z.Range, z.HalfAngleDeg, p, bodyR);
        }

        /// <summary>
        /// Like <see cref="Inside(in DangerZone, ValueTuple{float, float}, float)"/>, but a point beyond the zone's
        /// <see cref="DangerZone.CoverFrom"/> that <paramref name="covered"/> hides from the source is not inside.
        /// </summary>
        public static bool Inside(in DangerZone z, (float x, float z) p, float bodyR, Func<DangerZone, (float x, float z), bool>? covered)
        {
            if (!Inside(z, p, bodyR)) return false;
            if (covered == null || z.CoverFrom <= 0f) return true;
            float dx = p.x - z.Pos.x, dz = p.z - z.Pos.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            return !(d > z.CoverFrom + bodyR && covered(z, p));
        }

        /// <summary>True when no zone holds the point, counting cover.</summary>
        public static bool Safe(IReadOnlyList<DangerZone> zones, (float x, float z) p, float bodyR, Func<DangerZone, (float x, float z), bool>? covered)
        {
            if (zones == null) return true;
            for (int i = 0; i < zones.Count; i++) if (Inside(zones[i], p, bodyR, covered)) return false;
            return true;
        }

        /// <summary>
        /// True when a turret at <paramref name="pos"/>, aimed along <paramref name="fwd"/>, covers the point with its fire.
        /// The body radius widens the sector to the sides.
        /// </summary>
        public static bool Covers((float x, float z) pos, (float x, float z) fwd, float range, float halfAngleDeg, (float x, float z) p, float bodyR = 0f)
        {
            float dx = p.x - pos.x, dz = p.z - pos.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d > range + bodyR) return false;
            float fl = (float)Math.Sqrt(fwd.x * fwd.x + fwd.z * fwd.z);
            if (fl < 1e-4f || d < 1e-4f) return true;
            float cos = (dx * fwd.x + dz * fwd.z) / (d * fl);
            if (cos < -1f) cos = -1f; else if (cos > 1f) cos = 1f;
            float angle = (float)(Math.Acos(cos) * 180.0 / Math.PI);
            // A body of radius r seen from distance d spans asin(r / d) degrees more.
            float extra = d > bodyR ? (float)(Math.Asin(bodyR / d) * 180.0 / Math.PI) : 90f;
            return angle <= halfAngleDeg + extra;
        }

        /// <summary>The nearest zone that holds the point. <paramref name="idx"/> is -1 when none does.</summary>
        public static bool Nearest(IReadOnlyList<DangerZone> zones, (float x, float z) p, float bodyR, out int idx, out float dist)
        {
            idx = -1; dist = float.PositiveInfinity;
            if (zones == null) return false;
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                if (!Inside(z, p, bodyR)) continue;
                float dx = p.x - z.Pos.x, dz = p.z - z.Pos.z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < dist) { dist = d; idx = i; }
            }
            return idx >= 0;
        }

        /// <summary>The nearest zone that holds the point, counting cover. <paramref name="idx"/> is -1 when none does.</summary>
        public static bool Nearest(IReadOnlyList<DangerZone> zones, (float x, float z) p, float bodyR, Func<DangerZone, (float x, float z), bool>? covered, out int idx, out float dist)
        {
            idx = -1; dist = float.PositiveInfinity;
            if (zones == null) return false;
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                if (!Inside(z, p, bodyR, covered)) continue;
                float dx = p.x - z.Pos.x, dz = p.z - z.Pos.z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < dist) { dist = d; idx = i; }
            }
            return idx >= 0;
        }

        /// <summary>True when no zone holds the point.</summary>
        public static bool Safe(IReadOnlyList<DangerZone> zones, (float x, float z) p, float bodyR) => !Nearest(zones, p, bodyR, out _, out _);

        /// <summary>The candidates that no zone holds.</summary>
        public static List<(float x, float z)> SafeSpots(IEnumerable<(float x, float z)> cands, IReadOnlyList<DangerZone> zones, float bodyR)
        {
            var list = new List<(float x, float z)>();
            foreach (var c in cands) if (Safe(zones, c, bodyR)) list.Add(c);
            return list;
        }

        /// <summary>The safe candidate nearest to <paramref name="here"/>. False when none is safe.</summary>
        public static bool PickNearestSafe((float x, float z) here, IEnumerable<(float x, float z)> cands, IReadOnlyList<DangerZone> zones, float bodyR, out (float x, float z) spot)
        {
            spot = default;
            float best = float.PositiveInfinity;
            bool found = false;
            foreach (var c in cands)
            {
                if (!Safe(zones, c, bodyR)) continue;
                float dx = c.x - here.x, dz = c.z - here.z;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; spot = c; found = true; }
            }
            return found;
        }

        /// <summary>The distinct zone names, in order, joined with commas.</summary>
        public static string Names(IReadOnlyList<DangerZone> zones)
        {
            var seen = new List<string>();
            foreach (var z in zones) if (!seen.Contains(z.Name)) seen.Add(z.Name);
            return string.Join(", ", seen);
        }
    }
}
