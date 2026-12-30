using System;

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
}
