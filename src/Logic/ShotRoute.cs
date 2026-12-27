using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What a segment hit: the collider name, its layer name and the ship-local point.</summary>
    public readonly struct ShotBlocker
    {
        public readonly string Name, Layer;
        public readonly P3 Point;
        public ShotBlocker(string name, string layer, P3 point) { Name = name; Layer = layer; Point = point; }
        public override string ToString() => $"'{Name}' layer {Layer} at ({Point.X:0.00}, {Point.Y:0.00}, {Point.Z:0.00})";
    }

    /// <summary>The ship doorway, ship-local: centre of the opening, flat outward normal, half width, bottom and top y.</summary>
    public readonly struct ShotDoorway
    {
        public readonly P3 Centre;
        public readonly float NormalX, NormalZ, HalfWidth, Bottom, Top;
        public ShotDoorway(P3 centre, float nx, float nz, float halfWidth, float bottom, float top)
        {
            float l = (float)Math.Sqrt(nx * nx + nz * nz);
            Centre = centre; NormalX = l < 1e-4f ? 1f : nx / l; NormalZ = l < 1e-4f ? 0f : nz / l;
            HalfWidth = halfWidth; Bottom = bottom; Top = top;
        }
        /// <summary>Signed flat distance of a point from the door plane: positive outside.</summary>
        public float Side(P3 p) => (p.X - Centre.X) * NormalX + (p.Z - Centre.Z) * NormalZ;
    }

    /// <summary>The result of <see cref="ShotRoute.Plan"/>: the path, or the leg that failed, why, and what it hit.</summary>
    public sealed class ShotRouteResult
    {
        public bool Ok;
        public List<P3> Points = new List<P3>();
        public int DoorIndex;
        public float FirstPeak, LastPeak;
        public int FailLeg;
        public string Reason = "";
        public ShotBlocker? Hit;
        public string Describe() => $"leg {FailLeg}: {Reason}" + (Hit.HasValue ? $"; hit {Hit.Value}" : "");
    }

    /// <summary>
    /// Plans a door shot in two legs: slime to the doorway (checked against the inside of the ship), then doorway to the landing
    /// point (checked outside the door plane). Pure maths with a pluggable collider check, so tests need no game.
    /// </summary>
    public static class ShotRoute
    {
        private static readonly float[] Peaks = { 0.3f, 1f, 2f, 3f };
        private const int ArcSamples = 12;

        public static P3 InsidePoint(ShotDoorway d, float radius)
            => new P3(d.Centre.X - d.NormalX * (0.5f + radius), d.Bottom, d.Centre.Z - d.NormalZ * (0.5f + radius));

        public static P3 DoorPoint(ShotDoorway d, float radius)
            => new P3(d.Centre.X, Math.Min(d.Bottom + radius + 0.1f, d.Top - radius), d.Centre.Z);

        /// <summary>blocked(a, b, radius, leg) returns the first thing the sphere sweep from a to b hits, or null.</summary>
        public static ShotRouteResult Plan(P3 start, ShotDoorway door, P3 landing, bool deckEnd, float lastPeak, float radius,
            bool hasHull, P3 hullMin, P3 hullMax, float hullTop, Func<P3, P3, float, int, ShotBlocker?> blocked, Func<IList<P3>>? via)
        {
            var inside = InsidePoint(door, radius);
            var dpt = DoorPoint(door, radius);
            var res = new ShotRouteResult { LastPeak = lastPeak };
            ShotRouteResult? firstFail = null;
            List<P3>? good = null;
            foreach (float peak in Peaks)
            {
                var pts = new List<P3> { start, inside, dpt };
                var fail = Leg1(pts, peak, door, radius, hasHull, hullTop, blocked);
                if (fail == null) { good = pts; res.FirstPeak = peak; break; }
                firstFail ??= fail;
            }
            if (good == null && via != null)
            {
                var v = via();
                if (v.Count <= 2)
                {
                    var pts = new List<P3> { start };
                    pts.AddRange(v);
                    pts.Add(inside);
                    pts.Add(dpt);
                    if (Leg1(pts, 0.3f, door, radius, hasHull, hullTop, blocked) == null) { good = pts; res.FirstPeak = 0.3f; }
                }
            }
            if (good == null) return firstFail!;

            var arc = DoorShot.ArcPoints(dpt, landing, lastPeak, 14);
            for (int i = 0; i < arc.Count; i++)
            {
                if (door.Side(arc[i]) < -radius - 0.01f)
                    return Fail(2, "the outside path turns back into the ship", null);
            }
            // The hull box includes the deck and the ramp: the arc may pass over them, but the rest point must be clear of it.
            if (!deckEnd && hasHull
                && !DoorShot.ClearsHull(new[] { landing }, new P3(hullMin.X, -1000f, hullMin.Z), new P3(hullMax.X, 1000f, hullMax.Z), hullTop, null, 0f))
                return Fail(2, "the rest point is not clear of the ship", null);
            for (int i = 2; i < arc.Count; i++)
            {
                var hit = blocked(arc[i - 1], arc[i], radius, 2);
                if (hit.HasValue) return Fail(2, "something blocks the path outside the door", hit);
            }
            res.Ok = true;
            res.Points = good;
            res.DoorIndex = good.Count - 1;
            res.Points.Add(landing);
            return res;
        }

        private static ShotRouteResult? Leg1(List<P3> pts, float peak, ShotDoorway door, float radius, bool hasHull, float hullTop,
            Func<P3, P3, float, int, ShotBlocker?> blocked)
        {
            P3? prev = null;
            for (int s = 1; s < pts.Count; s++)
            {
                var samples = DoorShot.ArcPoints(pts[s - 1], pts[s], s == 1 ? peak : 0f, s == 1 ? ArcSamples : 4);
                for (int i = 0; i < samples.Count; i++)
                {
                    var p = samples[i];
                    if (door.Side(p) > radius + 0.01f) return Fail(1, "the path leaves the room through a wall", null);
                    if (p.Y < door.Bottom - 0.5f) return Fail(1, "the path goes under the floor", null);
                    if (hasHull && p.Y > hullTop - radius) return Fail(1, "the path rises through the ceiling", null);
                    if (prev.HasValue)
                    {
                        var hit = blocked(prev.Value, p, radius, 1);
                        if (hit.HasValue) return Fail(1, "something blocks the path to the door", hit);
                    }
                    prev = p;
                }
            }
            return null;
        }

        private static ShotRouteResult Fail(int leg, string reason, ShotBlocker? hit)
            => new ShotRouteResult { FailLeg = leg, Reason = reason, Hit = hit };

        /// <summary>
        /// Own landing point per slot: a unit direction within 35 degrees of the door normal and an extra distance of 0..6 m.
        /// Two low-discrepancy sequences, so slots 0..n never crowd each other.
        /// </summary>
        public static (float dirX, float dirZ, float extra) Spread(int slot, float normalX, float normalZ)
        {
            float fa = Frac(0.5f + slot * 0.7548776662f), fb = Frac(0.5f + slot * 0.5698402909f);
            float ang = (fa * 2f - 1f) * 35f * (float)Math.PI / 180f;
            float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
            return (normalX * c - normalZ * s, normalX * s + normalZ * c, fb * 6f);
        }

        private static float Frac(float v) => v - (float)Math.Floor(v);
    }
}
