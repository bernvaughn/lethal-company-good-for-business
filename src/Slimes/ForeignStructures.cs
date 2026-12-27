using System.Collections.Generic;
using System.Text;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Large structures other mods build near the ship at run time (the Lethal Casino hall on the Company moon).
    /// Launch spots keep clear of them. Built once per landing, and again after touchdown. The casino bounds are exact; the collider scan
    /// is best effort: big solid colliders outside the level's own scene.
    /// </summary>
    public static class ForeignStructures
    {
        private const float MinSide = 6f;
        private static readonly StructureKeepOut Boxes = new StructureKeepOut();
        private static int _builtId = int.MinValue;
        private static bool _builtLanded;

        public static bool Blocks(Vector3 p, float radius)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            Ensure(round);
            return Boxes.Blocks((p.x, p.z), radius);
        }

        /// <summary>Rebuilds when the landing changed, or once more after touchdown.</summary>
        public static void Ensure(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            bool landed = round.shipHasLanded;
            if (_builtId == id && (_builtLanded || !landed)) return;
            _builtId = id; _builtLanded = landed;
            Boxes.Clear();
            try { Build(round); }
            catch (System.Exception ex) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not scan for other mods' structures ({ex.GetType().Name}: {ex.Message})."); }
        }

        private static void Build(StartOfRound round)
        {
            var names = new StringBuilder();
            var cb = CasinoWatch.Bounds;
            if (cb.HasValue)
            {
                Boxes.Add(cb.Value.center.x, cb.Value.center.z, cb.Value.extents.x, cb.Value.extents.z);
                names.Append($"casino ({cb.Value.center.x:0}, {cb.Value.center.z:0}) {cb.Value.size.x:0} x {cb.Value.size.z:0}; ");
            }
            var ship = round.elevatorTransform;
            var centre = round.shipLandingPosition != null ? round.shipLandingPosition.position : (ship != null ? ship.position : Vector3.zero);
            var cfg = GoodForBusinessPlugin.ModConfig;
            float reach = Mathf.Max(cfg.TooBigLandingMeters.Value, Mathf.Max(cfg.LaunchMaxMeters.Value, 40f)) + 20f;
            string level = round.currentLevel != null ? round.currentLevel.sceneName : "";
            var byRoot = new Dictionary<Transform, Bounds>();
            foreach (var col in Physics.OverlapSphere(centre, reach, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                if (col == null || col.isTrigger) continue;
                if (ship != null && col.transform.IsChildOf(ship)) continue;
                if (col.GetComponentInParent<GrabbableObject>() != null || col.GetComponentInParent<EnemyAI>() != null
                    || col.GetComponentInParent<PlayerControllerB>() != null || col.GetComponentInParent<SlimeNetworkSync>() != null) continue;
                var scene = col.gameObject.scene;
                if (!scene.IsValid() || scene.name == level || scene.name == "SampleSceneRelay") continue;
                var root = col.transform.root;
                if (byRoot.TryGetValue(root, out var b)) { b.Encapsulate(col.bounds); byRoot[root] = b; } else byRoot[root] = col.bounds;
            }
            foreach (var kv in byRoot)
            {
                var b = kv.Value;
                if (b.size.x < MinSide && b.size.z < MinSide) continue;
                if (cb.HasValue && cb.Value.Intersects(b)) continue; // the casino box covers it
                Boxes.Add(b.center.x, b.center.z, b.extents.x, b.extents.z);
                names.Append($"{kv.Key.name} ({b.center.x:0}, {b.center.z:0}) {b.size.x:0} x {b.size.z:0}; ");
            }
            if (Boxes.Count > 0)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Other mods' structures near the ship: {Boxes.Count} ({names.ToString().TrimEnd(' ', ';')})");
        }
    }
}
