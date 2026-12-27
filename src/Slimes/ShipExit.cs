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
            var roomLocal = round.shipInnerRoomBounds != null ? ship.InverseTransformPoint(round.shipInnerRoomBounds.bounds.center) : Vector3.zero;
            bool hasRoom = round.shipInnerRoomBounds != null;
            var raws = new List<Raw>();
            Vector3? doorLocal = null;
            Vector3 doorNormal = Vector3.right;
            if (door != null)
            {
                doorLocal = ship.InverseTransformPoint(door.transform.position);
                var n = door.outsideDoorPoint != null ? ship.InverseTransformPoint(door.outsideDoorPoint.position) - doorLocal.Value : ship.InverseTransformDirection(door.transform.forward);
                n.y = 0f;
                if (n.sqrMagnitude < 0.01f) n = ship.InverseTransformDirection(door.transform.forward);
                n.y = 0f;
                if (n.sqrMagnitude < 0.01f) n = Vector3.right;
                doorNormal = n.normalized;
                raws.Add(new Raw { Source = "door object", Point = doorLocal.Value, Normal = doorNormal });
                if (door.outsideDoorPoint != null)
                    raws.Add(new Raw { Source = "outside door point", Point = ship.InverseTransformPoint(door.outsideDoorPoint.position) - doorNormal * 1f, Normal = doorNormal });
                if (_panels != null)
                {
                    Bounds? pb = null;
                    foreach (var r in _panels.GetComponentsInChildren<Renderer>())
                    {
                        if (pb == null) pb = r.bounds;
                        else { var b = pb.Value; b.Encapsulate(r.bounds); pb = b; }
                    }
                    if (pb.HasValue)
                    {
                        var c = ship.InverseTransformPoint(pb.Value.center);
                        var e = pb.Value.extents;
                        var thin = e.x < e.z ? ship.InverseTransformDirection(Vector3.right) : ship.InverseTransformDirection(Vector3.forward);
                        thin.y = 0f;
                        if (thin.sqrMagnitude > 0.01f)
                        {
                            thin.Normalize();
                            if (Vector3.Dot(thin, doorNormal) < 0f) thin = -thin;
                            raws.Add(new Raw { Source = "door panels", Point = c, Normal = thin });
                        }
                    }
                }
            }
            var walk = ShipWalkMap.Exit(round);
            if (walk != null && walk.Found)
                raws.Add(new Raw { Source = ShipWalkMap.HasRoute ? "walk map (landed)" : "walk map", Point = new Vector3(walk.Point.X, walk.Point.Y, walk.Point.Z), Normal = new Vector3(walk.DirX, 0f, walk.DirZ) });
            if (hasRoom && doorLocal.HasValue)
            {
                var b = round.shipInnerRoomBounds!.bounds;
                var c = ship.InverseTransformPoint(b.center);
                var ex = b.extents;
                var d = doorLocal.Value - c;
                // The face of the room box nearest the door object.
                float dx = ex.x - Mathf.Abs(d.x), dz = ex.z - Mathf.Abs(d.z);
                Vector3 n = Mathf.Abs(dx) < Mathf.Abs(dz) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
                var p = n.x != 0f ? new Vector3(c.x + n.x * ex.x, doorLocal.Value.y, Mathf.Clamp(doorLocal.Value.z, c.z - ex.z, c.z + ex.z))
                                  : new Vector3(Mathf.Clamp(doorLocal.Value.x, c.x - ex.x, c.x + ex.x), doorLocal.Value.y, c.z + n.z * ex.z);
                raws.Add(new Raw { Source = "room box face", Point = p, Normal = n });
            }
            if (raws.Count == 0) return null;

            var list = new List<ExitCandidate>();
            foreach (var raw in raws)
            {
                var n = raw.Normal; n.y = 0f;
                if (n.sqrMagnitude < 0.01f) n = doorNormal;
                n.Normalize();
                if (hasRoom && Vector3.Dot(n, new Vector3(raw.Point.x - roomLocal.x, 0f, raw.Point.z - roomLocal.z)) < 0f) n = -n;
                Add(round, ship, list, raw.Source, raw.Point, n, doorLocal);
                // The same point against the nearest hull axis, slid along the wall to the real gap.
                var axis = Mathf.Abs(n.x) >= Mathf.Abs(n.z) ? new Vector3(Mathf.Sign(n.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(n.z));
                if (Slide(round, ship, raw.Point, axis, out var slid)) Add(round, ship, list, raw.Source + ", slid", slid, axis, doorLocal);
            }

            int pick = ExitPick.Choose(list, out var warning);
            if (pick < 0) return null;
            foreach (var c in list)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit candidate ({c.Source}): threshold ({c.Threshold.X:0.00}, {c.Threshold.Y:0.00}, {c.Threshold.Z:0.00}), normal ({c.NormalX:0.00}, {c.NormalZ:0.00}), width {c.Width:0.00} m - {(c.Broke ?? "pass")}");
            var ch = list[pick];
            var nrm = new Vector3(ch.NormalX, 0f, ch.NormalZ).normalized;
            var res = new ShipExitResult { Source = ch.Source, Fallback = !ch.Ok, Normal = nrm, Floor = ch.Floor, Top = ch.Top };
            float width = ch.Width > 0f ? ch.Width : ExitRules.DefaultHalfWidth * 2f;
            res.Width = width;
            res.Threshold = new Vector3(ch.Threshold.X, ch.Floor, ch.Threshold.Z);
            res.Inside = res.Threshold - nrm * Reach;
            var outside = res.Threshold + nrm * Reach;
            outside.y = FloorAt(round, ship, outside, ch.Floor);
            res.Outside = outside;
            res.Doorway = new ShotDoorway(new P3(res.Threshold.x, ch.Floor + 1f, res.Threshold.z), nrm.x, nrm.z, width * 0.5f, ch.Floor, Mathf.Max(ch.Top, ch.Floor + 2f));
            _walkSeen = walk;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit chosen ({res.Source}{(res.Fallback ? ", fallback" : "")}): {res.Describe()}.");
            if (warning != null) GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] {warning}");
            return res;
        }

        private static int Mask(StartOfRound round) => round.collidersAndRoomMaskAndDefault;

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
            float floor = FloorAt(round, ship, point, point.y - 1f);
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

        private static void Add(StartOfRound round, Transform ship, List<ExitCandidate> list, string source, Vector3 point, Vector3 normal, Vector3? doorLocal)
        {
            var lateral = new Vector3(-normal.z, 0f, normal.x);
            float floor = FloorAt(round, ship, point, point.y - 1f);
            var c = new ExitCandidate
            {
                Source = source,
                NormalX = normal.x, NormalZ = normal.z,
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
