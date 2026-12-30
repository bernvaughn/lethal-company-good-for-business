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
        public override string ToString() => FormattableString.Invariant($"'{Name}' layer {Layer} at ({Point.X:0.00}, {Point.Y:0.00}, {Point.Z:0.00})");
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
        /// <summary>Flight segments (points minus one) and the inner doorways plus the exit the route passes. For the log.</summary>
        public int Segments, DoorwaysPassed;
        public string Reason = "";
        public ShotBlocker? Hit;
        public string Describe() => $"leg {FailLeg}: {Reason}" + (Hit.HasValue ? $"; hit {Hit.Value}" : "");
    }

    /// <summary>The sanity rules for a measured exit doorway. A failed rule means the measure is not used.</summary>
    public static class ExitRules
    {
        public const float MinWidth = 1f, MaxWidth = 3.5f, MaxOffset = 1.5f, MinNormalDot = 0.7071f, DefaultHalfWidth = 0.8f;

        /// <summary>
        /// The narrowest gap of several jamb measures (distance to the left jamb and to the right jamb at one height each, in metres).
        /// <paramref name="offset"/> is how far the middle of that gap lies to the right of the measuring point. False when none measured.
        /// </summary>
        public static bool Narrowest(IEnumerable<(float left, float right)> hits, out float gap, out float offset)
        {
            gap = float.MaxValue; offset = 0f;
            bool any = false;
            foreach (var (l, r) in hits)
            {
                if (l + r >= gap) continue;
                gap = l + r; offset = (r - l) * 0.5f; any = true;
            }
            return any;
        }

        /// <summary>Null when the measure is good, else the rule it broke with the value.</summary>
        public static string? Check(float width, float centreToCrossing, float normalDotRoute)
        {
            if (width < MinWidth || width > MaxWidth) return FormattableString.Invariant($"width {width:0.00} m is not in {MinWidth:0.0}..{MaxWidth:0.0} m");
            if (centreToCrossing > MaxOffset) return FormattableString.Invariant($"centre {centreToCrossing:0.00} m from the walk-map crossing (max {MaxOffset:0.0} m)");
            if (normalDotRoute < MinNormalDot) return FormattableString.Invariant($"normal turned {normalDotRoute:0.00} from the route (min {MinNormalDot:0.00})");
            return null;
        }
    }

    /// <summary>Shared pieces of the door shot: the points next to the door and the per-slot spread. The route itself is <see cref="ShotPath"/>.</summary>
    public static class ShotRoute
    {
        public static P3 InsidePoint(ShotDoorway d, float radius)
            => new P3(d.Centre.X - d.NormalX * (0.5f + radius), d.Bottom, d.Centre.Z - d.NormalZ * (0.5f + radius));

        public static P3 DoorPoint(ShotDoorway d, float radius)
            => new P3(d.Centre.X, Math.Min(d.Bottom + radius + 0.1f, d.Top - radius), d.Centre.Z);

        internal static ShotRouteResult Fail(int leg, string reason, ShotBlocker? hit)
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
