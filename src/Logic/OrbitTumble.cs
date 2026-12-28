using System;

namespace GoodForBusiness.Logic
{
    /// <summary>One slime's tumble: a base axis, a turn period, a start angle and a slow drift of the axis.</summary>
    public readonly struct TumbleSpec
    {
        public readonly (float x, float y, float z) Axis;
        public readonly float PeriodSeconds;
        public readonly float Phase;
        public readonly float DriftPeriodSeconds;
        public readonly float DriftAmount;

        public TumbleSpec((float x, float y, float z) axis, float period, float phase, float driftPeriod, float driftAmount)
        {
            Axis = axis;
            PeriodSeconds = period;
            Phase = phase;
            DriftPeriodSeconds = driftPeriod;
            DriftAmount = driftAmount;
        }
    }

    /// <summary>
    /// The slow tumble of a slime in orbit. A pure function of the network id and the server time, so every peer
    /// shows the same pose with no network traffic. Visual only.
    /// </summary>
    public static class OrbitTumble
    {
        public const float MinPeriod = 10f, MaxPeriod = 40f;
        public const float MaxAxisY = 0.8f;
        public const float EaseInSeconds = 3f, EaseOutSeconds = 1f;

        private static ulong Mix(ref ulong s)
        {
            s += 0x9E3779B97F4A7C15UL;
            ulong z = s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private static double Unit(ref ulong s) => (Mix(ref s) >> 11) / (double)(1UL << 53);

        public static TumbleSpec For(ulong netId)
        {
            ulong s = netId * 0x2545F4914F6CDD1DUL + 12345UL;
            double ay = (Unit(ref s) * 2 - 1) * MaxAxisY;
            double az = Unit(ref s) * 2 * Math.PI;
            double r = Math.Sqrt(1 - ay * ay);
            var axis = ((float)(r * Math.Cos(az)), (float)ay, (float)(r * Math.Sin(az)));
            float period = MinPeriod + (float)Unit(ref s) * (MaxPeriod - MinPeriod);
            float phase = (float)(Unit(ref s) * 2 * Math.PI);
            float drift = 60f + (float)Unit(ref s) * 60f;
            return new TumbleSpec(axis, period, phase, drift, 0.35f);
        }

        /// <summary>The drifted axis at the given time (unit length).</summary>
        public static (float x, float y, float z) AxisAt(TumbleSpec s, double t)
        {
            var b = Norm(s.Axis.x, s.Axis.y, s.Axis.z);
            // u: perpendicular to b; v = b x u
            var helper = Math.Abs(b.y) < 0.9 ? (0.0, 1.0, 0.0) : (1.0, 0.0, 0.0);
            var u = Norm(b.y * helper.Item3 - b.z * helper.Item2, b.z * helper.Item1 - b.x * helper.Item3, b.x * helper.Item2 - b.y * helper.Item1);
            var v = (x: b.y * u.z - b.z * u.y, y: b.z * u.x - b.x * u.z, z: b.x * u.y - b.y * u.x);
            double a = 2 * Math.PI * (t % s.DriftPeriodSeconds) / s.DriftPeriodSeconds;
            double c = Math.Cos(a) * s.DriftAmount, d = Math.Sin(a) * s.DriftAmount;
            var r = Norm(b.x + c * u.x + d * v.x, b.y + c * u.y + d * v.y, b.z + c * u.z + d * v.z);
            return ((float)r.x, (float)r.y, (float)r.z);
        }

        private static (double x, double y, double z) Norm(double x, double y, double z)
        {
            double l = Math.Sqrt(x * x + y * y + z * z);
            return l < 1e-9 ? (0, 1, 0) : (x / l, y / l, z / l);
        }

        /// <summary>Turned angle in radians at the time, for the given speed multiplier.</summary>
        public static float Angle(TumbleSpec s, double serverTime, float speed)
        {
            double a = s.Phase + 2 * Math.PI * speed * serverTime / s.PeriodSeconds;
            a %= 2 * Math.PI;
            return (float)a;
        }

        /// <summary>The tumble rotation as a unit quaternion (x, y, z, w).</summary>
        public static (float x, float y, float z, float w) Rotation(TumbleSpec s, double serverTime, float speed)
        {
            var ax = AxisAt(s, serverTime);
            float half = Angle(s, serverTime, speed) * 0.5f;
            float sn = (float)Math.Sin(half);
            return (ax.x * sn, ax.y * sn, ax.z * sn, (float)Math.Cos(half));
        }

        /// <summary>Move the weight toward 1 (want) or 0, linearly.</summary>
        public static float Step(float w, bool want, float dt)
        {
            if (want) return Math.Min(1f, w + dt / EaseInSeconds);
            return Math.Max(0f, w - dt / EaseOutSeconds);
        }

        public static float Smooth(float w)
        {
            w = Math.Max(0f, Math.Min(1f, w));
            return w * w * (3f - 2f * w);
        }

        /// <summary>Speed 0 means upright, the same as off.</summary>
        public static bool Wanted(bool enabled, float speed, bool settled) => enabled && speed > 0f && settled;

        /// <summary>Seconds for one full turn at the given speed.</summary>
        public static float TurnSeconds(TumbleSpec s, float speed) => speed > 0f ? s.PeriodSeconds / speed : float.PositiveInfinity;
    }
}
