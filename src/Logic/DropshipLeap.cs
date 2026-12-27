using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public struct LeapPick
    {
        public bool Found;
        public (float x, float y, float z) Point;
        public bool InReach;
        public float LeverMeters;
        public int Tried, NoFloor, OnShip, Crowded;
    }

    /// <summary>Pure rules for the too-big Porter leap to a landed dropship. No game types.</summary>
    public static class DropshipLeap
    {
        public const float RingStep = 1f;
        public const int Angles = 16;
        public const float OutsideExtra = 20f;
        public const float PeakCap = 20f;

        /// <summary>Spots round the lever. In reach first (nearest the Porter first), then outside reach (nearest the lever first).</summary>
        public static List<(float x, float z, bool inReach)> Candidates((float x, float z) lever, (float x, float z) porter, float reach, float bodyRadius)
        {
            var inside = new List<(float x, float z, float key)>();
            var outside = new List<(float x, float z, float key)>();
            float lo = bodyRadius + 0.5f, hi = Math.Max(lo, reach - 0.5f);
            for (float ring = lo; ring <= hi + 0.001f; ring += RingStep) Add(inside, lever, ring, porter, true);
            for (float ring = hi + RingStep; ring <= reach + OutsideExtra; ring += RingStep) Add(outside, lever, ring, porter, false);
            inside.Sort((a, b) => a.key.CompareTo(b.key));
            outside.Sort((a, b) => a.key.CompareTo(b.key));
            var list = new List<(float, float, bool)>();
            foreach (var c in inside) list.Add((c.x, c.z, true));
            foreach (var c in outside) list.Add((c.x, c.z, false));
            return list;
        }

        private static void Add(List<(float x, float z, float key)> into, (float x, float z) lever, float ring, (float x, float z) porter, bool byPorter)
        {
            for (int k = 0; k < Angles; k++)
            {
                double a = k * 2 * Math.PI / Angles;
                float x = lever.x + (float)Math.Cos(a) * ring, z = lever.z + (float)Math.Sin(a) * ring;
                float key = byPorter ? Dist((x, z), porter) : ring;
                into.Add((x, z, key));
            }
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The first spot off the dropship (a disc round its centre), clear of every disc, with floor under it.</summary>
        public static LeapPick Pick(IReadOnlyList<(float x, float z, bool inReach)> candidates, (float x, float z) lever, (float x, float z, float r) ship, float bodyRadius,
            IReadOnlyCollection<(float x, float z, float r)> discs, Func<(float x, float z), float?> floorAt)
        {
            var res = new LeapPick();
            foreach (var c in candidates)
            {
                res.Tried++;
                if (Dist((c.x, c.z), (ship.x, ship.z)) < ship.r + bodyRadius) { res.OnShip++; continue; }
                if (!HopTargets.IsClear((c.x, c.z), bodyRadius, discs)) { res.Crowded++; continue; }
                var y = floorAt((c.x, c.z));
                if (!y.HasValue) { res.NoFloor++; continue; }
                res.Found = true;
                res.Point = (c.x, y.Value, c.z);
                res.InReach = c.inReach;
                res.LeverMeters = Dist((c.x, c.z), lever);
                return res;
            }
            return res;
        }

        /// <summary>The launch peak, then three higher ones (+4 m each), none above the cap.</summary>
        public static float[] Peaks(float distance)
        {
            float b = Math.Min(PeakCap, LaunchPath.Peak(distance));
            return new[] { b, Math.Min(PeakCap, b + 4f), Math.Min(PeakCap, b + 8f), Math.Min(PeakCap, b + 12f) };
        }

        public static int ArcSampleCount(float distance) => Math.Max(12, (int)Math.Ceiling(Math.Max(0f, distance) / 2f));

        public static float Duration(float distance) => LaunchPath.Duration(distance);

        public static string LeapLine(float meters, float seconds) => "leaps to the dropship, " + F(meters) + " m, flight " + F(seconds) + " s";
        public static string LandLine(float meters) => "lands at " + F(meters) + " m from the lever";

        public static string LandLine(float meters, float surface) => "lands at " + F(meters) + " m from the lever, " + F(surface) + " m from the surface";
        public static string NoLeapLine(string reason) => "cannot leap to the dropship: " + reason + ", walks";

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
