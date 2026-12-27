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
        public const float EntranceMeters = 3f;
        private static readonly List<(float x, float z, string name)> Entrances = new List<(float, float, string)>();
        private static int _builtId = int.MinValue;
        private static bool _builtLanded;

        public static bool Blocks(Vector3 p, float radius)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            Ensure(round);
            return Boxes.Blocks((p.x, p.z), radius);
        }

        /// <summary>True within <see cref="EntranceMeters"/> of an entrance of another mod's structure.</summary>
        public static bool NearEntrance(float x, float z)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            Ensure(round);
            foreach (var e in Entrances)
            {
                float dx = e.x - x, dz = e.z - z;
                if (dx * dx + dz * dz < EntranceMeters * EntranceMeters) return true;
            }
            return false;
        }

        /// <summary>Rebuilds when the landing changed, or once more after touchdown.</summary>
        public static void Ensure(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            bool landed = round.shipHasLanded;
            if (_builtId == id && (_builtLanded || !landed)) return;
            _builtId = id; _builtLanded = landed;
            Boxes.Clear();
            Entrances.Clear();
            try { Build(round); }
            catch (System.Exception ex) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not scan for other mods' structures ({ex.GetType().Name}: {ex.Message})."); }
        }

        private static void Build(StartOfRound round)
        {
            var names = new StringBuilder();
            var cb = CasinoWatch.Bounds;
            if (cb.HasValue)
            {
                // The footprint is the building's solid colliders. The wide trigger and hall box only stands in when it has none.
                var fp = CasinoWatch.SolidBounds ?? cb.Value;
                Boxes.Add(fp.center.x, fp.center.z, fp.extents.x, fp.extents.z);
                names.Append($"casino ({fp.center.x:0}, {fp.center.z:0}) {fp.size.x:0} x {fp.size.z:0}; ");
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Keep-out: casino footprint at ({fp.center.x:0}, {fp.center.z:0}), {fp.size.x:0} x {fp.size.z:0} m ({(CasinoWatch.SolidBounds.HasValue ? "solid colliders" : "trigger and hall box")}), no landing spots inside.");
                var ent = CasinoWatch.EntrancePoint(round.elevatorTransform != null ? round.elevatorTransform.position : Vector3.zero);
                if (ent.HasValue)
                {
                    Entrances.Add((ent.Value.x, ent.Value.z, "casino"));
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Keep-out: casino entrance at ({ent.Value.x:0}, {ent.Value.z:0}), {EntranceMeters:0} m.");
                }
            }
            var ship = round.elevatorTransform;
            var centre = round.shipLandingPosition != null ? round.shipLandingPosition.position : (ship != null ? ship.position : Vector3.zero);
            var cfg = GoodForBusinessPlugin.ModConfig;
            float reach = Mathf.Max(cfg.TooBigLaunchMaxMeters.Value, Mathf.Max(cfg.LaunchMaxMeters.Value, 40f)) + 20f;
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
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Keep-out: footprint of {kv.Key.name} at ({b.center.x:0}, {b.center.z:0}), {b.size.x:0} x {b.size.z:0} m, no landing spots inside.");
            }
            if (Boxes.Count > 0)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Other mods' structures near the ship: {Boxes.Count} ({names.ToString().TrimEnd(' ', ';')})");
        }
    }
}
