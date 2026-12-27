using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The one ship exit in use. Ship-local points and a flat outward normal.</summary>
    internal sealed class ShipExitResult
    {
        public string Source = "";
        public bool Fallback;
        public Vector3 Inside, Threshold, Outside;
        /// <summary>Flat unit vector, ship-local, pointing out of the ship.</summary>
        public Vector3 Normal;
        public float Width, Floor, Top;
        public ShotDoorway Doorway;
        /// <summary>The measured door panel extent across the exit and its top y (ship-local). 0 when the panels are unknown.</summary>
        public float PanelWidth, PanelTop;
        /// <summary>The doorway the shut-door gate guards: the wider of the exit and the panels, plus a pad.</summary>
        public ShotDoorway GateDoorway;

        public string Describe()
            => $"inside {Fmt(Inside)}, threshold {Fmt(Threshold)}, outside {Fmt(Outside)}, normal ({Normal.x:0.00}, {Normal.z:0.00}), width {Width:0.00} m, floor y {Floor:0.00}, top y {Top:0.00}";

        private static string Fmt(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";
    }

    /// <summary>
    /// The single place that knows where the ship's exit is. It gathers candidate points (the game's door and door point, the door panels,
    /// the walk-map crossing, the inner room box), probes each against the real colliders, and picks one by <see cref="ExitPick"/>.
    /// Every slime user reads this and never the game's door object. Found once per ship; every peer finds it, the colliders are the same.
    /// </summary>
    internal static class ShipExit
    {
        private const float Reach = 1.5f;
        private static Transform? _ship;
        private static ShipExitResult? _res;
        private static ExitCrossingResult? _walkSeen;
        private static bool _computing;
        private static Transform? _panels;

        /// <summary>The door panels of the ship, to ignore as solids. Null when there is no door object.</summary>
        public static Transform? Panels => _panels;

        public static ShipExitResult? Get(StartOfRound? round)
        {
            if (round == null || round.elevatorTransform == null || _computing) return _res != null && _ship == round?.elevatorTransform ? _res : null;
            var ship = round.elevatorTransform;
            if (_ship != ship) { _ship = ship; _res = null; _walkSeen = null; }
            if (_res != null && !(_res.Fallback && ShipWalkMap.Exit(round) is ExitCrossingResult w && w != _walkSeen)) return _res;
            _computing = true;
            try { _res = Compute(round, ship) ?? _res; }
            catch (System.Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Ship exit problem: {e.Message}"); }
            finally { _computing = false; }
            return _res;
        }

        public static Vector3 InsideWorld(StartOfRound round) => ToWorld(round, Get(round)?.Inside);
        public static Vector3 ThresholdWorld(StartOfRound round) => ToWorld(round, Get(round)?.Threshold);
        public static Vector3 OutsideWorld(StartOfRound round) => ToWorld(round, Get(round)?.Outside);
        public static bool TryOutsideWorld(StartOfRound? round, out Vector3 p)
        {
            var r = Get(round);
            p = r != null ? round!.elevatorTransform.TransformPoint(r.Outside) : default;
            return r != null;
        }
        public static bool TryThresholdWorld(StartOfRound? round, out Vector3 p)
        {
            var r = Get(round);
            p = r != null ? round!.elevatorTransform.TransformPoint(r.Threshold) : default;
            return r != null;
        }
        public static Vector3 NormalWorld(StartOfRound round)
        {
            var r = Get(round);
            return r != null ? round.elevatorTransform.TransformDirection(r.Normal) : round.elevatorTransform.right;
        }

        /// <summary>The opening width. 0 when no exit is known (then no size is clamped).</summary>
        public static float Width
        {
            get
            {
                var round = StartOfRound.Instance;
                var r = Get(round);
                return r != null ? r.Width : 0f;
            }
        }

        public static ShotDoorway? Doorway(StartOfRound? round) => Get(round)?.Doorway;

        /// <summary>Signed flat distance of a world point from the exit plane: positive outside. 0 when there is no exit.</summary>
        public static float Side(StartOfRound round, Vector3 world)
        {
            var r = Get(round);
            if (r == null) return 0f;
            var l = round.elevatorTransform.InverseTransformPoint(world);
            return (l.x - r.Threshold.x) * r.Normal.x + (l.z - r.Threshold.z) * r.Normal.z;
        }

        private static Vector3 ToWorld(StartOfRound round, Vector3? local)
            => local.HasValue ? round.elevatorTransform.TransformPoint(local.Value) : round.elevatorTransform.position;

        // ---------------------------------------------------------------- finding

        private struct Raw
        {
            public string Source;
            public Vector3 Point;   // ship-local
            public Vector3 Normal;  // ship-local, flat, not yet turned outward
        }

        private static ShipExitResult? Compute(StartOfRound round, Transform ship)
        {
            var door = Object.FindObjectOfType<HangarShipDoor>();
            _panels = door != null && door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            bool hasRoom = round.shipInnerRoomBounds != null;
            var roomLocal = hasRoom ? ship.InverseTransformPoint(round.shipInnerRoomBounds!.bounds.center) : Vector3.zero;
            var roomExt = hasRoom ? round.shipInnerRoomBounds!.bounds.extents : Vector3.zero;
            var roomC = new P3(roomLocal.x, roomLocal.y, roomLocal.z);
            var roomE = new P3(roomExt.x, roomExt.y, roomExt.z);
            var raws = new List<Raw>();
            Vector3? doorLocal = door != null ? ship.InverseTransformPoint(door.transform.position) : (Vector3?)null;
            Vector3? pointLocal = door != null && door.outsideDoorPoint != null ? ship.InverseTransformPoint(door.outsideDoorPoint.position) : (Vector3?)null;

            // The outward hull axis. From the outside door point against the room box; never from the ship origin or the door object.
            Vector3 exitAxis;
            string axisFrom;
            if (pointLocal.HasValue)
            {
                var a = DoorPointExit.SnapAxis(new P3(pointLocal.Value.x, pointLocal.Value.y, pointLocal.Value.z), roomC, roomE);
                exitAxis = new Vector3(a.x, 0f, a.z);
                axisFrom = "outside door point";
            }
            else if (doorLocal.HasValue && door != null)
            {
                var f = ship.InverseTransformDirection(door.transform.forward);
                var a = DoorPointExit.SnapDir(f.x, f.z);
                exitAxis = new Vector3(a.x, 0f, a.z);
                axisFrom = "door object forward";
            }
            else { exitAxis = Vector3.right; axisFrom = "none"; }
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit axis ({axisFrom}): ({exitAxis.x:0}, {exitAxis.z:0}); door point {(pointLocal.HasValue ? Fmt(pointLocal.Value) : "none")}, room centre {Fmt(roomLocal)}, extents {Fmt(roomExt)}.");

            if (doorLocal.HasValue)
            {
                var dn = door!.transform.forward;
                var dl = ship.InverseTransformDirection(dn); dl.y = 0f;
                raws.Add(new Raw { Source = "door object", Point = doorLocal.Value, Normal = dl.sqrMagnitude > 0.01f ? dl.normalized : exitAxis });
            }
            if (pointLocal.HasValue)
            {
                var pt = pointLocal.Value;
                var found = DoorPointExit.Find(new P3(pt.x, pt.y, pt.z), (exitAxis.x, exitAxis.z), DoorPointExit.MaxInward(new P3(pt.x, pt.y, pt.z), (exitAxis.x, exitAxis.z), roomC, roomE),
                    (o, dx, dz) => ShipDoorProbe.NearestSolid(round, ship.TransformPoint(new Vector3(o.X, o.Y, o.Z)), ship.TransformDirection(new Vector3(dx, 0f, dz)).normalized, _panels, out float d) ? d : (float?)null,
                    p => AnySolidAt(round, ship.TransformPoint(new Vector3(p.X, p.Y, p.Z)), 0.2f),
                    p => FloorAt(round, ship, new Vector3(p.X, p.Y, p.Z), pt.y - 0.5f));
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit door-point march: {(found.Found ? $"found threshold ({found.Threshold.X:0.00}, {found.Threshold.Y:0.00}, {found.Threshold.Z:0.00}) width {found.Width:0.00} m" : found.Reason)}.");
                var at = found.Found ? new Vector3(found.Threshold.X, found.Threshold.Y, found.Threshold.Z) : pt - exitAxis * 1f;
                raws.Add(new Raw { Source = "outside door point", Point = at, Normal = exitAxis });
            }
            float panelLat = 0f, panelTopY = 0f;
            Bounds? panelBox = null;
            if (door != null && _panels != null)
            {
                Bounds? pb = null;
                foreach (var r in _panels.GetComponentsInChildren<Renderer>())
                {
                    if (pb == null) pb = r.bounds;
                    else { var b = pb.Value; b.Encapsulate(r.bounds); pb = b; }
                }
                if (pb.HasValue)
                {
                    panelBox = pb;
                    var c = ship.InverseTransformPoint(pb.Value.center);
                    var e = pb.Value.extents;
                    var thin = e.x < e.z ? ship.InverseTransformDirection(Vector3.right) : ship.InverseTransformDirection(Vector3.forward);
                    thin.y = 0f;
                    if (thin.sqrMagnitude > 0.01f)
                    {
                        thin.Normalize();
                        if (Vector3.Dot(thin, exitAxis) < 0f) thin = -thin;
                        raws.Add(new Raw { Source = "door panels", Point = c, Normal = thin });
                    }
                }
            }
            var walk = ShipWalkMap.Exit(round);
            if (walk != null && walk.Found)
                raws.Add(new Raw { Source = ShipWalkMap.HasRoute ? "walk map (landed)" : "walk map", Point = new Vector3(walk.Point.X, walk.Point.Y, walk.Point.Z), Normal = new Vector3(walk.DirX, 0f, walk.DirZ) });
            var basePoint = pointLocal ?? doorLocal;
            if (hasRoom && basePoint.HasValue)
            {
                var c = roomLocal;
                var ex = roomExt;
                var n = exitAxis;
                var bp = basePoint.Value;
                var p = n.x != 0f ? new Vector3(c.x + n.x * ex.x, bp.y, Mathf.Clamp(bp.z, c.z - ex.z, c.z + ex.z))
                                  : new Vector3(Mathf.Clamp(bp.x, c.x - ex.x, c.x + ex.x), bp.y, c.z + n.z * ex.z);
                raws.Add(new Raw { Source = "room box face", Point = p, Normal = n });
            }
            if (raws.Count == 0) return null;

            var list = new List<ExitCandidate>();
            foreach (var raw in raws)
            {
                var n = raw.Normal; n.y = 0f;
                if (n.sqrMagnitude < 0.01f) n = exitAxis;
                n.Normalize();
                if (hasRoom && Vector3.Dot(n, new Vector3(raw.Point.x - roomLocal.x, 0f, raw.Point.z - roomLocal.z)) < 0f) n = -n;
                // A normal always snaps to a hull axis. The raw angle stays on the candidate: a diagonal one is rejected, never a fallback.
                var sn = DoorPointExit.SnapDir(n.x, n.z);
                var axis = new Vector3(sn.x, 0f, sn.z);
                Add(round, ship, list, raw.Source, raw.Point, axis, basePoint, n);
                if (Slide(round, ship, raw.Point, axis, out var slid)) Add(round, ship, list, raw.Source + ", slid", slid, axis, basePoint, n);
            }

            int pick = ExitPick.Choose(list, out var warning);
            foreach (var c in list)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit candidate ({c.Source}): threshold ({c.Threshold.X:0.00}, {c.Threshold.Y:0.00}, {c.Threshold.Z:0.00}), normal ({c.NormalX:0.00}, {c.NormalZ:0.00}), width {c.Width:0.00} m - {(c.Broke ?? "pass")}; jambs at 1 m: {c.Detail ?? "none"}");
            ShipExitResult res;
            if (pick >= 0)
            {
                var ch = list[pick];
                var nrm = new Vector3(ch.NormalX, 0f, ch.NormalZ).normalized;
                res = new ShipExitResult { Source = ch.Source, Fallback = false, Normal = nrm, Floor = ch.Floor, Top = ch.Top };
                res.Width = ch.Width > 0f ? ch.Width : ExitRules.DefaultHalfWidth * 2f;
                res.Threshold = new Vector3(ch.Threshold.X, ch.Floor, ch.Threshold.Z);
            }
            else
            {
                if (!pointLocal.HasValue)
                {
                    GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] No ship exit candidate passed and there is no outside door point; no ship exit.");
                    return null;
                }
                // Never the door object or the ship origin: the outside door point, the snapped axis and a default width.
                var pt = pointLocal.Value;
                var (thr, w) = DoorPointExit.Fallback(new P3(pt.x, pt.y, pt.z), (exitAxis.x, exitAxis.z));
                float fl = FloorAt(round, ship, pt, pt.y - 0.5f);
                res = new ShipExitResult { Source = "outside door point", Fallback = true, Normal = exitAxis, Floor = fl, Top = fl + 2.4f, Width = w };
                res.Threshold = new Vector3(thr.X, fl, thr.Z);
            }
            var nm = res.Normal;
            res.Inside = res.Threshold - nm * Reach;
            var outside = res.Threshold + nm * Reach;
            outside.y = FloorAt(round, ship, outside, res.Floor);
            res.Outside = outside;
            res.Doorway = new ShotDoorway(new P3(res.Threshold.x, res.Floor + 1f, res.Threshold.z), nm.x, nm.z, res.Width * 0.5f, res.Floor, Mathf.Max(res.Top, res.Floor + 2f));
            if (panelBox.HasValue)
            {
                // Measure the real opening from the panel renderers: the extent across the exit, and the top.
                var bx = panelBox.Value;
                float lo = float.MaxValue, hi = float.MinValue, top = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    var corner = ship.InverseTransformPoint(new Vector3(
                        (i & 1) == 0 ? bx.min.x : bx.max.x, (i & 2) == 0 ? bx.min.y : bx.max.y, (i & 4) == 0 ? bx.min.z : bx.max.z));
                    float lat = corner.x * -nm.z + corner.z * nm.x;
                    lo = Mathf.Min(lo, lat); hi = Mathf.Max(hi, lat); top = Mathf.Max(top, corner.y);
                }
                panelLat = hi - lo;
                panelTopY = top;
            }
            res.PanelWidth = panelLat;
            res.PanelTop = panelTopY;
            res.GateDoorway = DoorGate.GateDoorway(res.Doorway, res.PanelWidth, res.PanelTop);
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship door gate: exit width {res.Width:0.00} m, door panel width {res.PanelWidth:0.00} m, gate width {res.GateDoorway.HalfWidth * 2f:0.00} m, gate top y {res.GateDoorway.Top:0.00}.");
            _walkSeen = walk;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit chosen ({res.Source}{(res.Fallback ? ", fallback" : "")}): {res.Describe()}.");
            if (warning != null) GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] {warning}");
            return res;
        }

        private static string Fmt(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";

        private static int Mask(StartOfRound round) => round.collidersAndRoomMaskAndDefault;

        private static string Hit(StartOfRound round, Vector3 from, Vector3 dir)
        {
            float best = float.MaxValue;
            string name = "nothing";
            foreach (var h in Physics.RaycastAll(from, dir, 4f, Mask(round), QueryTriggerInteraction.Ignore))
            {
                if (!Solid(h.collider) || h.distance < 0.05f || h.distance >= best) continue;
                best = h.distance;
                name = $"'{h.collider.name}' layer {LayerMask.LayerToName(h.collider.gameObject.layer)} at {h.distance:0.00} m";
            }
            return name;
        }

        private static bool Solid(Collider c) => !c.isTrigger && !(_panels != null && c.transform.IsChildOf(_panels));

        private static bool AnySolidAt(StartOfRound round, Vector3 world, float radius)
        {
            foreach (var c in Physics.OverlapSphere(world, radius, Mask(round), QueryTriggerInteraction.Ignore))
                if (Solid(c)) return true;
            return false;
        }

        private static float FloorAt(StartOfRound round, Transform ship, Vector3 local, float fallback)
        {
            var o = ship.TransformPoint(new Vector3(local.x, fallback + 1f, local.z));
            float best = float.MaxValue;
            float y = fallback;
            foreach (var h in Physics.RaycastAll(o, Vector3.down, 4f, Mask(round), QueryTriggerInteraction.Ignore))
            {
                if (!Solid(h.collider) || h.normal.y < 0.7f || h.distance >= best) continue;
                best = h.distance;
                y = ship.InverseTransformPoint(h.point).y;
            }
            return y;
        }

        /// <summary>The widest clear gap along the wall within 2.5 m of the point, with solid at both ends. False when none.</summary>
        private static bool Slide(StartOfRound round, Transform ship, Vector3 point, Vector3 normal, out Vector3 centre)
        {
            centre = default;
            var lateral = new Vector3(-normal.z, 0f, normal.x);
            float floor = FloorAt(round, ship, point, point.y - 0.5f);
            const float step = 0.25f, span = 2.5f;
            int n = Mathf.RoundToInt(span / step);
            var free = new bool[2 * n + 1];
            for (int i = -n; i <= n; i++)
            {
                bool f = true;
                foreach (float h in new[] { 0.5f, 1f, 1.5f })
                    if (AnySolidAt(round, ship.TransformPoint(new Vector3(point.x, floor + h, point.z) + lateral * (i * step)), 0.15f)) { f = false; break; }
                free[i + n] = f;
            }
            int bestLen = 0, bestStart = -1;
            for (int i = 1; i < free.Length - 1; i++)
            {
                if (!free[i] || free[i - 1]) continue;
                int j = i;
                while (j < free.Length && free[j]) j++;
                if (j >= free.Length) break;     // runs into the end: no jamb on that side
                if (j - i > bestLen) { bestLen = j - i; bestStart = i; }
            }
            if (bestStart < 0) return false;
            float mid = ((bestStart + bestLen - 1) * 0.5f - n) * step;
            centre = new Vector3(point.x, floor, point.z) + lateral * mid;
            return true;
        }

        private static void Add(StartOfRound round, Transform ship, List<ExitCandidate> list, string source, Vector3 point, Vector3 normal, Vector3? doorLocal, Vector3 rawNormal)
        {
            var lateral = new Vector3(-normal.z, 0f, normal.x);
            float floor = FloorAt(round, ship, point, point.y - 0.5f);
            var c = new ExitCandidate
            {
                Source = source,
                NormalX = normal.x, NormalZ = normal.z,
                RawNormalX = rawNormal.x, RawNormalZ = rawNormal.z,
                Floor = floor,
                DoorDistance = doorLocal.HasValue ? Mathf.Sqrt((point.x - doorLocal.Value.x) * (point.x - doorLocal.Value.x) + (point.z - doorLocal.Value.z) * (point.z - doorLocal.Value.z)) : 0f,
            };
            var thr = new Vector3(point.x, floor, point.z);
            c.InWall = AnySolidAt(round, ship.TransformPoint(thr + Vector3.up), 0.2f);
            if (!c.InWall)
            {
                // The jambs: the narrowest gap of three heights. The threshold moves to the middle of that gap.
                var jambs = new List<(float, float)>();
                float anyL = -1f, anyR = -1f;
                var lw = ship.TransformDirection(lateral).normalized;
                foreach (float h in new[] { 0.5f, 1f, 1.5f })
                {
                    var o = ship.TransformPoint(thr + Vector3.up * h);
                    bool hl = ShipDoorProbe.NearestSolid(round, o, -lw, _panels, out float l);
                    bool hr = ShipDoorProbe.NearestSolid(round, o, lw, _panels, out float r);
                    if (h == 1f)
                    {
                        var oo = ship.TransformPoint(thr + Vector3.up * h);
                        c.Detail = $"left {Hit(round, oo, -lw)}, right {Hit(round, oo, lw)}";
                    }
                    if (hl) anyL = anyL < 0f ? l : Mathf.Min(anyL, l);
                    if (hr) anyR = anyR < 0f ? r : Mathf.Min(anyR, r);
                    if (hl && hr) jambs.Add((l, r));
                }
                if (ExitRules.Narrowest(jambs, out float gap, out float offset))
                {
                    thr += lateral * offset;
                    c.JambLeft = c.JambRight = gap * 0.5f;
                }
                else
                {
                    if (anyL >= 0f) c.JambLeft = anyL;
                    if (anyR >= 0f) c.JambRight = anyR;
                }
                // Clear from inside to outside through the threshold, at three heights.
                foreach (float h in new[] { 0.5f, 1f, 1.5f })
                {
                    var a = ship.TransformPoint(thr - normal * 1f + Vector3.up * h);
                    var b = ship.TransformPoint(thr + normal * 1f + Vector3.up * h);
                    var d = b - a;
                    float best = float.MaxValue;
                    foreach (var hit in Physics.RaycastAll(a, d.normalized, d.magnitude, Mask(round), QueryTriggerInteraction.Ignore))
                    {
                        if (!Solid(hit.collider) || hit.distance >= best) continue;
                        best = hit.distance;
                        var pl = ship.InverseTransformPoint(hit.point);
                        c.Blocker = $"hit '{hit.collider.name}' layer {LayerMask.LayerToName(hit.collider.gameObject.layer)} at ({pl.x:0.00}, {pl.y:0.00}, {pl.z:0.00})";
                    }
                    if (c.Blocker != null) break;
                }
                // The header: the lowest solid above either jamb.
                float half = Mathf.Max(0.1f, c.Width * 0.5f - 0.15f);
                float lowest = float.MaxValue;
                foreach (float side in new[] { -1f, 1f })
                {
                    var o = ship.TransformPoint(thr + Vector3.up + lateral * (side * half));
                    foreach (var hit in Physics.RaycastAll(o, Vector3.up, 4f, Mask(round), QueryTriggerInteraction.Ignore))
                        if (Solid(hit.collider)) lowest = Mathf.Min(lowest, hit.distance);
                }
                c.Top = lowest < float.MaxValue ? floor + 1f + lowest : floor + 2.4f;
            }
            else c.Top = floor + 2.4f;
            c.Threshold = new P3(thr.x, floor, thr.z);
            list.Add(c);
        }
    }

    /// <summary>Ray measuring shared by the exit finder. The nearest solid along a ray, ignoring triggers and the door panels.</summary>
    internal static class ShipDoorProbe
    {
        private const float MaxReach = 8f;

        public static bool NearestSolid(StartOfRound round, Vector3 from, Vector3 dir, Transform? panels, out float distance)
        {
            distance = 0f;
            var hits = Physics.RaycastAll(from, dir, MaxReach, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.isTrigger || (panels != null && h.collider.transform.IsChildOf(panels))) continue;
                if (h.distance < 0.05f) continue;
                if (h.distance < best) best = h.distance;
            }
            if (best >= float.MaxValue) return false;
            distance = best;
            return true;
        }
    }
}
