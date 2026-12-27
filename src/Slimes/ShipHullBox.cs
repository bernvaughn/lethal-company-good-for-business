using GameNetcodeStuff;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The ship's footprint in ship-local XZ: every solid collider under the ship (outer deck and ramp included),
    /// without items, enemies, players and slimes. Built once per landing. A launched slime lands this far from its edge.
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

        private static void Build(StartOfRound round, Transform ship, int id)
        {
            _builtFor = id; _builtShip = ship; _ok = false;
            bool any = false;
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            foreach (var col in ship.GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger || !col.enabled) continue;
                if (col.GetComponentInParent<GrabbableObject>() != null || col.GetComponentInParent<EnemyAI>() != null
                    || col.GetComponentInParent<PlayerControllerB>() != null || col.GetComponentInParent<SlimeNetworkSync>() != null) continue;
                var b = col.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = ship.InverseTransformPoint(new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    if (!any) { lo = hi = c; any = true; continue; }
                    lo = Vector3.Min(lo, c);
                    hi = Vector3.Max(hi, c);
                }
            }
            if (!any && round.shipInnerRoomBounds != null)
            {
                var b = round.shipInnerRoomBounds.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = ship.InverseTransformPoint(new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    if (!any) { lo = hi = c; any = true; continue; }
                    lo = Vector3.Min(lo, c);
                    hi = Vector3.Max(hi, c);
                }
            }
            if (!any) return;
            _min = (lo.x, lo.z); _max = (hi.x, hi.z); _top = hi.y; _bottom = lo.y; _ok = true;
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship hull box: {hi.x - lo.x:0.0} x {hi.z - lo.z:0.0} m (landing {id})");
        }

        /// <summary>Flat distance in metres from the hull to a world point. 0 inside. Falls back to the ship centre.</summary>
        public static float Distance(StartOfRound round, Vector3 world)
        {
            if (!TryGet(round, out var min, out var max)) return Vector3.Distance(new Vector3(world.x, 0, world.z), new Vector3(round.elevatorTransform.position.x, 0, round.elevatorTransform.position.z));
            var l = round.elevatorTransform.InverseTransformPoint(world);
            return ShipHull.Distance((l.x, l.z), min, max);
        }
    }
}
