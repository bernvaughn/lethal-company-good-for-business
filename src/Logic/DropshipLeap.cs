using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum LeapReject { None, NoFloor, Building, Water, Wander, DoorLane }

    public struct LeapPick
    {
        public bool Found;
        public (float x, float y, float z) Point;
        public bool InReach;
        public float LeverMeters;
        public int Tried, NoFloor, Building, Water, Wander, DoorLane, OnShip, Crowded;
        /// <summary>Up to <see cref="DropshipLeap.MaxPicks"/> clear spots, best first. The first is <see cref="Point"/>.</summary>
        public List<(float x, float y, float z, bool inReach, float lever)> Spots;

        public string Counts() => Tried + " tried, " + NoFloor + " no floor, " + Building + " building, " + Water + " water, " + Wander + " wander-blocked, "
            + DoorLane + " door lane, " + OnShip + " on the ship, " + Crowded + " crowded";
    }

    /// <summary>Pure rules for the Porter leap to a landed dropship. No game types.</summary>
    public static class DropshipLeap
    {
        public const float RingStep = 1f;
        public const int PerRing = 24;
        public const float OutsideExtra = 12f;
        public const float PeakCap = 24f;
        public const int MaxPicks = 6;

        /// <summary>Spots on rings round the hull box. In reach first (nearest the Porter first), then outside reach (nearest the hull first).</summary>
        public static List<(float x, float z, bool inReach)> Candidates((float x, float z) lever, (float x, float z) porter, (float minX, float maxX, float minZ, float maxZ) hull, float reach, float bodyRadius)
        {
            var inside = new List<(float x, float z, float key)>();
            var outside = new List<(float x, float z, float key)>();
            float lo = bodyRadius + 0.3f, limit = reach + OutsideExtra;
            for (float d = lo; d <= limit + 0.001f; d += RingStep)
            {
                float w = hull.maxX - hull.minX + 2 * d, h = hull.maxZ - hull.minZ + 2 * d, per = 2 * (w + h);
                for (int k = 0; k < PerRing; k++)
                {
                    float t = per * k / PerRing;
                    float x, z;
                    if (t < w) { x = hull.minX - d + t; z = hull.minZ - d; }
                    else if (t < w + h) { x = hull.maxX + d; z = hull.minZ - d + (t - w); }
                    else if (t < 2 * w + h) { x = hull.maxX + d - (t - w - h); z = hull.maxZ + d; }
                    else { x = hull.minX - d; z = hull.maxZ + d - (t - 2 * w - h); }
                    bool near = Math.Max(0f, Math.Min(Dist((x, z), lever), d) - bodyRadius) <= DropshipOpen.BaseReachMeters;
                    if (near) inside.Add((x, z, Dist((x, z), porter)));
                    else outside.Add((x, z, d));
                }
            }
            inside.Sort((a, b) => a.key.CompareTo(b.key));
            outside.Sort((a, b) => a.key.CompareTo(b.key));
            var list = new List<(float, float, bool)>();
            foreach (var c in inside) list.Add((c.x, c.z, true));
            foreach (var c in outside) list.Add((c.x, c.z, false));
            return list;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Up to six spots off the dropship (its hull box plus the body radius), clear of every disc, with floor under them. The rejects are counted by cause.</summary>
        public static LeapPick Pick(IReadOnlyList<(float x, float z, bool inReach)> candidates, (float x, float z) lever, (float minX, float maxX, float minZ, float maxZ) hull, float bodyRadius,
            IReadOnlyCollection<(float x, float z, float r)> discs, Func<(float x, float z), (float? y, LeapReject why)> floorAt, int max = MaxPicks)
        {
            var res = new LeapPick { Spots = new List<(float, float, float, bool, float)>() };
            foreach (var c in candidates)
            {
                if (res.Spots.Count >= max) break;
                res.Tried++;
                if (DropshipOpen.FootprintMeters(c.x, c.z, hull.minX, hull.maxX, hull.minZ, hull.maxZ) < bodyRadius) { res.OnShip++; continue; }
                if (!HopTargets.IsClear((c.x, c.z), bodyRadius, discs)) { res.Crowded++; continue; }
                var (y, why) = floorAt((c.x, c.z));
                if (!y.HasValue)
                {
                    switch (why)
                    {
                        case LeapReject.Building: res.Building++; break;
                        case LeapReject.Water: res.Water++; break;
                        case LeapReject.Wander: res.Wander++; break;
                        case LeapReject.DoorLane: res.DoorLane++; break;
                        default: res.NoFloor++; break;
                    }
                    continue;
                }
                res.Spots.Add((c.x, y.Value, c.z, c.inReach, Dist((c.x, c.z), lever)));
            }
            if (res.Spots.Count > 0)
            {
                var f = res.Spots[0];
                res.Found = true;
                res.Point = (f.x, f.y, f.z);
                res.InReach = f.inReach;
                res.LeverMeters = f.lever;
            }
            return res;
        }

        /// <summary>The launch peak, then higher ones (+3 m each) up to the cap. All distinct.</summary>
        public static float[] Peaks(float distance)
        {
            float b = Math.Min(PeakCap, LaunchPath.Peak(distance));
            var list = new List<float>();
            for (int k = 0; k < 6; k++)
            {
                float v = Math.Min(PeakCap, b + 3f * k);
                if (list.Count == 0 || v > list[list.Count - 1] + 0.01f) list.Add(v);
            }
            return list.ToArray();
        }

        public static int ArcSampleCount(float distance) => Math.Max(12, (int)Math.Ceiling(Math.Max(0f, distance) / 2f));

        public static float Duration(float distance) => LaunchPath.Duration(distance);

        public static string LeapLine(float meters, float seconds) => "super jumps to the dropship, " + F(meters) + " m, flight " + F(seconds) + " s";
        public static string LandLine(float meters) => "lands at " + F(meters) + " m from the lever";

        public static string LandLine(float meters, float surface) => "lands at " + F(meters) + " m from the lever, " + F(surface) + " m from the surface";
        public static string NoLeapLine(string reason) => "cannot leap to the dropship: " + reason + ", walks";
        public static string ArcMissLine(string tried) => "no clear arc (" + tried + ")";

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
