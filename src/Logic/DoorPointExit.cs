using System;

namespace GoodForBusiness.Logic
{
    /// <summary>What <see cref="DoorPointExit.Find"/> measured.</summary>
    public sealed class DoorPointResult
    {
        public bool Found;
        public P3 Threshold;
        public float Floor, Width;
        public string Reason = "";
    }

    /// <summary>
    /// Finds the ship exit from the game's outside door point alone. The outward axis is a hull axis, never a direction from the ship origin
    /// or the door object. The finder marches from the outside point inward along that axis until solid hull stands on both sides.
    /// No Unity types: the probes come in as delegates.
    /// </summary>
    public static class DoorPointExit
    {
        public const float Step = 0.1f;
        private static readonly float[] Heights = { 0.5f, 1f, 1.5f };

        /// <summary>
        /// The hull axis (ship-local, flat, unit) from the room box towards the point. It picks the room-box face the point lies beyond
        /// (|dx|/ex against |dz|/ez). Without extents it compares |dx| with |dz|. Never diagonal.
        /// </summary>
        public static (float x, float z) SnapAxis(P3 point, P3 roomCentre, P3 roomExtents)
        {
            float dx = point.X - roomCentre.X, dz = point.Z - roomCentre.Z;
            float sx = roomExtents.X > 0.01f ? Math.Abs(dx) / roomExtents.X : Math.Abs(dx);
            float sz = roomExtents.Z > 0.01f ? Math.Abs(dz) / roomExtents.Z : Math.Abs(dz);
            if (sx >= sz) return (dx < 0f ? -1f : 1f, 0f);
            return (0f, dz < 0f ? -1f : 1f);
        }

        /// <summary>Snaps any flat direction to the nearest hull axis.</summary>
        public static (float x, float z) SnapDir(float x, float z)
            => Math.Abs(x) >= Math.Abs(z) ? (x < 0f ? -1f : 1f, 0f) : (0f, z < 0f ? -1f : 1f);

        /// <summary>How far to march: to the room-box face along -axis plus 1 m, at least 3 m.</summary>
        public static float MaxInward(P3 point, (float x, float z) axis, P3 roomCentre, P3 roomExtents)
        {
            float face = axis.x != 0f
                ? (roomCentre.X + axis.x * roomExtents.X - point.X) * axis.x
                : (roomCentre.Z + axis.z * roomExtents.Z - point.Z) * axis.z;
            return Math.Max(3f, -face + 1f);
        }

        /// <summary>
        /// Marches inward in 0.1 m steps. A step is jambed when, at three heights, solid hull is within <see cref="ExitPick.MaxJambReach"/> on both sides
        /// and the narrowest gap is a doorway width. The threshold is the middle of the first run of jambed steps (the wall plane), centred on the gap.
        /// </summary>
        /// <param name="nearestSolid">Distance to the nearest solid from an origin along a flat direction, or null.</param>
        /// <param name="solidAt">True when solid hull is at the point.</param>
        /// <param name="floorAt">The floor height under the point.</param>
        public static DoorPointResult Find(P3 outside, (float x, float z) axis, float maxInward,
            Func<P3, float, float, float?> nearestSolid, Func<P3, bool> solidAt, Func<P3, float> floorAt)
        {
            var res = new DoorPointResult();
            float latX = -axis.z, latZ = axis.x;
            int runStart = -1, runEnd = -1;
            int steps = (int)(maxInward / Step);
            float[] gaps = new float[steps + 1], offs = new float[steps + 1], floors = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i * Step;
                var p = new P3(outside.X - axis.x * t, outside.Y, outside.Z - axis.z * t);
                float floor = floorAt(p);
                floors[i] = floor;
                bool jambed = false;
                if (!solidAt(new P3(p.X, floor + 1f, p.Z)))
                {
                    var hits = new System.Collections.Generic.List<(float, float)>();
                    bool all = true;
                    foreach (float h in Heights)
                    {
                        var o = new P3(p.X, floor + h, p.Z);
                        float? l = nearestSolid(o, -latX, -latZ), r = nearestSolid(o, latX, latZ);
                        if (l == null || r == null || l > ExitPick.MaxJambReach || r > ExitPick.MaxJambReach) { all = false; break; }
                        hits.Add((l.Value, r.Value));
                    }
                    if (all && ExitRules.Narrowest(hits, out float gap, out float off) && gap >= ExitRules.MinWidth && gap <= ExitRules.MaxWidth)
                    {
                        jambed = true;
                        gaps[i] = gap;
                        offs[i] = off;
                    }
                }
                if (jambed)
                {
                    if (runStart < 0) runStart = i;
                    runEnd = i;
                }
                else if (runStart >= 0) break;
            }
            if (runStart < 0) { res.Reason = FormattableString.Invariant($"no doorway with jambs within {maxInward:0.0} m inward of the outside door point"); return res; }
            int mid = (runStart + runEnd) / 2;
            float tm = mid * Step;
            res.Found = true;
            res.Floor = floors[mid];
            res.Width = gaps[mid];
            res.Threshold = new P3(outside.X - axis.x * tm + latX * offs[mid], floors[mid], outside.Z - axis.z * tm + latZ * offs[mid]);
            return res;
        }

        /// <summary>The fallback when nothing passes: the outside point is the outside, the threshold lies 1.5 m inward. Default width.</summary>
        public static (P3 threshold, float width) Fallback(P3 outside, (float x, float z) axis)
            => (new P3(outside.X - axis.x * 1.5f, outside.Y, outside.Z - axis.z * 1.5f), ExitRules.DefaultHalfWidth * 2f);
    }
}
