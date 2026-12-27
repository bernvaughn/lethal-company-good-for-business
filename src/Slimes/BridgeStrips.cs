using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>A bridge strip on a route, with what the game says about it.</summary>
    internal sealed class FoundStrip
    {
        public Strip Strip = null!;
        /// <summary>fixed or collapsing.</summary>
        public string Kind = "fixed";
        public bool Fallen;
        public float HalfWidth => Strip.Narrowest * 0.5f;
    }

    /// <summary>
    /// Host only. Finds narrow nav mesh corridors on a route: a bridge or a catwalk with a drop on both sides.
    /// The nav mesh says it is walkable, so slimes treat it as floor, but only along its centre line.
    /// </summary>
    internal static class BridgeStrips
    {
        private const float Step = 0.5f;
        private const float Reach = BridgeStrip.MaxWidth;

        private static int _bridgeLanding = -1;
        private static BridgeTrigger[] _triggers = new BridgeTrigger[0];

        /// <summary>Strips already logged as kept this landing, by their start point (1 m cells).</summary>
        private static readonly HashSet<(int, int)> Kept = new HashSet<(int, int)>();
        private static int _keptLanding = -1;
        private static int _keptCount;
        private static float _keptNarrowest = float.MaxValue;

        public static float AgentRadius()
        {
            try { return NavMesh.GetSettingsByID(0).agentRadius; } catch { return 0.5f; }
        }

        /// <summary>The strips along a 3D nav mesh route, in route order.</summary>
        public static List<FoundStrip> Scan(IReadOnlyList<Vector3> corners, out int droppedDeadEnds) => Scan(corners, out droppedDeadEnds, out _);

        /// <summary>note is a log line when some samples were narrow but no strip was kept, else null.</summary>
        public static List<FoundStrip> Scan(IReadOnlyList<Vector3> corners, out int droppedDeadEnds, out string? note)
        {
            note = null;
            droppedDeadEnds = 0;
            var result = new List<FoundStrip>();
            var round = StartOfRound.Instance;
            if (round == null || corners.Count < 2) return result;
            var samples = new List<StripSample>();
            for (int i = 0; i + 1 < corners.Count; i++)
            {
                var a = corners[i];
                var b = corners[i + 1];
                var d = b - a;
                d.y = 0f;
                float len = d.magnitude;
                if (len < 0.05f) continue;
                d /= len;
                var right = new Vector3(d.z, 0f, -d.x);
                for (float t = 0f; t < len; t += Step)
                {
                    var p = Vector3.Lerp(a, b, t / len);
                    samples.Add(Sample(round, p, right));
                }
            }
            var found = BridgeStrip.Find(samples, out droppedDeadEnds);
            if (found.Count == 0)
            {
                int n = -1;
                for (int k = 0; k < samples.Count; k++)
                    if (samples[k].Width < BridgeStrip.MaxWidth && (n < 0 || samples[k].Width < samples[n].Width)) n = k;
                if (n >= 0)
                {
                    var m = samples[n];
                    note = BridgeStrip.ScanNote("fixed", m.Width, (m.X, m.Y, m.Z), m.DropLeft, m.DropRight, droppedDeadEnds);
                }
            }
            foreach (var s in found) result.Add(Describe(s));
            return result;
        }

        private static StripSample Sample(StartOfRound round, Vector3 p, Vector3 right)
        {
            if (NavMesh.SamplePosition(p, out var onMesh, 1f, NavMesh.AllAreas)) p = new Vector3(p.x, onMesh.position.y, p.z);
            float r = Edge(p, right, out bool dropR, round);
            float l = Edge(p, -right, out bool dropL, round);
            return new StripSample { X = p.x, Y = p.y, Z = p.z, Left = l, Right = r, NX = right.x, NZ = right.z, DropLeft = dropL, DropRight = dropR };
        }

        /// <summary>Distance from the point to the nav mesh edge on one side, and whether there is no floor just beyond it.</summary>
        private static float Edge(Vector3 p, Vector3 dir, out bool drop, StartOfRound round)
        {
            float dist = Reach;
            bool hitEdge = NavMesh.Raycast(p, p + dir * Reach, out var hit, NavMesh.AllAreas);
            if (hitEdge) dist = hit.distance;
            drop = false;
            if (!hitEdge) return dist; // open mesh to the side: not an edge
            float navY = p.y;
            var mask = round.collidersAndRoomMaskAndDefault;
            float? FloorBelow(float offset)
            {
                var q = p + dir * offset;
                var from = new Vector3(q.x, navY + 0.5f, q.z);
                return Physics.Raycast(from, Vector3.down, out var h, 0.5f + SideProbe.DropDepth, mask, QueryTriggerInteraction.Ignore) ? h.point.y : (float?)null;
            }
            drop = SideProbe.Drops(dist, AgentRadius(), FloorBelow, navY, out _);
            return dist;
        }

        private static FoundStrip Describe(Strip s)
        {
            var f = new FoundStrip { Strip = s };
            var round = StartOfRound.Instance;
            if (round != null && _bridgeLanding != SlimeLaunch.LandingId)
            {
                _bridgeLanding = SlimeLaunch.LandingId;
                _triggers = Object.FindObjectsOfType<BridgeTrigger>();
            }
            foreach (var t in _triggers)
            {
                if (t == null) continue;
                var col = t.GetComponent<Collider>();
                if (col == null) continue;
                var bounds = col.bounds;
                bounds.Expand(2f); // 1 m each side
                bool onIt = false;
                foreach (var c in s.Centre)
                    if (bounds.Contains(new Vector3(c.x, bounds.center.y, c.z))) { onIt = true; break; }
                if (!onIt) continue;
                f.Kind = "collapsing";
                if (t.hasBridgeFallen) f.Fallen = true;
            }
            return f;
        }

        /// <summary>Logs the kept strips of a route once per strip per landing, as a count and the narrowest width.</summary>
        public static void NoteKept(IReadOnlyList<FoundStrip> strips, int droppedDeadEnds)
        {
            if (_keptLanding != SlimeLaunch.LandingId) { _keptLanding = SlimeLaunch.LandingId; Kept.Clear(); _keptCount = 0; _keptNarrowest = float.MaxValue; }
            bool added = false;
            foreach (var s in strips)
            {
                var st = s.Strip.Start;
                if (!Kept.Add((Mathf.RoundToInt(st.x), Mathf.RoundToInt(st.z)))) continue;
                _keptCount++;
                _keptNarrowest = Mathf.Min(_keptNarrowest, s.Strip.Narrowest);
                added = true;
            }
            if (added && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeStrip.KeptLine(_keptCount, _keptNarrowest, droppedDeadEnds));
        }
    }
}
