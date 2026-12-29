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
        /// <summary>The order the landing found it in (1, 2, ...). Zero before it is registered.</summary>
        public int Id;
        public (int x, int z) Cell => (Mathf.RoundToInt(Strip.Start.x), Mathf.RoundToInt(Strip.Start.z));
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

        /// <summary>Every strip found this landing, by its start point (1 m cells). A slime that stands on one is jumped off it.</summary>
        private static readonly Dictionary<(int, int), FoundStrip> Known = new Dictionary<(int, int), FoundStrip>();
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
            CheckCache();
            _scans++;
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
            if (found.Count == 0)
                foreach (var sm in samples) if (sm.Width < BridgeStrip.MaxWidth) _narrowestUnkept = Mathf.Min(_narrowestUnkept, sm.Width);
            foreach (var s in found) result.Add(Describe(s));
            return result;
        }

        private struct EdgeRead { public float Left, Right; public bool DropLeft, DropRight; }

        // One landing-wide cache: a place (0.5 m, 1 m high, 16 directions) is read once per walk map build, however many slimes scan a route over it.
        private static readonly Dictionary<(int, int, int, int), EdgeRead> Cache = new Dictionary<(int, int, int, int), EdgeRead>();
        private static int _cacheLanding = -1, _cacheBuild = -1;
        private static int _scans, _probed, _cached;
        private static float _narrowestUnkept = float.MaxValue;
        private static bool _noteLogged;

        private static void CheckCache()
        {
            int landing = SlimeLaunch.LandingId, build = ShipWalkMap.BuildId;
            if (_cacheLanding == landing && _cacheBuild == build) return;
            FlushSummary();
            _cacheLanding = landing; _cacheBuild = build;
            Cache.Clear();
            _scans = _probed = _cached = 0;
            _narrowestUnkept = float.MaxValue;
            _noteLogged = false;
        }

        /// <summary>Logs the bridge scan of this walk map build once, then forgets it. Called when the ship leaves and when a new map is due.</summary>
        public static void FlushSummary()
        {
            if (_scans > 0 && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Bridge scan: {_scans} route(s), {_probed} place(s) probed, {_cached} read from the cache, {_keptCount} strip(s) kept, narrowest unkept {(_narrowestUnkept < float.MaxValue ? _narrowestUnkept.ToString("0.0") + " m" : "none")}.");
            _scans = 0;
        }

        /// <summary>Logs a scan note (narrow samples but no strip) once per walk map build.</summary>
        public static void NoteScan(string? note)
        {
            CheckCache();
            if (note == null || _noteLogged || !GoodForBusinessPlugin.ModConfig.DebugLogging.Value) return;
            _noteLogged = true;
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + note);
        }

        private static StripSample Sample(StartOfRound round, Vector3 p, Vector3 right)
        {
            if (NavMesh.SamplePosition(p, out var onMesh, 1f, NavMesh.AllAreas)) p = new Vector3(p.x, onMesh.position.y, p.z);
            int bin = Mathf.RoundToInt(Mathf.Atan2(right.z, right.x) / (Mathf.PI / 8f)) & 15;
            var key = (Mathf.RoundToInt(p.x / Step), Mathf.RoundToInt(p.z / Step), Mathf.RoundToInt(p.y), bin);
            if (!Cache.TryGetValue(key, out var e))
            {
                _probed++;
                // Both widths first. A place wider than a bridge can be needs no drop probe: the drops only count in a narrow strip.
                float r = Edge(p, right, out bool hitR);
                float l = Edge(p, -right, out bool hitL);
                e = new EdgeRead { Left = l, Right = r };
                if (r + l < BridgeStrip.MaxWidth)
                {
                    e.DropRight = hitR && Drops(p, right, r, round);
                    e.DropLeft = hitL && Drops(p, -right, l, round);
                }
                Cache[key] = e;
            }
            else _cached++;
            return new StripSample { X = p.x, Y = p.y, Z = p.z, Left = e.Left, Right = e.Right, NX = right.x, NZ = right.z, DropLeft = e.DropLeft, DropRight = e.DropRight };
        }

        /// <summary>Distance from the point to the nav mesh edge on one side. The full reach when the mesh is open to that side.</summary>
        private static float Edge(Vector3 p, Vector3 dir, out bool hitEdge)
        {
            hitEdge = NavMesh.Raycast(p, p + dir * Reach, out var hit, NavMesh.AllAreas);
            return hitEdge ? hit.distance : Reach;
        }

        /// <summary>True when there is no floor just past the nav mesh edge.</summary>
        private static bool Drops(Vector3 p, Vector3 dir, float dist, StartOfRound round)
        {
            float navY = p.y;
            var mask = round.collidersAndRoomMaskAndDefault;
            float? FloorBelow(float offset)
            {
                var q = p + dir * offset;
                var from = new Vector3(q.x, navY + 0.5f, q.z);
                return Physics.Raycast(from, Vector3.down, out var h, 0.5f + SideProbe.DropDepth, mask, QueryTriggerInteraction.Ignore) ? h.point.y : (float?)null;
            }
            return SideProbe.Drops(dist, AgentRadius(), FloorBelow, navY, out _);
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

        /// <summary>
        /// Registers the strips of a route. A new strip gets the next id and one log line with its lengths (always, not only with debug
        /// logging), so a play log gives the bridge lengths of the moon. The registered strip object replaces the scanned one.
        /// </summary>
        public static void NoteKept(List<FoundStrip> strips, int droppedDeadEnds, float bodyRadius)
        {
            if (_keptLanding != SlimeLaunch.LandingId) { _keptLanding = SlimeLaunch.LandingId; Known.Clear(); _keptCount = 0; _keptNarrowest = float.MaxValue; }
            bool added = false;
            for (int i = 0; i < strips.Count; i++)
            {
                var s = strips[i];
                if (Known.TryGetValue(s.Cell, out var old)) { s.Id = old.Id; Known[s.Cell] = s; continue; }
                s.Id = Known.Count + 1;
                Known[s.Cell] = s;
                _keptCount++;
                _keptNarrowest = Mathf.Min(_keptNarrowest, s.Strip.Narrowest);
                added = true;
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeJump.BridgeFoundLine(s.Kind, s.Id, BridgeJump.Deck(s.Strip), BridgeJump.Span(s.Strip, bodyRadius), s.Strip.Narrowest));
            }
            if (added && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeStrip.KeptLine(_keptCount, _keptNarrowest, droppedDeadEnds));
        }

        /// <summary>A strip found this landing that the point stands on, or null.</summary>
        public static FoundStrip? On(Vector3 pos)
        {
            if (_keptLanding != SlimeLaunch.LandingId) return null;
            float agent = AgentRadius();
            foreach (var f in Known.Values)
                if (BridgeJump.OnStrip((pos.x, pos.z), f.Strip, agent) && Mathf.Abs(pos.y - NearestY(f.Strip, pos)) < 2.5f) return f;
            return null;
        }

        private static float NearestY(Strip s, Vector3 pos)
        {
            float best = float.MaxValue, y = pos.y;
            foreach (var c in s.Centre)
            {
                float dx = c.x - pos.x, dz = c.z - pos.z, d = dx * dx + dz * dz;
                if (d < best) { best = d; y = c.y; }
            }
            return y;
        }

        /// <summary>True when a point (flat) lies on any known strip. Hop goals use it to keep off decks.</summary>
        public static bool IsOnAny(Vector3 p)
        {
            if (_keptLanding != SlimeLaunch.LandingId) return false;
            float agent = AgentRadius();
            foreach (var f in Known.Values)
                if (BridgeJump.OnStrip((p.x, p.z), f.Strip, agent)) return true;
            return false;
        }
    }
}
