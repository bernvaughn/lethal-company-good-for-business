using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A plain 3D point, so the pure logic needs no game type.</summary>
    public readonly struct P3
    {
        public readonly float X, Y, Z;
        public P3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static P3 Lerp(P3 a, P3 b, float t) => new P3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        public static float Distance(P3 a, P3 b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    public enum ShotPhase { Swell, Fly, Wobble, Done }

    /// <summary>One moment of the show: where along the path, how much squashed and swollen, and the wobble clock.</summary>
    public readonly struct ShotFrame
    {
        public readonly ShotPhase Phase;
        /// <summary>Distance in metres along the path from its start.</summary>
        public readonly float Along;
        /// <summary>0..1 position along the path.</summary>
        public readonly float Fraction;
        public ShotFrame(ShotPhase phase, float along, float fraction) { Phase = phase; Along = along; Fraction = fraction; }
    }

    /// <summary>
    /// A too-big slime shot out of the ship door. Pure maths: the timing, the squash, the swell, the wobble and the path checks.
    /// Every peer plays the same curve from the same path, so there is no per-frame network traffic.
    /// </summary>
    public static class DoorShot
    {
        public const float SwellSeconds = 1f;
        public const float FlySeconds = 1f;
        public const float WobbleSeconds = 0.6f;
        public const float Total = SwellSeconds + FlySeconds + WobbleSeconds;
        /// <summary>The door view opens this long after the start. It is in the swell, so the door is open at the pop.</summary>
        public const float DoorViewOpenAt = 0.6f;
        /// <summary>The door view closes this long after the slime has passed the door plane.</summary>
        public const float DoorViewAfterPass = 0.3f;
        /// <summary>The squash is full at the door plane and gone at this distance (metres) either side.</summary>
        public const float SquashReach = 0.6f;
        /// <summary>The body swells to this factor before the pop, at most.</summary>
        public const float StrainFactor = 1.3f;
        /// <summary>How long the swell takes to fall back to 1 once the slime is shot.</summary>
        public const float ReleaseSeconds = 0.15f;
        private const int WobbleCycles = 3;

        public static float[] Cumulative(IList<P3> points, int count)
        {
            var cum = new float[Math.Max(count, 0)];
            for (int i = 1; i < count; i++) cum[i] = cum[i - 1] + P3.Distance(points[i - 1], points[i]);
            return cum;
        }

        /// <summary>Fraction of the path covered after <paramref name="u"/> of the flight. Fast out of the room, then slowing to rest.</summary>
        public static float FlightFraction(float u)
        {
            u = Clamp01(u);
            return 1f - (1f - u) * (1f - u);
        }

        /// <summary>Seconds after the start at which the slime is at path fraction <paramref name="fraction"/>.</summary>
        public static float TimeAtFraction(float fraction)
        {
            fraction = Clamp01(fraction);
            return SwellSeconds + FlySeconds * (1f - (float)Math.Sqrt(1f - fraction));
        }

        public static ShotFrame Pose(float t, float pathLength)
        {
            if (t < SwellSeconds) return new ShotFrame(ShotPhase.Swell, 0f, 0f);
            if (t < SwellSeconds + FlySeconds)
            {
                float f = FlightFraction((t - SwellSeconds) / FlySeconds);
                return new ShotFrame(ShotPhase.Fly, f * pathLength, f);
            }
            return new ShotFrame(t < Total ? ShotPhase.Wobble : ShotPhase.Done, pathLength, 1f);
        }

        /// <summary>The point at <paramref name="along"/> metres. The last leg (out of the door) rises in an arc of height <paramref name="peak"/>, and the first leg by <paramref name="firstPeak"/>.</summary>
        public static P3 Position(IList<P3> points, float[] cum, int count, float along, float peak, float firstPeak = 0f)
        {
            if (count <= 0) return default;
            if (count == 1 || along <= 0f) return points[0];
            if (along >= cum[count - 1]) return points[count - 1];
            int i = 1;
            while (i < count - 1 && cum[i] < along) i++;
            float len = cum[i] - cum[i - 1];
            float u = len < 1e-4f ? 1f : (along - cum[i - 1]) / len;
            var p = P3.Lerp(points[i - 1], points[i], u);
            float rise = 0f;
            if (i == count - 1 && peak > 0f) rise += peak;
            if (i == 1 && firstPeak > 0f) rise += firstPeak;
            if (rise > 0f) p = new P3(p.X, p.Y + rise * 4f * u * (1f - u), p.Z);
            return p;
        }

        /// <summary>The swell factor of the body, 1 when at rest. It strains up to <paramref name="strain"/> with a small tremble, then is released.</summary>
        public static float SwellScale(float t, float strain)
        {
            strain = Math.Max(1f, strain);
            if (t <= 0f) return 1f;
            if (t < SwellSeconds)
            {
                float u = t / SwellSeconds;
                float tremble = 0.03f * u * u * (float)Math.Sin(t * 55f);
                return 1f + (strain - 1f) * u * u + tremble;
            }
            float r = (t - SwellSeconds) / ReleaseSeconds;
            if (r >= 1f) return 1f;
            return strain + (1f - strain) * Smooth(r);
        }

        /// <summary>The cap on the swell so the body still fits the room: room height over body height.</summary>
        public static float StrainFor(float roomHeight, float bodyHeight)
        {
            if (bodyHeight <= 0.01f || roomHeight <= 0f) return StrainFactor;
            return Math.Max(1f, Math.Min(StrainFactor, roomHeight / bodyHeight));
        }

        /// <summary>1 at the door plane, 0 at <see cref="SquashReach"/> metres either side of it along the path.</summary>
        public static float SquashWeight(float alongMinusDoor)
        {
            float d = Math.Abs(alongMinusDoor) / SquashReach;
            return d >= 1f ? 0f : 1f - Smooth(d);
        }

        /// <summary>
        /// The squash along the whole route: it ramps up over the first <see cref="SquashReach"/> metres, stays full to the door point,
        /// then eases out over the next <see cref="SquashReach"/> metres.
        /// </summary>
        public static float SquashWeightAlong(float along, float doorAlong)
        {
            if (along <= doorAlong) return Smooth(along / SquashReach);
            return 1f - Smooth((along - doorAlong) / SquashReach);
        }

        /// <summary>Jelly wobble factor on the height, <paramref name="wobbleT"/> seconds after rest. 1 at the end; lateral and depth take the inverse square root.</summary>
        public static float Wobble(float wobbleT)
        {
            if (wobbleT <= 0f) return 1f;
            if (wobbleT >= WobbleSeconds) return 1f;
            float u = wobbleT / WobbleSeconds;
            return 1f + 0.3f * (float)(Math.Exp(-4.0 * u) * Math.Sin(2.0 * Math.PI * WobbleCycles * u)) * (1f - u);
        }

        /// <summary>
        /// The body scale (lateral, height, depth) at time <paramref name="t"/>: swell, then squash at the door plane, then wobble.
        /// <paramref name="squeezed"/> is the full squash from <see cref="DoorSqueeze.Scale"/>.
        /// </summary>
        public static (float lateral, float height, float depth) Look(float t, float pathLength, float doorAlong, (float lateral, float height, float depth) squeezed, float strain)
        {
            var frame = Pose(t, pathLength);
            if (frame.Phase == ShotPhase.Done) return (1f, 1f, 1f);
            float s = SwellScale(t, strain);
            var (l, h, d) = (s, s, s);
            if (frame.Phase == ShotPhase.Fly)
            {
                var q = DoorSqueeze.Blend(squeezed, SquashWeightAlong(frame.Along, doorAlong));
                l *= q.lateral; h *= q.height; d *= q.depth;
            }
            else if (frame.Phase == ShotPhase.Wobble)
            {
                float w = Wobble(t - SwellSeconds - FlySeconds);
                float side = 1f / (float)Math.Sqrt(w);
                l *= side; h *= w; d *= side;
            }
            return (l, h, d);
        }

        /// <summary>
        /// True when no segment leaves the room box except through the door rectangle, and none enters through the ceiling.
        /// The box is ship-local. The door is a rectangle on the door plane: centre, flat outward normal, half width, bottom and top y.
        /// A start outside the box (the upper floor) may enter it from the side, as the stairs do. The physical check is a sphere cast.
        /// </summary>
        public static bool CrossesOnlyAtDoor(IList<P3> points, int count, P3 roomMin, P3 roomMax, P3 doorCentre, (float x, float z) doorNormal,
            float doorHalfWidth, float doorBottom, float doorTop, float radius)
        {
            float nl = (float)Math.Sqrt(doorNormal.x * doorNormal.x + doorNormal.z * doorNormal.z);
            if (nl < 1e-4f) return false;
            float nx = doorNormal.x / nl, nz = doorNormal.z / nl;
            float lx = -nz, lz = nx;
            for (int i = 1; i < count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                bool ina = Inside(a, roomMin, roomMax), inb = Inside(b, roomMin, roomMax);
                if (ina && inb) continue;
                if (!ina && !inb)
                {
                    // Both outside: only a segment cutting through the box would matter, and that is a wall crossing.
                    if (SegmentHitsBox(a, b, roomMin, roomMax)) return false;
                    continue;
                }
                if (ina)
                {
                    var exit = ExitPoint(a, b, roomMin, roomMax);
                    float ox = exit.X - doorCentre.X, oz = exit.Z - doorCentre.Z;
                    float along = ox * nx + oz * nz;
                    float side = ox * lx + oz * lz;
                    bool atDoor = Math.Abs(along) <= 0.6f + radius && Math.Abs(side) <= doorHalfWidth + 0.05f
                        && exit.Y >= doorBottom - 0.05f && exit.Y <= doorTop + 0.05f;
                    if (!atDoor) return false;
                }
                else
                {
                    var entry = ExitPoint(b, a, roomMin, roomMax);
                    if (entry.Y >= roomMax.Y - 0.05f) return false; // never through the ceiling
                }
            }
            return true;
        }

        /// <summary>True when none of the arc samples is inside the hull box (ship-local x, z and below the top), except near the exempt points.</summary>
        public static bool ClearsHull(IList<P3> samples, P3 hullMin, P3 hullMax, float hullTop, IList<P3>? exempt, float exemptRadius)
        {
            foreach (var s in samples)
            {
                if (s.X < hullMin.X || s.X > hullMax.X || s.Z < hullMin.Z || s.Z > hullMax.Z || s.Y > hullTop) continue;
                bool ok = false;
                if (exempt != null)
                    foreach (var e in exempt)
                        if (P3.Distance(s, e) <= exemptRadius) { ok = true; break; }
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>Samples of the outside leg, rising by <paramref name="peak"/> in the middle.</summary>
        public static List<P3> ArcPoints(P3 from, P3 to, float peak, int n)
        {
            var list = new List<P3>();
            n = Math.Max(2, n);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                var p = P3.Lerp(from, to, u);
                list.Add(new P3(p.X, p.Y + peak * 4f * u * (1f - u), p.Z));
            }
            return list;
        }

        private static bool Inside(P3 p, P3 lo, P3 hi) => p.X >= lo.X && p.X <= hi.X && p.Y >= lo.Y && p.Y <= hi.Y && p.Z >= lo.Z && p.Z <= hi.Z;

        private static bool SegmentHitsBox(P3 a, P3 b, P3 lo, P3 hi)
        {
            float t0 = 0f, t1 = 1f;
            return Clip(a.X, b.X - a.X, lo.X, hi.X, ref t0, ref t1) && Clip(a.Y, b.Y - a.Y, lo.Y, hi.Y, ref t0, ref t1)
                && Clip(a.Z, b.Z - a.Z, lo.Z, hi.Z, ref t0, ref t1);
        }

        /// <summary>The point where the segment from the inside point <paramref name="a"/> to <paramref name="b"/> leaves the box.</summary>
        private static P3 ExitPoint(P3 a, P3 b, P3 lo, P3 hi)
        {
            float t0 = 0f, t1 = 1f;
            Clip(a.X, b.X - a.X, lo.X, hi.X, ref t0, ref t1);
            Clip(a.Y, b.Y - a.Y, lo.Y, hi.Y, ref t0, ref t1);
            Clip(a.Z, b.Z - a.Z, lo.Z, hi.Z, ref t0, ref t1);
            return P3.Lerp(a, b, t1);
        }

        private static bool Clip(float p, float d, float lo, float hi, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-6f) return p >= lo && p <= hi;
            float ta = (lo - p) / d, tb = (hi - p) / d;
            if (ta > tb) { float s = ta; ta = tb; tb = s; }
            if (ta > t0) t0 = ta;
            if (tb < t1) t1 = tb;
            return t0 <= t1;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static float Smooth(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
