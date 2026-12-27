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

        /// <summary>The orbits of a crowd in a band, with the numbers for the log.</summary>
        public sealed class BandLayout
        {
            public ShellOrbit[] Orbits = new ShellOrbit[0];
            public int Shells;
            public float BandMin, BandMax;
            public int MaxPerShell;
            /// <summary>True when the band had to grow past its maximum to hold everyone.</summary>
            public bool Grown;
            public string Summary = "";
        }

        public const float RingMargin = 1f;
        private const float Golden = 0.6180339887f;

        /// <summary>How many slimes of body radius up to <paramref name="rMax"/> fit on one ring of this shell without closer than the gap.</summary>
        public static int ShellCapacity(float rho, float height, float rMax)
        {
            float h = Math.Max(-rho * 0.9f, Math.Min(rho * 0.9f, height));
            float rc = (float)Math.Sqrt(Math.Max(0f, rho * rho - h * h));
            float need = 2f * rMax + OrbitFloat.Gap + 2f * Bob + RingMargin;
            if (rc * 2f <= need) return 1;
            return Math.Max(1, (int)Math.Floor(Math.PI / Math.Asin(need / (2f * rc))));
        }

        private static float Frac(float v) => v - (float)Math.Floor(v);

        private static ShellOrbit RingOrbit(Random rng, float rho, float height, float tilt, float yaw, float sign, float speed, float angle0)
        {
            float h = Math.Max(-rho * 0.9f, Math.Min(rho * 0.9f, height));
            float rc = (float)Math.Sqrt(Math.Max(1f, rho * rho - h * h));
            float bobPhase = (float)(rng.NextDouble() * Math.PI * 2.0);
            float bobSpeed = OrbitFloat.MinBobSpeed + (OrbitFloat.MaxBobSpeed - OrbitFloat.MinBobSpeed) * (float)rng.NextDouble();
            return new ShellOrbit(rho, h, tilt, yaw, sign * speed / rc, angle0, bobPhase, bobSpeed);
        }

        /// <summary>Counts the shells, the slimes on them and the most on one shell, for the log line.</summary>
        public static string Summarise(IReadOnlyList<ShellOrbit> orbits, float bandMax)
        {
            if (orbits.Count == 0) return "Orbits: 0 slimes";
            var rhos = new List<float>();
            var counts = new List<int>();
            foreach (var o in orbits)
            {
                int k = rhos.FindIndex(r => Math.Abs(r - o.Rho) < 0.01f);
                if (k < 0) { rhos.Add(o.Rho); counts.Add(1); } else counts[k]++;
            }
            float lo = float.MaxValue, hi = 0f;
            int most = 0;
            foreach (var r in rhos) { lo = Math.Min(lo, r); hi = Math.Max(hi, r); }
            foreach (var c in counts) most = Math.Max(most, c);
            return Text(orbits.Count, rhos.Count, lo, hi, most, hi > bandMax + 0.01f, bandMax);
        }

        private static string Text(int n, int shells, float lo, float hi, int most, bool grown, float bandMax) =>
            string.Format(System.Globalization.CultureInfo.InvariantCulture, "Orbits: {0} slimes, {1} shells, band {2:0} to {3:0} m, up to {4} per shell{5}",
                n, shells, lo, hi, most, grown ? string.Format(System.Globalization.CultureInfo.InvariantCulture, " (band grown past OrbitMaxMeters {0:0} m to fit)", bandMax) : "");

        /// <summary>
        /// Lays a crowd out in the band [<paramref name="bandMin"/>, <paramref name="bandMax"/>] (shell radii from the ring centre).
        /// When one shell each fits the band, it is today's layout. Otherwise slimes share tilted rings, evenly spaced, the big ones
        /// outside. The band grows past its maximum only as far as needed. <see cref="BandLayout.Orbits"/> keep the order of <paramref name="radii"/>.
        /// </summary>
        public static BandLayout AssignBand(IReadOnlyList<float> radii, float clear, float bandMin, float bandMax, float spread, int seed)
        {
            int n = radii.Count;
            var layout = new BandLayout { Orbits = new ShellOrbit[n] };
            if (n == 0) { layout.BandMin = bandMin; layout.BandMax = bandMax; layout.Summary = "Orbits: 0 slimes"; return layout; }
            var today = AssignShells(radii, clear, spread, seed);
            if (today[n - 1].Rho <= bandMax)
            {
                layout.Orbits = today;
                layout.Shells = n;
                layout.BandMin = today[0].Rho; layout.BandMax = today[n - 1].Rho; layout.MaxPerShell = 1;
                layout.Summary = Text(n, n, layout.BandMin, layout.BandMax, 1, false, bandMax);
                return layout;
            }
            float rMax = 0f;
            foreach (var r in radii) rMax = Math.Max(rMax, r);
            float inner = Math.Max(bandMin, clear + OrbitFloat.Gap + Bob + rMax);
            float step = ShellStep(rMax, rMax, 0f);
            int inBand = Math.Max(1, (int)Math.Floor((bandMax - inner) / step) + 1);
            var rng = new Random(seed);
            float yawSeed = (float)(rng.NextDouble() * Math.PI * 2.0), tiltSeed = (float)rng.NextDouble();
            int shells = inBand;
            int[] counts;
            while (true)
            {
                counts = new int[shells];
                int rem = n;
                for (int i = 0; i < shells && rem > 0; i++)
                {
                    float rho = inner + i * step;
                    int cap = ShellCapacity(rho, ShellHeight(i, rho, spread), rMax);
                    int share = (rem + (shells - i) - 1) / (shells - i);
                    counts[i] = Math.Min(cap, share);
                    rem -= counts[i];
                }
                if (rem == 0) break;
                shells++;
            }
            layout.Grown = shells > inBand || inner > bandMax;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => radii[a] != radii[b] ? radii[a].CompareTo(radii[b]) : a.CompareTo(b));
            int next = 0, used = 0, most = 0;
            for (int i = 0; i < shells; i++)
            {
                int k = counts[i];
                if (k == 0) continue;
                used++; most = Math.Max(most, k);
                float rho = inner + i * step;
                float h = ShellHeight(i, rho, spread);
                float tilt = (20f + 50f * Frac(tiltSeed + i * Golden)) * (float)Math.PI / 180f;
                float yaw = yawSeed + i * 2.3999632f;
                float speed = MinLinearSpeed + (float)rng.NextDouble() * (MaxLinearSpeed - MinLinearSpeed);
                float a0 = (float)(rng.NextDouble() * Math.PI * 2.0);
                for (int j = 0; j < k; j++)
                    layout.Orbits[order[next++]] = RingOrbit(rng, rho, h, tilt, yaw, i % 2 == 0 ? 1f : -1f, speed, a0 + TwoPi * j / k);
            }
            layout.Shells = used;
            layout.BandMin = inner;
            layout.BandMax = inner + (shells - 1) * step;
            layout.MaxPerShell = most;
            layout.Summary = Text(n, used, layout.BandMin, layout.BandMax, most, layout.Grown, bandMax);
            return layout;
        }

        private static float ShellHeight(int i, float rho, float spread)
        {
            float h = spread * (-1f + 2f * Frac((i + 0.5f) * Golden));
            return Math.Max(-rho * 0.9f, Math.Min(rho * 0.9f, h));
        }

        /// <summary>
        /// The orbit of a slime that joins later. It takes the first gap between the existing shells that fits inside the band, else
        /// the widest free arc on an existing shell, else a new shell outside the outermost one (the band grows). The existing orbits
        /// do not change. <paramref name="existing"/> is (orbit, body radius).
        /// </summary>
        public static ShellOrbit AddJoiner(IReadOnlyList<(ShellOrbit orbit, float radius)> existing, float radius, float clear, float spread, float bandMax, int seed)
        {
            var rng = new Random(seed);
            var sorted = new List<(float rho, float radius)>();
            foreach (var e in existing) sorted.Add((e.orbit.Rho, e.radius));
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
            if (rho <= bandMax || existing.Count == 0)
            {
                float hh = spread * (2f * (float)rng.NextDouble() - 1f);
                return MakeOrbit(rng, rho, hh, spread, rng.Next(2) == 0 ? 1f : -1f);
            }
            // Share a shell: group the existing orbits by shell radius and look for the widest arc that fits.
            var groups = new List<List<(ShellOrbit orbit, float radius)>>();
            foreach (var e in existing)
            {
                var g = groups.Find(x => Math.Abs(x[0].orbit.Rho - e.orbit.Rho) < 0.01f);
                if (g == null) { g = new List<(ShellOrbit, float)>(); groups.Add(g); }
                g.Add(e);
            }
            float best = 0f;
            ShellOrbit pick = default;
            float pickAngle = 0f;
            bool found = false;
            foreach (var g in groups)
            {
                var o = g[0].orbit;
                bool apart = true;
                foreach (var other in groups)
                {
                    if (other == g) continue;
                    float rm = 0f;
                    foreach (var m in other) rm = Math.Max(rm, m.radius);
                    if (Math.Abs(other[0].orbit.Rho - o.Rho) < ShellStep(radius, rm, 0f)) { apart = false; break; }
                }
                if (!apart) continue;
                float rhoG = o.Rho;
                float rcG = (float)Math.Sqrt(Math.Max(1f, rhoG * rhoG - o.Height * o.Height));
                var list = new List<(float a, float r)>();
                foreach (var m in g) list.Add((Frac(m.orbit.Angle0 / TwoPi) * TwoPi, m.radius));
                list.Sort((x, y) => x.a.CompareTo(y.a));
                for (int i = 0; i < list.Count; i++)
                {
                    var cur = list[i];
                    var nxt = list[(i + 1) % list.Count];
                    float gap = nxt.a - cur.a;
                    if (gap <= 0f) gap += TwoPi;
                    float half = gap / 2f;
                    float need = 2f * Bob + OrbitFloat.Gap + RingMargin + radius;
                    float c1 = 2f * rcG * (float)Math.Sin(Math.Min(half, (float)Math.PI) / 2f) - (need + cur.r);
                    float c2 = 2f * rcG * (float)Math.Sin(Math.Min(half, (float)Math.PI) / 2f) - (need + nxt.r);
                    float room = Math.Min(c1, c2);
                    if (room >= 0f && (!found || room > best))
                    {
                        found = true; best = room; pick = o; pickAngle = cur.a + half;
                    }
                }
            }
            if (found)
            {
                float sign = pick.Omega < 0f ? -1f : 1f;
                float rcP = (float)Math.Sqrt(Math.Max(1f, pick.Rho * pick.Rho - pick.Height * pick.Height));
                return RingOrbit(rng, pick.Rho, pick.Height, pick.Tilt, pick.TiltYaw, sign, Math.Abs(pick.Omega) * rcP, pickAngle);
            }
            // No room anywhere: a new shell outside the outermost one. The band grows.
            float rOuter = 0f, outerRho = 0f;
            foreach (var s2 in sorted) if (s2.rho >= outerRho) { outerRho = s2.rho; rOuter = s2.radius; }
            float nr = Math.Max(lo, outerRho + ShellStep(rOuter, radius, 0f));
            float tilt = (20f + 50f * (float)rng.NextDouble()) * (float)Math.PI / 180f;
            float spd = MinLinearSpeed + (float)rng.NextDouble() * (MaxLinearSpeed - MinLinearSpeed);
            return RingOrbit(rng, nr, spread * (2f * (float)rng.NextDouble() - 1f), tilt, (float)(rng.NextDouble() * Math.PI * 2.0),
                rng.Next(2) == 0 ? 1f : -1f, spd, (float)(rng.NextDouble() * Math.PI * 2.0));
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

        /// <summary>Seconds ring mates keep between one slime settling and the next one starting its flight.</summary>
        public const float RingMateGapSeconds = 1f;

        private static int RingKey(ShellOrbit o) => (int)Math.Round(o.Rho * 100f);

        /// <summary>
        /// When each slime of a release starts its drift, in seconds from the first. <paramref name="orbits"/> and <paramref name="from"/>
        /// (offset from the centre) are in release order. Slimes leave <paramref name="interval"/> apart, but a slime waits while a mate on
        /// its shell is still drifting, so mates never pass each other in transit. The next free slime goes first. Entry i is the start of slime i.
        /// </summary>
        public static float[] ReleaseSchedule(IReadOnlyList<ShellOrbit> orbits, IReadOnlyList<(float x, float y, float z)> from, float interval)
        {
            int n = orbits.Count;
            var start = new float[n];
            var pending = new List<int>();
            for (int i = 0; i < n; i++) pending.Add(i);
            var freeAt = new Dictionary<int, float>();
            float t = 0f;
            while (pending.Count > 0)
            {
                int pick = pending.FindIndex(i => !freeAt.TryGetValue(RingKey(orbits[i]), out float f) || f <= t);
                if (pick < 0)
                {
                    float soon = float.MaxValue;
                    foreach (var i in pending) soon = Math.Min(soon, freeAt[RingKey(orbits[i])]);
                    t = soon;
                    continue;
                }
                int idx = pending[pick];
                pending.RemoveAt(pick);
                start[idx] = t;
                freeAt[RingKey(orbits[idx])] = t + DriftSeconds(from[idx], from[idx], orbits[idx], t) + RingMateGapSeconds;
                t += interval;
            }
            return start;
        }

        /// <summary>
        /// When each slime starts its gather, in seconds from the first, for slimes in gather order. Ring mates go one after the other
        /// (each waits for the previous mate's flight to end); slimes on other shells start at once.
        /// </summary>
        public static float[] GatherSchedule(IReadOnlyList<ShellOrbit> orbits)
        {
            var start = new float[orbits.Count];
            var freeAt = new Dictionary<int, float>();
            for (int i = 0; i < orbits.Count; i++)
            {
                int key = RingKey(orbits[i]);
                start[i] = freeAt.TryGetValue(key, out float f) ? f : 0f;
                freeAt[key] = start[i] + GatherSeconds + RingMateGapSeconds;
            }
            return start;
        }

        public static float GatherSeconds => GatherASeconds + GatherBSeconds;
    }
}
