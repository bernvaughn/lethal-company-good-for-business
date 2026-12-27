using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One slime's own orbit: a tilted circle on a sphere ("shell") around the ship's centre. Same numbers on every peer.</summary>
    public readonly struct ShellOrbit
    {
        /// <summary>Radius of the shell (distance from the ring centre), in metres.</summary>
        public readonly float Rho;
        /// <summary>Height of the circle's plane above the centre before the tilt, in metres.</summary>
        public readonly float Height;
        /// <summary>Tilt of the circle's plane, in radians.</summary>
        public readonly float Tilt;
        /// <summary>The flat direction the plane tilts toward, in radians.</summary>
        public readonly float TiltYaw;
        /// <summary>Signed angular speed in radians per second. The sign is the direction.</summary>
        public readonly float Omega;
        /// <summary>Angle at server time 0.</summary>
        public readonly float Angle0;
        public readonly float BobPhase;
        public readonly float BobSpeed;

        public ShellOrbit(float rho, float height, float tilt, float tiltYaw, float omega, float angle0, float bobPhase, float bobSpeed)
        {
            Rho = rho; Height = height; Tilt = tilt; TiltYaw = tiltYaw; Omega = omega; Angle0 = angle0; BobPhase = bobPhase; BobSpeed = bobSpeed;
        }
    }

    /// <summary>
    /// Every too-big slime in orbit has its own shell, so two slimes keep at least the gap between their shells. Pure maths.
    /// </summary>
    public static class OrbitShells
    {
        public const float MaxTiltDegrees = 25f;
        public const float MinLinearSpeed = 0.3f;
        public const float MaxLinearSpeed = 0.7f;
        public const float ExtraGapMax = 1f;
        public const float OutSpeed = 2.5f;
        public const float ArcSpeed = 3f;
        public const float GatherASeconds = 5f;
        public const float GatherBSeconds = 3f;
        private const float TwoPi = (float)(Math.PI * 2.0);

        private static float Bob => OrbitFloat.BobMeters;

        /// <summary>The offset from the ring centre at server time <paramref name="t"/>.</summary>
        public static (float x, float y, float z) Position(ShellOrbit o, float t)
        {
            float rho = Math.Max(0.01f, o.Rho);
            float h = Math.Max(-rho * 0.95f, Math.Min(rho * 0.95f, o.Height));
            float rc = (float)Math.Sqrt(Math.Max(0f, rho * rho - h * h));
            float a = o.Angle0 + o.Omega * t;
            float px = rc * (float)Math.Cos(a), py = h, pz = rc * (float)Math.Sin(a);
            // Rodrigues rotation about the horizontal axis (cos yaw, 0, sin yaw) by the tilt.
            float kx = (float)Math.Cos(o.TiltYaw), kz = (float)Math.Sin(o.TiltYaw);
            float c = (float)Math.Cos(o.Tilt), s = (float)Math.Sin(o.Tilt);
            float dot = kx * px + kz * pz;
            float cx = -kz * py, cy = kz * px - kx * pz, cz = kx * py; // k x p with k = (kx, 0, kz)
            float rx = px * c + cx * s + kx * dot * (1f - c);
            float ry = py * c + cy * s;
            float rz = pz * c + cz * s + kz * dot * (1f - c);
            float scale = (rho + Bob * (float)Math.Sin(o.BobPhase + o.BobSpeed * t)) / rho;
            return (rx * scale, ry * scale, rz * scale);
        }

        private static float MaxAbsY(ShellOrbit o)
        {
            float m = 0f;
            for (int i = 0; i < 72; i++) m = Math.Max(m, Math.Abs(Position(o, i * TwoPi / 72f / Math.Max(1e-3f, Math.Abs(o.Omega))).y));
            return m + 0f;
        }

        /// <summary>The least shell distance between two neighbours, in metres.</summary>
        public static float ShellStep(float rInner, float rOuter, float extra) => rInner + rOuter + OrbitFloat.Gap + 2f * Bob + extra;

        /// <summary>
        /// Gives each slime its own orbit. <paramref name="radii"/> are body radii, innermost shell first. The same seed gives
        /// the same orbits. Every slime stays outside <paramref name="clear"/> (the ship's clear radius) and at least the gap
        /// from the others. The heights fill the height spread.
        /// </summary>
        public static ShellOrbit[] AssignShells(IReadOnlyList<float> radii, float clear, float spread, int seed)
        {
            int n = radii.Count;
            var result = new ShellOrbit[n];
            if (n == 0) return result;
            var rng = new Random(seed);
            var perm = new int[n];
            for (int i = 0; i < n; i++) perm[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); (perm[i], perm[j]) = (perm[j], perm[i]); }
            var sign = new float[n];
            bool pos = false, neg = false;
            for (int i = 0; i < n; i++) { sign[i] = rng.Next(2) == 0 ? 1f : -1f; if (sign[i] > 0) pos = true; else neg = true; }
            if (n > 1 && (!pos || !neg)) sign[n - 1] = -sign[n - 1];
            float rho = clear + OrbitFloat.Gap + Bob + radii[0];
            for (int i = 0; i < n; i++)
            {
                if (i > 0) rho += ShellStep(radii[i - 1], radii[i], (float)rng.NextDouble() * ExtraGapMax);
                float h = spread * (-1f + 2f * (perm[i] + 0.5f) / n);
                result[i] = MakeOrbit(rng, rho, h, spread, sign[i]);
            }
            return result;
        }

        private static ShellOrbit MakeOrbit(Random rng, float rho, float height, float spread, float sign)
        {
            float h = Math.Max(-rho * 0.9f, Math.Min(rho * 0.9f, height));
            float tilt = (float)(rng.NextDouble() * MaxTiltDegrees * Math.PI / 180.0);
            float yaw = (float)(rng.NextDouble() * Math.PI * 2.0);
            float rc = (float)Math.Sqrt(Math.Max(1f, rho * rho - h * h));
            float speed = MinLinearSpeed + (float)rng.NextDouble() * (MaxLinearSpeed - MinLinearSpeed);
            float omega = sign * speed / rc;
            float a0 = (float)(rng.NextDouble() * Math.PI * 2.0);
            float bobPhase = (float)(rng.NextDouble() * Math.PI * 2.0);
            float bobSpeed = OrbitFloat.MinBobSpeed + (OrbitFloat.MaxBobSpeed - OrbitFloat.MinBobSpeed) * (float)rng.NextDouble();
            var o = new ShellOrbit(rho, h, tilt, yaw, omega, a0, bobPhase, bobSpeed);
            // Keep the whole orbit inside the height spread: flatten the tilt until it fits.
            for (int i = 0; i < 12 && MaxAbsY(o) > spread - Bob; i++)
            {
                tilt *= 0.7f;
                o = new ShellOrbit(rho, h, tilt, yaw, omega, a0, bobPhase, bobSpeed);
            }
            if (MaxAbsY(o) > spread - Bob) o = new ShellOrbit(rho, h, 0f, yaw, omega, a0, bobPhase, bobSpeed);
            return o;
        }

        /// <summary>
        /// The orbit of a slime that joins later. It takes the first gap between the existing shells that fits, else the shell
        /// outside the outermost one. The existing orbits do not change. <paramref name="existing"/> is (shell radius, body radius).
        /// </summary>
        public static ShellOrbit AddJoiner(IReadOnlyList<(float rho, float radius)> existing, float radius, float clear, float spread, int seed)
        {
            var rng = new Random(seed);
            var sorted = new List<(float rho, float radius)>(existing);
            sorted.Sort((a, b) => a.rho.CompareTo(b.rho));
            float lo = clear + OrbitFloat.Gap + Bob + radius;
            float rho = lo;
            bool placed = false;
            for (int i = 0; i <= sorted.Count && !placed; i++)
            {
                float minRho = i == 0 ? lo : Math.Max(lo, sorted[i - 1].rho + ShellStep(sorted[i - 1].radius, radius, 0f));
                if (i == sorted.Count) { rho = minRho; placed = true; }
                else
                {
                    float maxRho = sorted[i].rho - ShellStep(radius, sorted[i].radius, 0f);
                    if (minRho <= maxRho) { rho = minRho + (maxRho - minRho) * 0.5f; placed = true; }
                }
            }
            float h = spread * (2f * (float)rng.NextDouble() - 1f);
            return MakeOrbit(rng, rho, h, spread, rng.Next(2) == 0 ? 1f : -1f);
        }

        private static float Len((float x, float y, float z) v) => (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);

        private static float Smooth01(float u)
        {
            u = Math.Max(0f, Math.Min(1f, u));
            return u * u * (3f - 2f * u);
        }

        /// <summary>The direction between two unit directions, a fraction <paramref name="u"/> of the way along the great circle.</summary>
        public static (float x, float y, float z) Slerp((float x, float y, float z) a, (float x, float y, float z) b, float u)
        {
            float dot = Math.Max(-1f, Math.Min(1f, a.x * b.x + a.y * b.y + a.z * b.z));
            float ang = (float)Math.Acos(dot);
            if (ang < 1e-4f) return b;
            (float x, float y, float z) axis = (a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
            float al = Len(axis);
            if (al < 1e-4f)
            {
                // Opposite directions: turn about any axis across them.
                axis = Math.Abs(a.x) < 0.9f ? (0f, a.z, -a.y) : (-a.z, 0f, a.x);
                al = Len(axis);
            }
            axis = (axis.x / al, axis.y / al, axis.z / al);
            float th = ang * u;
            float c = (float)Math.Cos(th), s = (float)Math.Sin(th);
            float d = axis.x * a.x + axis.y * a.y + axis.z * a.z;
            var cr = (x: axis.y * a.z - axis.z * a.y, y: axis.z * a.x - axis.x * a.z, z: axis.x * a.y - axis.y * a.x);
            return (a.x * c + cr.x * s + axis.x * d * (1f - c), a.y * c + cr.y * s + axis.y * d * (1f - c), a.z * c + cr.z * s + axis.z * d * (1f - c));
        }

        private static (float x, float y, float z) Unit((float x, float y, float z) v)
        {
            float l = Len(v);
            return l < 1e-5f ? (0f, -1f, 0f) : (v.x / l, v.y / l, v.z / l);
        }

        private struct Plan
        {
            public (float x, float y, float z) From, Dir, End1;
            public float Leg1, Leg1Seconds, Leg2Seconds;
        }

        private static Plan PlanDrift((float x, float y, float z) from, (float x, float y, float z) dir, ShellOrbit o, float start)
        {
            var p = new Plan { From = from, Dir = Unit(dir) };
            float r = Len(from);
            if (r < o.Rho)
            {
                float b = from.x * p.Dir.x + from.y * p.Dir.y + from.z * p.Dir.z;
                float c = r * r - o.Rho * o.Rho;
                p.Leg1 = -b + (float)Math.Sqrt(Math.Max(0f, b * b - c));
            }
            p.End1 = (from.x + p.Dir.x * p.Leg1, from.y + p.Dir.y * p.Leg1, from.z + p.Dir.z * p.Leg1);
            p.Leg1Seconds = p.Leg1 <= 0.01f ? 0f : Math.Max(1f, p.Leg1 / OutSpeed);
            var target = Position(o, start + p.Leg1Seconds);
            float dot = Math.Max(-1f, Math.Min(1f, Dot(Unit(p.End1), Unit(target))));
            p.Leg2Seconds = Math.Max(1f, (float)Math.Acos(dot) * o.Rho / ArcSpeed);
            return p;
        }

        private static float Dot((float x, float y, float z) a, (float x, float y, float z) b) => a.x * b.x + a.y * b.y + a.z * b.z;

        /// <summary>Seconds the drift from <paramref name="from"/> to the orbit takes.</summary>
        public static float DriftSeconds((float x, float y, float z) from, (float x, float y, float z) dir, ShellOrbit o, float start)
        {
            var p = PlanDrift(from, dir, o, start);
            return p.Leg1Seconds + p.Leg2Seconds;
        }

        /// <summary>
        /// Where a slime is while it drifts from <paramref name="from"/> (offset from the centre) to its orbit. Leg 1 goes in a
        /// straight line along <paramref name="dir"/> at a steady speed until it reaches the shell. Leg 2 follows the shell to the
        /// moving orbit point. Leg 1 only moves away from the centre when <paramref name="dir"/> does, so a start outside the hull
        /// along the ray from the centre gives a path outside the hull.
        /// </summary>
        public static (float x, float y, float z) DriftPath((float x, float y, float z) from, (float x, float y, float z) dir, ShellOrbit o, float start, float now)
        {
            var p = PlanDrift(from, dir, o, start);
            float t = now - start;
            if (t >= p.Leg1Seconds + p.Leg2Seconds) return Position(o, now);
            if (t < p.Leg1Seconds)
            {
                float u = p.Leg1Seconds <= 0f ? 1f : t / p.Leg1Seconds;
                return (p.From.x + p.Dir.x * p.Leg1 * u, p.From.y + p.Dir.y * p.Leg1 * u, p.From.z + p.Dir.z * p.Leg1 * u);
            }
            float v = Smooth01((t - p.Leg1Seconds) / p.Leg2Seconds);
            var target = Position(o, now);
            var d = Slerp(Unit(p.End1), Unit(target), v);
            float m = Len(p.End1) + (Len(target) - Len(p.End1)) * v;
            return (d.x * m, d.y * m, d.z * m);
        }

        /// <summary>
        /// The path back to the chain at landing. Phase A (<paramref name="seconds"/>=<see cref="GatherASeconds"/>) turns on the own
        /// shell toward the ray through the anchor; phase B goes straight in along that ray to the anchor. All slimes start phase B at
        /// one time, so the links stay in order. <paramref name="anchor"/> is the offset from the centre at <paramref name="now"/>.
        /// </summary>
        public static (float x, float y, float z) GatherPath(ShellOrbit o, (float x, float y, float z) anchor, float start, float now)
        {
            float t = now - start;
            var dirA = Unit(anchor);
            if (t < GatherASeconds)
            {
                var p = Position(o, now);
                var d = Slerp(Unit(p), dirA, Smooth01(t / GatherASeconds));
                float m = Len(p);
                return (d.x * m, d.y * m, d.z * m);
            }
            float v = Smooth01((t - GatherASeconds) / GatherBSeconds);
            float m0 = Len(Position(o, start + GatherASeconds));
            float m1 = Len(anchor);
            float mag = m0 + (m1 - m0) * v;
            return (dirA.x * mag, dirA.y * mag, dirA.z * mag);
        }

        public static float GatherSeconds => GatherASeconds + GatherBSeconds;
    }
}
