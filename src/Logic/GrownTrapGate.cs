using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A grown (not too-big) Porter and one live delivered turret (present, not held). The Porter keeps out of the full
    /// range of the turret, for its targets and for the straight leg to them. No game types.
    /// </summary>
    public readonly struct GrownTrapGate
    {
        public const string Reason = "a live delivered turret, waits until it is held or eaten";
        public const float MarginMeters = 1f;

        private readonly float _tx, _tz, _range;

        public GrownTrapGate(float turretX, float turretZ, float bodyRadius)
        {
            _tx = turretX;
            _tz = turretZ;
            _range = DangerZones.TurretRange + bodyRadius + MarginMeters;
        }

        public float Range => _range;
        public float X => _tx;
        public float Z => _tz;

        /// <summary>The slime stands inside the keep-out disk.</summary>
        public bool Inside(float x, float z) => Dist(x, z) <= _range;

        /// <summary>The target lies in the disk, or the straight leg from the slime to it crosses the disk.</summary>
        public bool Blocks(float slimeX, float slimeZ, float targetX, float targetZ)
        {
            if (Inside(targetX, targetZ)) return true;
            float dx = targetX - slimeX, dz = targetZ - slimeZ;
            float len2 = dx * dx + dz * dz;
            if (len2 < 1e-6f) return Inside(slimeX, slimeZ);
            float t = ((_tx - slimeX) * dx + (_tz - slimeZ) * dz) / len2;
            t = Math.Max(0f, Math.Min(1f, t));
            return Dist(slimeX + dx * t, slimeZ + dz * t) <= _range;
        }

        private float Dist(float x, float z)
        {
            float a = x - _tx, b = z - _tz;
            return (float)Math.Sqrt(a * a + b * b);
        }
    }

    /// <summary>A grown Porter inside any live delivered turret's range leaves it at once, whatever it carries. No game types.</summary>
    public static class GrownRetreat
    {
        public static bool Must(bool insideAnyLiveGate, bool inRun) => insideAnyLiveGate && inRun;

        public static bool InsideAny((float x, float z) here, IReadOnlyList<GrownTrapGate> gates)
        {
            foreach (var g in gates) if (g.Inside(here.x, here.z)) return true;
            return false;
        }

        /// <summary>
        /// The nearest point on a ring (gate range + 2 m) that lies outside every gate. With none, the point away from the nearest gate.
        /// </summary>
        public static (float x, float z) ExitPoint((float x, float z) here, IReadOnlyList<GrownTrapGate> gates)
        {
            const int steps = 24;
            bool found = false;
            float best = float.PositiveInfinity;
            (float x, float z) spot = here;
            GrownTrapGate? nearest = null;
            float nd = float.PositiveInfinity;
            foreach (var g in gates)
            {
                float dd = Dist(here, (g.X, g.Z));
                if (dd < nd) { nd = dd; nearest = g; }
                for (int k = 0; k < steps; k++)
                {
                    float a = k * (float)(Math.PI * 2.0 / steps);
                    var p = (x: g.X + (float)Math.Cos(a) * (g.Range + 2f), z: g.Z + (float)Math.Sin(a) * (g.Range + 2f));
                    if (InsideAny(p, gates)) continue;
                    float d = Dist(here, p);
                    if (d < best) { best = d; spot = p; found = true; }
                }
            }
            if (found || nearest == null) return spot;
            var n = nearest.Value;
            float dx = here.x - n.X, dz = here.z - n.Z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) { dx = 0f; dz = 1f; len = 1f; }
            return (n.X + dx / len * (n.Range + 2f), n.Z + dz / len * (n.Range + 2f));
        }

        public static string Line(float meters) =>
            "the hold on a delivered turret ended: retreats out of its range, " + meters.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m from it.";

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
