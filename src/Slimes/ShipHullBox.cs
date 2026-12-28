using GameNetcodeStuff;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The ship's footprint in ship-local XZ: every solid collider and mesh of the ship itself (outer deck and ramp included),
    /// never a slime, item, player, enemy or anything spawned at runtime. A box over 60 m is rejected (see HullBoxRules). Built once per landing. A launched slime lands this far from its edge.
    /// </summary>
    public static class ShipHullBox
    {
        private static int _builtFor = int.MinValue;
        private static Transform? _builtShip;
        private static (float x, float z) _min, _max;
        private static float _top, _bottom;
        private static bool _ok;

        public static bool TryGet(StartOfRound round, out (float x, float z) min, out (float x, float z) max)
        {
            min = max = default;
            var ship = round.elevatorTransform;
            if (ship == null) return false;
            int id = SlimeLaunch.LandingId;
            if (_builtFor != id || _builtShip != ship) Build(round, ship, id);
            min = _min; max = _max;
            return _ok;
        }

        /// <summary>The top of the hull box in ship-local y.</summary>
        public static bool TryGetTop(StartOfRound round, out float top)
        {
            top = 0f;
            if (!TryGet(round, out _, out _)) return false;
            top = _top;
            return true;
        }

        /// <summary>The bottom of the hull box in ship-local y. The chain of too-big slimes hangs from here.</summary>
        public static bool TryGetBottom(StartOfRound round, out float bottom)
        {
            bottom = 0f;
            if (!TryGet(round, out _, out _)) return false;
            bottom = _bottom;
            return true;
        }

        /// <summary>Where the box in use came from, and its size. For the log line at the descent start.</summary>
        public static HullSource Source { get; private set; } = HullSource.Default;

        private static bool _hasLast;
        private static (float x, float z) _lastMin, _lastMax;

        /// <summary>True when this collider or renderer is a part of the ship itself, not a runtime child (slime, item, player, furniture bought later).</summary>
        internal static bool IsShipPart(Component c, Transform ship)
        {
            if (c.GetComponentInParent<GrabbableObject>() != null || c.GetComponentInParent<EnemyAI>() != null
                || c.GetComponentInParent<PlayerControllerB>() != null || c.GetComponentInParent<SlimeNetworkSync>() != null
                || c.GetComponentInParent<PlaceableShipObject>() != null || c.GetComponentInParent<AutoParentToShip>() != null
                || c.GetComponentInParent<SlimeLaunch>() != null) return false;
            // Anything with its own network object that is not the ship's was spawned at runtime.
            var net = c.GetComponentInParent<Unity.Netcode.NetworkObject>();
            return net == null || ship.IsChildOf(net.transform);
        }

        private static void Grow(Transform ship, Bounds b, ref bool any, ref Vector3 lo, ref Vector3 hi)
        {
            for (int i = 0; i < 8; i++)
            {
                var c = ship.InverseTransformPoint(new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                if (!any) { lo = hi = c; any = true; continue; }
                lo = Vector3.Min(lo, c);
                hi = Vector3.Max(hi, c);
            }
        }

        private static void Build(StartOfRound round, Transform ship, int id)
        {
            _builtFor = id; _builtShip = ship; _ok = false;
            bool any = false;
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            foreach (var col in ship.GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger || !col.enabled || !IsShipPart(col, ship)) continue;
                Grow(ship, col.bounds, ref any, ref lo, ref hi);
            }
            foreach (var rend in ship.GetComponentsInChildren<MeshRenderer>())
            {
                if (rend == null || !rend.enabled || !IsShipPart(rend, ship)) continue;
                Grow(ship, rend.bounds, ref any, ref lo, ref hi);
            }
            // The room centre, for the built-in default.
            (float x, float z) centre = (0f, 0f);
            if (round.shipInnerRoomBounds != null)
            {
                var c = ship.InverseTransformPoint(round.shipInnerRoomBounds.bounds.center);
                centre = (c.x, c.z);
            }
            var def = HullBoxRules.DefaultAround(centre);
            var src = HullBoxRules.Choose(any, (lo.x, lo.z), (hi.x, hi.z), _hasLast, _lastMin, _lastMax, def.min, def.max, out var min, out var max);
            Source = src;
            if (src != HullSource.Measured && any)
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Ship hull box rejected: measured {hi.x - lo.x:0.0} x {hi.z - lo.z:0.0} m, limit {HullBoxRules.MaxSide:0} m. Using the {(src == HullSource.LastGood ? "last good box" : "built-in default")} ({max.x - min.x:0.0} x {max.z - min.z:0.0} m).");
            if (src == HullSource.Measured) { _hasLast = true; _lastMin = min; _lastMax = max; }
            _min = min; _max = max;
            _top = src == HullSource.Measured ? hi.y : (any ? Mathf.Min(hi.y, lo.y + 30f) : (round.shipInnerRoomBounds != null ? ship.InverseTransformPoint(round.shipInnerRoomBounds.bounds.max).y : 6f));
            _bottom = src == HullSource.Measured ? lo.y : (any ? lo.y : _top - 8f);
            _ok = true;
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship hull box: {max.x - min.x:0.0} x {max.z - min.z:0.0} m, x {min.x:0.0} to {max.x:0.0}, z {min.z:0.0} to {max.z:0.0} ({src}, landing {id})");
        }

        /// <summary>Flat distance in metres from the hull to a world point. 0 inside. Falls back to the ship centre.</summary>
        public static float Distance(StartOfRound round, Vector3 world)
        {
            if (!TryGet(round, out var min, out var max)) return Vector3.Distance(new Vector3(world.x, 0, world.z), new Vector3(round.elevatorTransform.position.x, 0, round.elevatorTransform.position.z));
            var l = round.elevatorTransform.InverseTransformPoint(world);
            return ShipHull.Distance((l.x, l.z), min, max);
        }

        /// <summary>
        /// Like <see cref="Distance"/> but in the descent the ship is still up, so the landed pose is the ship. A spot outside the box
        /// then reads its true distance, not 0.
        /// </summary>
        public static float DistanceLanded(StartOfRound round, Vector3 world)
        {
            if (round.shipHasLanded || !LandedShipPose.HasPose) return Distance(round, world);
            if (!TryGet(round, out var min, out var max)) return Distance(round, world);
            var l = LandedShipPose.ToLocal(round, world);
            return ShipHull.Distance((l.x, l.z), min, max);
        }
    }
}
