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

        public (float x, float y, float z) Start => Centre[0];
        public (float x, float y, float z) End => Centre[Centre.Count - 1];
    }

    public enum StripResult { Ok, TooBig, TooWide, Fallen, DeadEnd }

    /// <summary>Finds bridge strips on a route. No Unity types.</summary>
    public static class BridgeStrip
    {
        /// <summary>A route point narrower than this (m) is part of a strip.</summary>
        public const float MaxWidth = 3f;
        /// <summary>A strip shorter than this (m) is a gap in a wall or a doorway, not a bridge.</summary>
        public const float MinLength = 3f;
        /// <summary>The ground on each end of a strip is at least this wide (m).</summary>
        public const float OpenWidth = 4f;
        public const float BodyMargin = 0.1f;

        /// <summary>
        /// The strips of a route. A strip is a run of narrow samples with a drop on both sides, at least MinLength long. It is kept
        /// when open ground follows it. Open ground must also come before it, unless the route starts on the strip (the slime stands
        /// on it). A run that reaches the end of the route leads nowhere and is dropped. droppedDeadEnds counts the dropped runs.
        /// </summary>
        public static List<Strip> Find(IReadOnlyList<StripSample> samples, out int droppedDeadEnds, float maxWidth = MaxWidth, float minLength = MinLength, float openWidth = OpenWidth)
        {
            var result = new List<Strip>();
            droppedDeadEnds = 0;
            int i = 0;
            while (i < samples.Count)
            {
                if (!IsNarrow(samples[i], maxWidth)) { i++; continue; }
                int first = i;
                while (i < samples.Count && IsNarrow(samples[i], maxWidth)) i++;
                int last = i - 1;
                float length = Distance(samples, first, last);
                if (length < minLength) continue;
                bool openAfter = last + 1 < samples.Count && samples[last + 1].Width >= openWidth;
                bool openBefore = first > 0 && samples[first - 1].Width >= openWidth;
                bool startsOn = first == 0;
                if (!openAfter || (!openBefore && !startsOn)) { droppedDeadEnds++; continue; }
                result.Add(Build(samples, first, last, length));
            }
            return result;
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
            return strip;
        }

        /// <summary>
        /// Whether a slime may use a strip. The nav mesh is shrunk by the agent radius from the real deck, so the deck is half
        /// the strip width plus the agent radius to each side.
        /// </summary>
        public static StripResult Check(float bodyRadius, float stripWidth, float agentRadius, bool tooBig, bool fallen, bool deadEnd)
        {
            if (tooBig) return StripResult.TooBig;
            if (fallen) return StripResult.Fallen;
            if (deadEnd) return StripResult.DeadEnd;
            if (bodyRadius + BodyMargin > stripWidth * 0.5f + agentRadius) return StripResult.TooWide;
            return StripResult.Ok;
        }

        public static string Reason(StripResult r) => r switch
        {
            StripResult.TooBig => "a too big slime never uses a bridge",
            StripResult.TooWide => "body wider than the bridge",
            StripResult.Fallen => "the bridge has fallen",
            StripResult.DeadEnd => "the strip leads nowhere",
            _ => "ok",
        };

        public static string KeptLine(int kept, float narrowest, int droppedDeadEnds) =>
            string.Format(CultureInfo.InvariantCulture, "Walk map: {0} bridge strip(s) kept, narrowest {1:0.0} m{2}", kept, narrowest,
                droppedDeadEnds > 0 ? string.Format(CultureInfo.InvariantCulture, ", {0} dead end(s) dropped", droppedDeadEnds) : "");

        public static string UsesLine(string kind, string slime) =>
            string.Format(CultureInfo.InvariantCulture, "Slime route uses a bridge ({0}) ({1})", kind, slime);

        public static string RefusesLine(string kind, string slime, string reason) =>
            string.Format(CultureInfo.InvariantCulture, "Slime refuses a bridge ({0}): {1} ({2})", kind, reason, slime);
    }

    /// <summary>Hop targets on a strip's centre line. No sideways spread.</summary>
    public static class StripHop
    {
        /// <summary>The share of the longest hop used in each try. A strip hop is shorter than an open-ground hop.</summary>
        public static readonly float[] Tiers = { 0.6f, 0.45f, 0.3f };
        public const int RefusalsToStall = 3;

        /// <summary>Spots on the centre line ahead of the slime, longest first. Every spot is on the line, never beside it.</summary>
        public static List<(float x, float z)> Spots((float x, float z) from, IReadOnlyList<(float x, float y, float z)> centre, float maxHop)
        {
            var spots = new List<(float x, float z)>();
            if (centre.Count == 0) return spots;
            if (centre.Count == 1) { spots.Add((centre[0].x, centre[0].z)); return spots; }
            // The nearest point of the line, and how far along it.
            float bestD = float.MaxValue, bestAlong = 0f, along = 0f;
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                float ax = centre[i].x, az = centre[i].z, bx = centre[i + 1].x, bz = centre[i + 1].z;
                float dx = bx - ax, dz = bz - az;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                float t = len < 1e-4f ? 0f : Math.Max(0f, Math.Min(1f, ((from.x - ax) * dx + (from.z - az) * dz) / (len * len)));
                float px = ax + dx * t - from.x, pz = az + dz * t - from.z;
                float d = px * px + pz * pz;
                if (d < bestD) { bestD = d; bestAlong = along + len * t; }
                along += len;
            }
            foreach (float tier in Tiers)
            {
                float target = Math.Min(along, bestAlong + maxHop * tier);
                if (target - bestAlong < 0.05f) continue;
                spots.Add(PointAt(centre, target));
            }
            return spots;
        }

        public static (float x, float z) PointAt(IReadOnlyList<(float x, float y, float z)> centre, float along)
        {
            float run = 0f;
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                float dx = centre[i + 1].x - centre[i].x, dz = centre[i + 1].z - centre[i].z;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (run + len >= along && len > 1e-4f)
                {
                    float t = (along - run) / len;
                    return (centre[i].x + dx * t, centre[i].z + dz * t);
                }
                run += len;
            }
            var e = centre[centre.Count - 1];
            return (e.x, e.z);
        }

        /// <summary>The flat distance from a point to the centre line.</summary>
        public static float Offset((float x, float z) p, IReadOnlyList<(float x, float y, float z)> centre)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                float ax = centre[i].x, az = centre[i].z, dx = centre[i + 1].x - ax, dz = centre[i + 1].z - az;
                float l2 = dx * dx + dz * dz;
                float t = l2 < 1e-8f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - ax) * dx + (p.z - az) * dz) / l2));
                float px = ax + dx * t - p.x, pz = az + dz * t - p.z;
                best = Math.Min(best, (float)Math.Sqrt(px * px + pz * pz));
            }
            if (centre.Count == 1) { float px = centre[0].x - p.x, pz = centre[0].z - p.z; best = (float)Math.Sqrt(px * px + pz * pz); }
            return best;
        }

        public static bool OnStrip((float x, float z) p, IReadOnlyList<(float x, float y, float z)> centre, float halfWidth) =>
            centre.Count > 0 && Offset(p, centre) <= halfWidth;
    }

    /// <summary>Counts refused strip hops at one place. Three in a row send the slime to the stall fallback.</summary>
    public sealed class StripStall
    {
        public int Count { get; private set; }
        public bool Due => Count >= StripHop.RefusalsToStall;
        public void Refused() => Count++;
        public void Reset() => Count = 0;
    }
}
