using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum BridgeAction { Jump, WalkToLaunch, OutOfRange }

    public enum BridgeEnd { Launch, Landing }

    /// <summary>
    /// A slime never walks on a bridge. It stops on open ground before the strip and super jumps to open ground past it.
    /// This is the pure part: where it stands, where it lands, whether the range allows it. No Unity types.
    /// </summary>
    public static class BridgeJump
    {
        /// <summary>The launch point lies at least this far (m) plus the body radius back from the strip start, clear of the roof and the truss.</summary>
        public const float Setback = 2f;
        /// <summary>A landing point keeps this far (m) plus half the deck width plus the body radius from the strip centre line.</summary>
        public const float LandingMargin = 1f;
        /// <summary>A slime this close (m) to its launch point is at it.</summary>
        public const float AtLaunchRadius = 2.5f;
        /// <summary>A point within half the deck width plus this margin (m) of the centre line is on the strip.</summary>
        public const float OnStripMargin = 0.5f;

        /// <summary>The place on open ground before the strip that the slime jumps from.</summary>
        public static (float x, float y, float z) LaunchPoint(Strip s, float bodyRadius)
        {
            float need = Setback + bodyRadius;
            var start = s.Start;
            // Lead-in is in route order, so the last point is nearest the strip. Take the nearest one that is far enough back.
            for (int i = s.LeadIn.Count - 1; i >= 0; i--)
            {
                var p = s.LeadIn[i];
                if (Flat(p, start) >= need) return p;
            }
            // No lead-in point is far enough: step back from the start along the first leg of the centre line.
            if (s.LeadIn.Count > 0) return s.LeadIn[0];
            if (s.Centre.Count >= 2)
            {
                var n = s.Centre[1];
                float dx = start.x - n.x, dz = start.z - n.z;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len > 1e-4f) return (start.x + dx / len * need, start.y, start.z + dz / len * need);
            }
            return start;
        }

        /// <summary>The middle of the landing ring: the last lead-out point (past the first open ground), else the strip end.</summary>
        public static (float x, float y, float z) LandingCentre(Strip s, float bodyRadius)
        {
            if (s.LeadOut.Count > 0) return s.LeadOut[s.LeadOut.Count - 1];
            var e = s.End;
            if (s.Centre.Count >= 2)
            {
                var n = s.Centre[s.Centre.Count - 2];
                float dx = e.x - n.x, dz = e.z - n.z;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len > 1e-4f) return (e.x + dx / len * (Setback + bodyRadius), e.y, e.z + dz / len * (Setback + bodyRadius));
            }
            return e;
        }

        /// <summary>Landing candidates round the landing centre, with every point on or beside the strip removed.</summary>
        public static List<(float x, float z)> LandingRing(Strip s, float bodyRadius)
        {
            var c = LandingCentre(s, bodyRadius);
            return Filter(SuperJumpSpots.Candidates((c.x, c.z), bodyRadius), s, bodyRadius);
        }

        /// <summary>Launch candidates for a slime already on the strip that jumps back to the near end: a ring round the launch point.</summary>
        public static List<(float x, float z)> LaunchRing(Strip s, float bodyRadius)
        {
            var c = LaunchPoint(s, bodyRadius);
            return Filter(SuperJumpSpots.Candidates((c.x, c.z), bodyRadius), s, bodyRadius);
        }

        private static List<(float x, float z)> Filter(List<(float x, float z)> all, Strip s, float bodyRadius)
        {
            float keep = s.Narrowest * 0.5f + bodyRadius + LandingMargin;
            var list = new List<(float x, float z)>();
            foreach (var p in all)
                if (Offset(p, s.Centre) > keep) list.Add(p);
            return list;
        }

        /// <summary>The distance (m) a slime flies across a strip: from the launch point to the landing centre.</summary>
        public static float Span(Strip s, float bodyRadius)
        {
            var a = LaunchPoint(s, bodyRadius);
            var b = LandingCentre(s, bodyRadius);
            return Flat(a, b);
        }

        /// <summary>The distance from the strip start to the strip end along the centre line (the bridge itself).</summary>
        public static float Deck(Strip s) => Progress((s.End.x, s.End.z), s.Centre).total;

        public static float Reach(SuperJumpSize size, float ordinaryReach, float bridgeMax)
        {
            if (size == SuperJumpSize.Baby || ordinaryReach <= 0f) return 0f;
            return size == SuperJumpSize.TooBig ? Math.Max(ordinaryReach, bridgeMax) : bridgeMax;
        }

        /// <summary>What a slime at its place does about the strip ahead. A reach of zero (a baby, super jump off, not grown) is out of range.</summary>
        public static BridgeAction Decide(float span, float reach, bool atLaunch)
        {
            if (reach <= 0f || span > reach) return BridgeAction.OutOfRange;
            return atLaunch ? BridgeAction.Jump : BridgeAction.WalkToLaunch;
        }

        public static bool AtLaunch((float x, float y, float z) pos, Strip s, float bodyRadius) =>
            Flat(pos, LaunchPoint(s, bodyRadius)) <= AtLaunchRadius + bodyRadius;

        /// <summary>The nearer end of a strip, by how far along the centre line a slime stands.</summary>
        public static BridgeEnd NearerEnd((float x, float z) pos, Strip s)
        {
            var (along, total) = Progress(pos, s.Centre);
            return along * 2f <= total ? BridgeEnd.Launch : BridgeEnd.Landing;
        }

        /// <summary>True when the point lies on the strip: within half the deck plus a margin of its centre line.</summary>
        public static bool OnStrip((float x, float z) pos, Strip s, float agentRadius, float margin = OnStripMargin) =>
            s.Centre.Count > 0 && Offset(pos, s.Centre) <= s.Narrowest * 0.5f + agentRadius + margin;

        /// <summary>The flat distance from a point to the centre line.</summary>
        public static float Offset((float x, float z) p, IReadOnlyList<(float x, float y, float z)> centre)
        {
            if (centre.Count == 0) return float.MaxValue;
            if (centre.Count == 1) { float qx = centre[0].x - p.x, qz = centre[0].z - p.z; return (float)Math.Sqrt(qx * qx + qz * qz); }
            float best = float.MaxValue;
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                float ax = centre[i].x, az = centre[i].z, dx = centre[i + 1].x - ax, dz = centre[i + 1].z - az;
                float l2 = dx * dx + dz * dz;
                float t = l2 < 1e-8f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - ax) * dx + (p.z - az) * dz) / l2));
                float px = ax + dx * t - p.x, pz = az + dz * t - p.z;
                best = Math.Min(best, (float)Math.Sqrt(px * px + pz * pz));
            }
            return best;
        }

        /// <summary>Distance of a point along the centre line (m), and the line length.</summary>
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

        private static float Flat((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static string P((float x, float y, float z) p) => "(" + F(p.x) + ", " + F(p.y) + ", " + F(p.z) + ")";

        /// <summary>One line per crossing: kind, size, which bridge, distance and where it landed.</summary>
        public static string CrossLine(string kind, int stage, string bridgeKind, int bridgeId, float meters, (float x, float y, float z) landed) =>
            "Slime crosses a bridge (" + bridgeKind + " #" + bridgeId.ToString(CultureInfo.InvariantCulture) + ") (" + kind + ", stage "
            + stage.ToString(CultureInfo.InvariantCulture) + "): " + F(meters) + " m, landed at " + P(landed);

        public static string OutOfRangeLine(string kind, string bridgeKind, int bridgeId, float meters, float limit, string instead) =>
            "Slime cannot cross a bridge (" + bridgeKind + " #" + bridgeId.ToString(CultureInfo.InvariantCulture) + ") (" + kind + "): "
            + F(meters) + " m, limit " + F(limit) + " m, " + instead;

        public static string NoArcLine(string kind, string bridgeKind, int bridgeId, string why, string instead) =>
            "Slime cannot cross a bridge (" + bridgeKind + " #" + bridgeId.ToString(CultureInfo.InvariantCulture) + ") (" + kind + "): " + why + ", " + instead;

        public static string OffBridgeLine(string kind, string bridgeKind, int bridgeId, BridgeEnd end) =>
            "Slime found on a bridge (" + bridgeKind + " #" + bridgeId.ToString(CultureInfo.InvariantCulture) + ") (" + kind + "): jumping to the "
            + (end == BridgeEnd.Launch ? "near" : "far") + " end";

        public static string BridgeFoundLine(string bridgeKind, int bridgeId, float deck, float span, float narrowest) =>
            "Slime bridge found (" + bridgeKind + " #" + bridgeId.ToString(CultureInfo.InvariantCulture) + "): deck " + F(deck) + " m, jump " + F(span)
            + " m from launch point to landing, narrowest " + F(narrowest) + " m";
    }

    /// <summary>
    /// Retries a bridge crossing on a timer, never per frame. A crossing that cannot start waits RetrySeconds, and after MaxTries
    /// failures the strip is out of reach for the rest of the landing.
    /// </summary>
    public sealed class BridgeRetry
    {
        public const float RetrySeconds = 5f;
        public const int MaxTries = 3;

        private readonly Dictionary<(int, int), (int tries, float next)> _state = new Dictionary<(int, int), (int, float)>();

        /// <summary>True when the strip may be tried now: not given up, and the wait is over.</summary>
        public bool Ready((int, int) key, float now) =>
            !_state.TryGetValue(key, out var st) || (st.tries < MaxTries && now >= st.next);

        public bool GaveUp((int, int) key) => _state.TryGetValue(key, out var st) && st.tries >= MaxTries;

        /// <summary>Records a failed try. True on the try that gives up (log it once).</summary>
        public bool Failed((int, int) key, float now)
        {
            _state.TryGetValue(key, out var st);
            st.tries++;
            st.next = now + RetrySeconds;
            _state[key] = st;
            return st.tries == MaxTries;
        }

        public void Clear() => _state.Clear();
    }
}
