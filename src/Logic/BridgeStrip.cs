using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// One point of a nav mesh route with the room around it. Left and Right are the distances (m) from the route point to the
    /// nav mesh edge, at right angles to the route. (NX, NZ) is the flat unit vector that points to the Right side.
    /// DropLeft and DropRight tell if there is no floor beyond that edge.
    /// </summary>
    public struct StripSample
    {
        public float X, Y, Z;
        public float Left, Right;
        public float NX, NZ;
        public bool DropLeft, DropRight;

        public float Width => Left + Right;
    }

    /// <summary>A narrow run of a route with a drop on both sides, that joins two open areas: a bridge or a catwalk.</summary>
    public sealed class Strip
    {
        public int First;
        public int Last;
        public float Narrowest;
        public float Length;
        /// <summary>The middle of the nav mesh corridor, in route order.</summary>
        public List<(float x, float y, float z)> Centre = new List<(float x, float y, float z)>();
        /// <summary>Route points before the strip (up to LeadIn m) and after it (up to the open ground). Taken from the route samples, no probes.</summary>
        public List<(float x, float y, float z)> LeadIn = new List<(float x, float y, float z)>();
        public List<(float x, float y, float z)> LeadOut = new List<(float x, float y, float z)>();

        public (float x, float y, float z) Start => Centre[0];
        public (float x, float y, float z) End => Centre[Centre.Count - 1];
    }

    /// <summary>Finds bridge strips on a route. No Unity types.</summary>
    public static class BridgeStrip
    {
        /// <summary>A route point narrower than this (m) is part of a strip.</summary>
        public const float MaxWidth = 3f;
        /// <summary>A strip shorter than this (m) is a gap in a wall or a doorway, not a bridge.</summary>
        public const float MinLength = 3f;
        /// <summary>The ground on each end of a strip is at least this wide (m).</summary>
        public const float OpenWidth = 4f;
        /// <summary>Open ground may lie this far (m) from a strip end, past an abutment or a ramp.</summary>
        public const float LeadIn = 8f;
        /// <summary>The lead-out runs this far (m) past the first open ground, so the last hop leaves the abutment.</summary>
        public const float LeadOutPast = 3f;
        /// <summary>Two narrow runs split by at most this much (m) are one strip.</summary>
        public const float MergeGap = 1f;

        /// <summary>
        /// The strips of a route. A strip is a run of narrow samples with a drop on both sides, at least MinLength long. It is kept
        /// when open ground follows it. Open ground must also come before it, unless the route starts on the strip (the slime stands
        /// on it). A run that reaches the end of the route leads nowhere and is dropped. droppedDeadEnds counts the dropped runs.
        /// </summary>
        public static List<Strip> Find(IReadOnlyList<StripSample> samples, out int droppedDeadEnds, float maxWidth = MaxWidth, float minLength = MinLength, float openWidth = OpenWidth)
        {
            var result = new List<Strip>();
            droppedDeadEnds = 0;
            // Narrow runs, with runs split by a short gap (a pier, a lamp, a failed probe) joined.
            var runs = new List<(int first, int last)>();
            int i = 0;
            while (i < samples.Count)
            {
                if (!IsNarrow(samples[i], maxWidth)) { i++; continue; }
                int first = i;
                while (i < samples.Count && IsNarrow(samples[i], maxWidth)) i++;
                int last = i - 1;
                if (runs.Count > 0 && Distance(samples, runs[runs.Count - 1].last, first) <= MergeGap)
                    runs[runs.Count - 1] = (runs[runs.Count - 1].first, last);
                else
                    runs.Add((first, last));
            }
            foreach (var (first, last) in runs)
            {
                float length = Distance(samples, first, last);
                if (length < minLength) continue;
                bool openAfter = OpenWithin(samples, last, 1, openWidth, maxWidth);
                bool openBefore = OpenWithin(samples, first, -1, openWidth, maxWidth);
                bool startsOn = first == 0;
                if (!openAfter || (!openBefore && !startsOn)) { droppedDeadEnds++; continue; }
                result.Add(Build(samples, first, last, length));
            }
            return result;
        }

        /// <summary>Open ground within LeadIn metres from a run end, with no other narrow sample between (an abutment or a ramp).</summary>
        private static bool OpenWithin(IReadOnlyList<StripSample> s, int from, int dir, float openWidth, float maxWidth)
        {
            float d = 0f;
            for (int k = from + dir; k >= 0 && k < s.Count; k += dir)
            {
                float dx = s[k].X - s[k - dir].X, dz = s[k].Z - s[k - dir].Z;
                d += (float)Math.Sqrt(dx * dx + dz * dz);
                if (d > LeadIn) return false;
                if (IsNarrow(s[k], maxWidth)) return false;
                if (s[k].Width >= openWidth) return true;
            }
            return false;
        }

        private static bool IsNarrow(StripSample s, float maxWidth) => s.Width < maxWidth && s.DropLeft && s.DropRight;

        private static float Distance(IReadOnlyList<StripSample> s, int a, int b)
        {
            float d = 0f;
            for (int k = a + 1; k <= b; k++)
            {
                float dx = s[k].X - s[k - 1].X, dz = s[k].Z - s[k - 1].Z;
                d += (float)Math.Sqrt(dx * dx + dz * dz);
            }
            return d;
        }

        private static Strip Build(IReadOnlyList<StripSample> samples, int first, int last, float length)
        {
            var strip = new Strip { First = first, Last = last, Length = length, Narrowest = float.MaxValue };
            for (int k = first; k <= last; k++)
            {
                var s = samples[k];
                float shift = (s.Right - s.Left) * 0.5f;
                strip.Centre.Add((s.X + s.NX * shift, s.Y, s.Z + s.NZ * shift));
                if (s.Width < strip.Narrowest) strip.Narrowest = s.Width;
            }
            // Lead-in: route points back from the strip, up to LeadIn m. Lead-out: forward to the open ground that ends the strip.
            float d = 0f;
            for (int k = first - 1; k >= 0; k--)
            {
                float dx = samples[k].X - samples[k + 1].X, dz = samples[k].Z - samples[k + 1].Z;
                d += (float)Math.Sqrt(dx * dx + dz * dz);
                if (d > LeadIn) break;
                strip.LeadIn.Insert(0, (samples[k].X, samples[k].Y, samples[k].Z));
            }
            d = 0f;
            float openAt = -1f;
            for (int k = last + 1; k < samples.Count; k++)
            {
                float dx = samples[k].X - samples[k - 1].X, dz = samples[k].Z - samples[k - 1].Z;
                d += (float)Math.Sqrt(dx * dx + dz * dz);
                if (d > LeadIn + LeadOutPast || IsNarrow(samples[k], MaxWidth)) break;
                strip.LeadOut.Add((samples[k].X, samples[k].Y, samples[k].Z));
                // Keep going a little past the first open sample: the hop off the deck ends on solid ground, not on the abutment.
                if (openAt < 0f && samples[k].Width >= OpenWidth) openAt = d;
                if (openAt >= 0f && d - openAt >= LeadOutPast) break;
            }
            return strip;
        }

        public static string KeptLine(int kept, float narrowest, int droppedDeadEnds) =>
            string.Format(CultureInfo.InvariantCulture, "Walk map: {0} bridge strip(s) kept, narrowest {1:0.0} m{2}", kept, narrowest,
                droppedDeadEnds > 0 ? string.Format(CultureInfo.InvariantCulture, ", {0} dead end(s) dropped", droppedDeadEnds) : "");

        public static string ScanNote(string kind, float narrowest, (float x, float y, float z) at, bool dropLeft, bool dropRight, int deadEnds) =>
            string.Format(CultureInfo.InvariantCulture, "Bridge scan ({0}): no strip kept, narrowest {1:0.0} m at ({2:0.0}, {3:0.0}, {4:0.0}), drop left {5}, right {6}, {7} run(s) dropped",
                kind, narrowest, at.x, at.y, at.z, dropLeft ? "yes" : "no", dropRight ? "yes" : "no", deadEnds);
    }

    /// <summary>
    /// Whether there is no floor beside a nav mesh edge. The nav mesh stops one agent radius short of the real deck edge, and a truss
    /// or a rail can stand on the deck, so a probe just past the mesh edge still finds deck. This looks past the whole deck.
    /// </summary>
    public static class SideProbe
    {
        public const float DeckOverhang = 1.5f;
        public const float DropDepth = 2f;
        public const float Stride = 0.25f;

        /// <summary>
        /// floorBelow(offset) is the y of the top floor under a point at that distance from the route (found by a ray from navY + 0.5), or null.
        /// A drop is a place within reach with no floor, or floor more than DropDepth below. Floor at the nav height all the way is no drop.
        /// firstDrop is the offset of the first drop (or -1).
        /// </summary>
        public static bool Drops(float edge, float agentRadius, Func<float, float?> floorBelow, float navY, out float firstDrop)
        {
            float reach = edge + agentRadius + DeckOverhang;
            for (float o = edge + 0.1f; o <= reach + 1e-4f; o += Stride)
            {
                float? y = floorBelow(o);
                if (y == null || y.Value < navY - DropDepth) { firstDrop = o; return true; }
            }
            firstDrop = -1f;
            return false;
        }
    }
}
