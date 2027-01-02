using System.Collections.Generic;
using System.Text;
using UnityEngine.SceneManagement;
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
        private static StructureKeepOut Boxes = new StructureKeepOut();
        private const int ChunkSize = 64;
        private static SliceRunner? _job;
        /// <summary>Counted work for the log and the benchmark: colliders looked at in the longest step, and full scans run.</summary>
        public static int LongestChunk { get; private set; }
        public static int Scans { get; private set; }
        public const float EntranceMeters = CasinoWatch.EntranceMeters;
        private static int _builtId = int.MinValue;
        private static bool _builtLanded;

        /// <summary>True inside a structure's footprint, or within the entrance zone of its door (plus the radius).</summary>
        public static bool Blocks(Vector3 p, float radius)
        {
            var round = StartOfRound.Instance;
            if (round == null) return false;
            Ensure(round);
            if (Boxes.Blocks((p.x, p.z), radius)) return true;
            float reach = EntranceMeters + radius;
            var door = CasinoWatch.KnownDoor;
            if (door == null) return false;
            float dx = door.Center.x - p.x, dz = door.Center.z - p.z;
            return dx * dx + dz * dz < reach * reach;
        }

        /// <summary>True while a sliced scan runs. The old boxes stay live until the new set is complete.</summary>
        public static bool Pending => _job != null;

        private static bool Due(StartOfRound round)
        {
            int id = SlimeLaunch.LandingId;
            return !(_builtId == id && (_builtLanded || !round.shipHasLanded));
        }

        /// <summary>Starts a sliced scan when one is due. Does no scan work itself.</summary>
        public static void Request(StartOfRound round)
        {
            if (_job != null && _builtId != SlimeLaunch.LandingId) _job = null; // a new landing: the old scan is of no use
            if (_job != null || !Due(round)) return;
            _builtId = SlimeLaunch.LandingId; _builtLanded = round.shipHasLanded;
            _job = new SliceRunner(Steps(round));
        }

        /// <summary>Runs the scan for this frame within the shared budget. Commits the new boxes when it ends.</summary>
        public static void Pump()
        {
            var job = _job;
            if (job == null) return;
            SliceTime.Run(job, SliceTime.Structures);
            if (job.Done) Finish(job);
        }

        private static void Finish(SliceRunner job)
        {
            _job = null;
            if (job.Error != null) ModLog.WarnEvery($"Could not scan for other mods' structures ({job.Error.GetType().Name}: {job.Error.Message}).");
        }

        /// <summary>Rebuilds when the landing changed, or once more after touchdown. Runs a pending scan to its end at once: the result is the same as the sliced one.</summary>
        public static void Ensure(StartOfRound round)
        {
            Request(round);
            var job = _job;
            if (job == null) return;
            while (!job.Done) job.Pump(SliceTime.NowMs, double.MaxValue);
            Finish(job);
        }

        private static System.Collections.IEnumerator Steps(StartOfRound round)
        {
            Scans++;
            var next = new StructureKeepOut();
            var names = new StringBuilder();
            var cb = CasinoWatch.Bounds;
            if (cb.HasValue)
            {
                // The footprint is the building's solid colliders. The wide trigger and hall box only stands in when it has none.
                var fp = CasinoWatch.SolidBounds ?? cb.Value;
                next.Add(fp.center.x, fp.center.z, fp.extents.x, fp.extents.z);
                names.Append($"casino ({fp.center.x:0}, {fp.center.z:0}) {fp.size.x:0} x {fp.size.z:0}; ");
                ModLog.Debug($"Keep-out: casino footprint at ({fp.center.x:0}, {fp.center.z:0}), {fp.size.x:0} x {fp.size.z:0} m ({(CasinoWatch.SolidBounds.HasValue ? "solid colliders" : "trigger and hall box")}), no landing spots inside.");
                CasinoWatch.Door(); // finds the door and logs its one line; Blocks reads it from there
            }
            yield return "casino door";
            var ship = round.elevatorTransform;
            var centre = round.shipLandingPosition != null ? round.shipLandingPosition.position : (ship != null ? ship.position : Vector3.zero);
            var cfg = GoodForBusinessPlugin.ModConfig;
            float reach = Mathf.Max(cfg.TooBigLaunchMaxMeters.Value, Mathf.Max(cfg.LaunchMaxMeters.Value, 40f)) + 20f;
            // The landing search never goes past the walkable ground, so neither does the scan (it grows with the radius squared).
            if (ShipHullBox.TryGet(round, out var hmin, out var hmax))
            {
                float edge = LandingLaunchHost.GroundEdge(round, hmin, hmax);
                if (edge > 0f) reach = Mathf.Min(reach, edge + 20f + Mathf.Max(hmax.x - hmin.x, hmax.z - hmin.z) * 0.5f);
            }
            // The level's own colliders are most of them: skip those by scene handle, with no name string per collider.
            int levelHandle = int.MinValue, relayHandle = int.MinValue;
            string level = round.currentLevel != null ? round.currentLevel.sceneName : "";
            if (level.Length > 0) levelHandle = SceneManager.GetSceneByName(level).handle;
            relayHandle = SceneManager.GetSceneByName("SampleSceneRelay").handle;
            var found = Physics.OverlapSphere(centre, reach, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            yield return "overlap";
            var byRoot = new Dictionary<Transform, Bounds>();
            foreach (var (start, end) in ChunkedScan.Chunks(found.Length, ChunkSize))
            {
                LongestChunk = Mathf.Max(LongestChunk, end - start);
                for (int i = start; i < end; i++)
                {
                    var col = found[i];
                    if (col == null || col.isTrigger) continue;
                    var scene = col.gameObject.scene;
                    if (!scene.IsValid() || scene.handle == levelHandle || scene.handle == relayHandle) continue;
                    if (ship != null && col.transform.IsChildOf(ship)) continue;
                    if (col.GetComponentInParent<GrabbableObject>() != null || col.GetComponentInParent<EnemyAI>() != null
                        || col.GetComponentInParent<PlayerControllerB>() != null || col.GetComponentInParent<SlimeNetworkSync>() != null) continue;
                    var root = col.transform.root;
                    if (byRoot.TryGetValue(root, out var b)) { b.Encapsulate(col.bounds); byRoot[root] = b; } else byRoot[root] = col.bounds;
                }
                yield return "colliders";
            }
            foreach (var kv in byRoot)
            {
                var b = kv.Value;
                if (b.size.x < MinSide && b.size.z < MinSide) continue;
                if (cb.HasValue && cb.Value.Intersects(b)) continue; // the casino box covers it
                next.Add(b.center.x, b.center.z, b.extents.x, b.extents.z);
                names.Append($"{kv.Key.name} ({b.center.x:0}, {b.center.z:0}) {b.size.x:0} x {b.size.z:0}; ");
                ModLog.Debug($"Keep-out: footprint of {kv.Key.name} at ({b.center.x:0}, {b.center.z:0}), {b.size.x:0} x {b.size.z:0} m, no landing spots inside.");
            }
            Boxes = next; // the new set swaps in at once
            if (Boxes.Count > 0)
                ModLog.Debug($"Other mods' structures near the ship: {Boxes.Count} ({names.ToString().TrimEnd(' ', ';')})");
        }
    }
}
