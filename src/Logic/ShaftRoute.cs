using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum ShaftLeg { None, Direct, Down, Up }

    /// <summary>
    /// The mineshaft elevator shaft as a link between two levels. Pure route choice, exit choice and log text.
    /// Never "elevator" in the names here: in this mod the elevator transform is the ship.
    /// </summary>
    public static class ShaftRoute
    {
        /// <summary>Metres added for the squeeze, the pause and the pop out, so a walk of about this much longer still wins.</summary>
        public const float SqueezePenalty = 4f;
        public const float PauseSeconds = 1.5f;
        public const float PlayerClearMeters = 1.5f;
        /// <summary>Extra gap (m) between a landing body and a slime standing near the exit spot.</summary>
        public const float SlimeClearMeters = 0.2f;

        public static float ShaftMeters(float topY, float bottomY) => Math.Abs(topY - bottomY) + SqueezePenalty;

        /// <summary>
        /// Direct wins when the nav mesh has a route. Else the shorter way through the shaft: down is
        /// (from to top) + shaft + (bottom to goal), up is the reverse. A leg is null when its walk has no route.
        /// </summary>
        public static (ShaftLeg leg, float meters) Choose(float? direct, float? fromToTop, float? fromToBottom, float? topToGoal, float? bottomToGoal, float shaftMeters)
        {
            if (direct.HasValue) return (ShaftLeg.Direct, direct.Value);
            float? down = fromToTop.HasValue && bottomToGoal.HasValue ? fromToTop.Value + shaftMeters + bottomToGoal.Value : (float?)null;
            float? up = fromToBottom.HasValue && topToGoal.HasValue ? fromToBottom.Value + shaftMeters + topToGoal.Value : (float?)null;
            if (down.HasValue && (!up.HasValue || down.Value <= up.Value)) return (ShaftLeg.Down, down.Value);
            if (up.HasValue) return (ShaftLeg.Up, up.Value);
            return (ShaftLeg.None, 0f);
        }

        /// <summary>True when a point (flat) is inside the column footprint grown by a margin.</summary>
        public static bool InFootprint(float x, float z, float minX, float minZ, float maxX, float maxZ, float grow) =>
            x >= minX - grow && x <= maxX + grow && z >= minZ - grow && z <= maxZ + grow;

        /// <summary>
        /// The exit spot beside a landing. Candidates are given in order of preference (left, right, ...).
        /// Refuses a spot in the column (grown by body radius + 0.3 m) and a spot within 1.5 m of a player. Index or -1.
        /// </summary>
        public static int PickExit(IList<(float x, float z)> candidates, float minX, float minZ, float maxX, float maxZ, float bodyRadius, IList<(float x, float z)> players, IList<(float x, float z, float r)>? slimes = null)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (InFootprint(c.x, c.z, minX, minZ, maxX, maxZ, bodyRadius + 0.3f)) continue;
                bool near = false;
                foreach (var p in players)
                {
                    float dx = p.x - c.x, dz = p.z - c.z;
                    if (dx * dx + dz * dz < PlayerClearMeters * PlayerClearMeters) { near = true; break; }
                }
                if (!near && slimes != null)
                    foreach (var s in slimes)
                    {
                        float dx = s.x - c.x, dz = s.z - c.z, reach = bodyRadius + s.r + SlimeClearMeters;
                        if (dx * dx + dz * dz < reach * reach) { near = true; break; }
                    }
                if (!near) return i;
            }
            return -1;
        }

        /// <summary>Side candidates for an exit: left and right of the way from the shaft to the landing, then straight on.</summary>
        public static List<(float x, float z)> SideCandidates(float landX, float landZ, float shaftX, float shaftZ, float bodyRadius)
        {
            float dx = landX - shaftX, dz = landZ - shaftZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) { dx = 1f; dz = 0f; } else { dx /= len; dz /= len; }
            float d = bodyRadius + 1f;
            return new List<(float x, float z)>
            {
                (landX - dz * d, landZ + dx * d),
                (landX + dz * d, landZ - dx * d),
                (landX + dx * d, landZ + dz * d),
            };
        }

        /// <summary>Eight spots at bodyRadius + 1 m and eight at twice that around the landing. Used after SideCandidates when they are taken.</summary>
        public static List<(float x, float z)> RingCandidates(float landX, float landZ, float bodyRadius)
        {
            var list = new List<(float x, float z)>();
            for (int ring = 1; ring <= 2; ring++)
            {
                float d = ring * (bodyRadius + 1f);
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4.0;
                    list.Add((landX + (float)Math.Cos(a) * d, landZ + (float)Math.Sin(a) * d));
                }
            }
            return list;
        }

        /// <summary>
        /// The shaft leg for a goal on the other level when the nav mesh gave no route. Down or Up when the goal is nearer the other
        /// landing's level and the height difference is above maxRise. Else None.
        /// </summary>
        public static ShaftLeg OtherLevelLeg(float posY, float goalY, float topY, float bottomY, float maxRise)
        {
            if (Math.Abs(goalY - posY) <= maxRise) return ShaftLeg.None;
            bool goalLow = Math.Abs(goalY - bottomY) < Math.Abs(goalY - topY);
            bool posLow = Math.Abs(posY - bottomY) < Math.Abs(posY - topY);
            if (goalLow == posLow) return ShaftLeg.None;
            return goalLow ? ShaftLeg.Down : ShaftLeg.Up;
        }

        private static string P((float x, float y, float z) p) =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.0}, {1:0.0}, {2:0.0})", p.x, p.y, p.z);

        public static string CrossLine(string kind, string direction, string why, (float x, float y, float z) from, (float x, float y, float z) to) =>
            $"Slime shaft crossing ({kind}): {direction}, for {why}, from {P(from)} to {P(to)}.";

        public static string FoundLine((float x, float y, float z) top, (float x, float y, float z) bottom, string bottomDoor, string inside, string column) =>
            $"Mineshaft elevator found: top {P(top)}, bottom {P(bottom)}, bottom door {bottomDoor}, inside point {inside}, column {column}.";

        public static string SkippedLine(string kind) => $"Slime ladder jump skipped ({kind}): elevator shaft link.";
    }

    /// <summary>
    /// The shaft crossing as a super jump flight in two legs: a low hop to the near column point, then a rise or fall inside the
    /// column to the far column point. Pure maths, so every peer draws the same flight.
    /// </summary>
    public static class ShaftJump
    {
        public const float HopPeak = DoorRoute.HopPeak;

        public static float ShaftSeconds(float dy)
        {
            if (float.IsNaN(dy)) dy = 0f;
            return Math.Max(0.8f, Math.Min(2.2f, 0.5f + 0.035f * Math.Abs(dy)));
        }

        /// <summary>The leg times: the hop, then the shaft leg.</summary>
        public static float[] Durations((float x, float y, float z) from, (float x, float y, float z) nearColumn, (float x, float y, float z) farColumn) =>
            new[] { DoorRoute.HopSeconds(DoorRoute.Dist(from, nearColumn)), ShaftSeconds(farColumn.y - nearColumn.y) };

        public static float Total(float[] legs) => DoorRoute.Total(legs);

        public static (float x, float y, float z) Position((float x, float y, float z) from, (float x, float y, float z) nearColumn, (float x, float y, float z) farColumn,
            float[] legs, bool down, float t)
        {
            if (float.IsNaN(t) || t < 0f) t = 0f;
            float hop = Math.Max(0f, legs[0]), shaft = Math.Max(0f, legs[1]);
            if (t < hop) return LaunchPath.Position(from, nearColumn, t, hop, HopPeak);
            t -= hop;
            if (t >= shaft) return farColumn;
            float f = shaft <= 0f ? 1f : t / shaft;
            float e = down ? f * f : 1f - (1f - f) * (1f - f);
            return (nearColumn.x + (farColumn.x - nearColumn.x) * f,
                nearColumn.y + (farColumn.y - nearColumn.y) * e,
                nearColumn.z + (farColumn.z - nearColumn.z) * f);
        }
    }
}
