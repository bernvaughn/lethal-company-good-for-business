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

        /// <summary>The whole way a hop follows: lead-in, centre line, lead-out.</summary>
        public List<(float x, float y, float z)> Guide
        {
            get
            {
                var g = new List<(float x, float y, float z)>(LeadIn.Count + Centre.Count + LeadOut.Count);
                g.AddRange(LeadIn); g.AddRange(Centre); g.AddRange(LeadOut);
                return g;
            }
        }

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

        public static string ScanNote(string kind, float narrowest, (float x, float y, float z) at, bool dropLeft, bool dropRight, int deadEnds) =>
            string.Format(CultureInfo.InvariantCulture, "Bridge scan ({0}): no strip kept, narrowest {1:0.0} m at ({2:0.0}, {3:0.0}, {4:0.0}), drop left {5}, right {6}, {7} run(s) dropped",
                kind, narrowest, at.x, at.y, at.z, dropLeft ? "yes" : "no", dropRight ? "yes" : "no", deadEnds);

        public static string UsesLine(string kind, string slime) =>
            string.Format(CultureInfo.InvariantCulture, "Slime route uses a bridge ({0}) ({1})", kind, slime);

        public static string RefusesLine(string kind, string slime, string reason) =>
            string.Format(CultureInfo.InvariantCulture, "Slime refuses a bridge ({0}): {1} ({2})", kind, reason, slime);

        public static string OnBridgeLine(string kind, int n, int m, float stripWidth) =>
            string.Format(CultureInfo.InvariantCulture, "Slime on a bridge ({0}): hop {1} of {2}, strip width {3:0.0} m", kind, n, m, stripWidth);

        public static string HopRefusedLine(string kind, string reason) =>
            string.Format(CultureInfo.InvariantCulture, "Slime bridge hop refused ({0}): {1}", kind, reason);
    }

    /// <summary>
    /// Whether there is no floor beside a nav mesh edge. The nav mesh stops one agent radius short of the real deck edge, and a truss
    /// or a rail can stand on the deck, so a probe just past the mesh edge still finds deck. This looks past the whole deck.
    /// </summary>
    public static class SideProbe
    {
        public const float DeckOverhang = 1.5f;
        public const float DropDepth = 2f;
        public const float StepTolerance = 0.5f;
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

    /// <summary>Hop targets on a strip's centre line. No sideways spread.</summary>
    public static class StripHop
    {
        /// <summary>The share of the longest hop used in each try. A strip hop is shorter than an open-ground hop.</summary>
        public static readonly float[] Tiers = { 0.6f, 0.45f, 0.3f, 0.2f, 0.12f };
        public const int RefusalsToStall = 3;
        /// <summary>No strip hop is shorter than this (m), except the last one to the end of the guide.</summary>
        public const float MinStripHop = 0.3f;
        private const float ChordStep = 0.25f;

        /// <summary>
        /// The body radius a slime uses on a deck of this width. The nav mesh is the deck shrunk by the agent radius, so the deck
        /// is half the width plus the agent radius to each side. The body is squeezed to it, as for a squeeze opening.
        /// </summary>
        public static float BodyRadiusOnStrip(float bodyRadius, float stripWidth, float agentRadius) =>
            Math.Max(0.2f, Math.Min(Math.Min(bodyRadius, stripWidth * 0.5f + agentRadius - BridgeStrip.BodyMargin), agentRadius + BridgeStrip.BodyMargin));

        /// <summary>True when the straight chord a to b stays within halfWidth of the line.</summary>
        public static bool ChordOnStrip((float x, float z) a, (float x, float z) b, IReadOnlyList<(float x, float y, float z)> line, float halfWidth)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            int n = Math.Max(1, (int)Math.Ceiling(len / ChordStep));
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n;
                if (Offset((a.x + dx * t, a.z + dz * t), line) > halfWidth + 1e-3f) return false;
            }
            return true;
        }

        /// <summary>The hop number and the hop count along a guide, for the log.</summary>
        public static (int n, int m) HopCount(float alongDone, float remaining, float hopLen)
        {
            float h = Math.Max(0.05f, hopLen);
            int done = (int)Math.Floor(Math.Max(0f, alongDone) / h);
            int left = (int)Math.Ceiling(Math.Max(0f, remaining) / h);
            return (done + 1, done + Math.Max(1, left));
        }

        /// <summary>Distance of a point along the guide (m) and the guide length.</summary>
        public static (float along, float total) Progress((float x, float z) p, IReadOnlyList<(float x, float y, float z)> centre)
        {
            float bestD = float.MaxValue, bestAlong = 0f, along = 0f;
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                float ax = centre[i].x, az = centre[i].z, dx = centre[i + 1].x - ax, dz = centre[i + 1].z - az;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                float t = len < 1e-4f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - ax) * dx + (p.z - az) * dz) / (len * len)));
                float px = ax + dx * t - p.x, pz = az + dz * t - p.z;
                float d = px * px + pz * pz;
                if (d < bestD) { bestD = d; bestAlong = along + len * t; }
                along += len;
            }
            return (bestAlong, along);
        }

        /// <summary>
        /// Spots ahead on the line with a start tier, a hop floor and a chord cap: the chord from the slime to a spot must stay
        /// within halfWidth of the line (a bend would cut the corner off the deck otherwise).
        /// </summary>
        public static List<(float x, float z)> Spots((float x, float z) from, IReadOnlyList<(float x, float y, float z)> centre, float maxHop,
            float minHop, float halfWidth, int startTier)
        {
            var all = Spots(from, centre, maxHop, Math.Max(minHop, MinStripHop), startTier);
            var spots = new List<(float x, float z)>();
            foreach (var sp in all)
                if (ChordOnStrip(from, sp, centre, halfWidth)) spots.Add(sp);
            return spots;
        }

        private static List<(float x, float z)> Spots((float x, float z) from, IReadOnlyList<(float x, float y, float z)> centre, float maxHop, float floor, int startTier)
        {
            var spots = new List<(float x, float z)>();
            if (centre.Count == 0) return spots;
            if (centre.Count == 1) { spots.Add((centre[0].x, centre[0].z)); return spots; }
            var (bestAlong, along) = Progress(from, centre);
            float lastTarget = -1f;
            for (int i = Math.Max(0, Math.Min(startTier, Tiers.Length - 1)); i < Tiers.Length; i++)
            {
                float target = Math.Min(along, bestAlong + Math.Max(floor, maxHop * Tiers[i]));
                if (target - bestAlong < 0.05f || Math.Abs(target - lastTarget) < 1e-3f) continue;
                lastTarget = target;
                spots.Add(PointAt(centre, target));
            }
            return spots;
        }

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

    /// <summary>What a slime does when a hop is refused on a bridge leg.</summary>
    public enum BridgeLegAction { Normal, RetryShorter, Wait }

    public static class BridgeLeg
    {
        /// <summary>
        /// A refusal on a bridge leg never starts a ladder jump or another door: the slime retries along the centre line with a
        /// shorter hop. Another slime or a player in the way is a wait. A too big slime has no bridge leg.
        /// </summary>
        public static BridgeLegAction Decide(HopRefusal why, bool onBridgeLeg, bool tooBig)
        {
            if (!onBridgeLeg || tooBig) return BridgeLegAction.Normal;
            if (why == HopRefusal.OtherSlime || why == HopRefusal.Player) return BridgeLegAction.Wait;
            return BridgeLegAction.RetryShorter;
        }
    }

    /// <summary>Counts refused strip hops at one place. The count picks the tier the next try starts from, so each retry is shorter.</summary>
    public sealed class StripStall
    {
        public int Count { get; private set; }
        public bool Due => Count >= StripHop.RefusalsToStall;
        public int StartTier => Count % StripHop.Tiers.Length;
        public void Refused() => Count++;
        public void Reset() => Count = 0;
    }
}
