using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. Spawns grown slimes from records and from baby slimes that grew.</summary>
    public static class GooSpawner
    {
        internal static readonly List<BusinessGooAI> Live = new List<BusinessGooAI>();
        private static bool _hooked;
        /// <summary>True while a round-end respawn runs, so the slime can log that it was recreated.</summary>
        internal static bool Recreating;

        public static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            GrownSlimeStore.Cleared += DespawnAll;
        }

        // The fired reset despawns directly and never calls KillEnemy, so it leaves no Dead Slime.
        private static void DespawnAll()
        {
            foreach (var goo in Live.ToArray())
            {
                if (goo != null && goo.IsSpawned && goo.IsServer) goo.NetworkObject.Despawn();
            }
            Live.Clear();
        }

        /// <summary>The player left the save: drop every static reference to slimes of that save.</summary>
        internal static void ResetForLeave()
        {
            Live.Clear();
            ItemSnapshot.Invalidate();
            SlimeBounceLocal.Reset();
            Recreating = false;
            OrbitFloatHost.Reset();
            StackHost.Reset();
            ParadeHost.Reset();
            FarHost.Reset();
            MedicMealHost.Reset();
            ClingerFeed.Reset();
            ClingerRescueHost.Reset();
            FleaComeHost.Reset();
            PlayerTripHost.Reset();
            ShipChainHost.Reset();
        }

        private static bool IsHost() => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        private static bool StandsOnShip(Vector3 pos, Transform ship)
        {
            foreach (var h in Physics.RaycastAll(pos + Vector3.up * 0.5f, Vector3.down, 2f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                if (h.collider.transform.IsChildOf(ship)) return true;
            return false;
        }

        public static bool Spawn(GrownSlimeRecord record) => SpawnObject(record) != null;

        /// <summary>
        /// True when the point is nearer an interior door than an exterior door. A spawned item keeps isInFactory
        /// at its default (true) until a player moves it, so the flag cannot be trusted. A moon with no interior door is outside.
        /// </summary>
        internal static bool InFacilityAt(Vector3 pos)
        {
            float inner = float.MaxValue, outer = float.MaxValue;
            foreach (var e in Object.FindObjectsOfType<EntranceTeleport>())
            {
                if (e == null || e.entrancePoint == null) continue;
                float d = (e.entrancePoint.position - pos).sqrMagnitude;
                if (e.isEntranceToBuilding) { if (d < outer) outer = d; }
                else if (d < inner) inner = d;
            }
            return Growth.IsInFacility(inner, outer);
        }

        /// <summary>The nearest walkable ground within 5 m. When there is none, the same point.</summary>
        internal static Vector3 SnapToWalkable(Vector3 pos)
            => UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 5f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : pos;

        internal static GameObject? SpawnObject(GrownSlimeRecord record, Transform? replacing = null, bool keepSpot = false)
            => TrySpawnObject(record, replacing, keepSpot, out _);

        /// <summary>
        /// Spawns a grown slime. When the spawn throws, the half-made object is despawned and destroyed, null is returned
        /// and <paramref name="error"/> holds the reason. A null with no error means the spawn was not possible (not host and so on).
        /// </summary>
        internal static GameObject? TrySpawnObject(GrownSlimeRecord record, Transform? replacing, bool keepSpot, out string? error)
        {
            error = null;
            var prefab = GooRegistration.Prefab;
            var round = StartOfRound.Instance;
            if (!IsHost() || prefab == null || round == null || round.elevatorTransform == null) return null;
            if (!SlimeKinds.TryParse(record.Kind, out var kind)) return null;

            var ship = round.elevatorTransform;
            var pos = ship.TransformPoint(new Vector3(record.X, record.Y, record.Z));
            var bounds = round.shipInnerRoomBounds;
            if (keepSpot)
            {
                // Grew off the ship: stay near where it grew, on walkable ground when there is some.
                pos = SnapToWalkable(pos);
            }
            else if (SizeConfig.IsTooBig(record.SizeStage))
            {
                // A too-big slime lives on the deck. Never pull it into the room.
                float floorY = ShipExit.TryThresholdWorld(round, out var thr) ? thr.y : pos.y;
                pos = ShipDeck.World(round, floorY);
            }
            else if (bounds != null && !ShipPresence.IsAboard(bounds.bounds.Contains(pos), StandsOnShip(pos, ship)))
            {
                var c = bounds.bounds.center;
                pos = c;
                if (Physics.Raycast(c, Vector3.down, out var hit, 10f)) pos = hit.point + Vector3.up * 0.05f;
            }

            if (!keepSpot && !SizeConfig.IsTooBig(record.SizeStage))
            {
                // Room for the whole body at its full size. Covers a loaded slime and one that grew from a baby.
                float scale = SizeConfig.DrawScale(record.SizeStage, record.SizeFactor);
                float r = SlimeBody.Radius(scale);
                if (ShipClearance.FindClearSpot(pos, r, SlimeBody.ProbeHeight(scale), replacing, null, 0f, out var spot)) pos = spot;
            }

            GameObject? go = null;
            try
            {
                go = Object.Instantiate(prefab, pos, Quaternion.identity);
                var sync = go.GetComponent<SlimeNetworkSync>();
                var ai = go.GetComponent<BusinessGooAI>();
                // Network variables may not be written before Spawn(). SetPendingSave applies them right after it.
                sync.SetPendingSave(kind, record.Fed, true, record.SizeFactor, record.LifetimeFed);
                ai.Prepare(record.SizeStage, record.Health, record.AbilityUsedToday);
                ai.PendingCook = record.CookHeld;
                go.GetComponent<NetworkObject>().Spawn(true);
                return go;
            }
            catch (System.Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                CleanUpFailedSpawn(go);
                return null;
            }
        }

        /// <summary>Removes what a failed spawn left behind: the Live entry, a half-spawned network object and the game object.</summary>
        private static void CleanUpFailedSpawn(GameObject? go)
        {
            if (go == null) return;
            try
            {
                var ai = go.GetComponent<BusinessGooAI>();
                if (ai != null) Live.Remove(ai);
                var no = go.GetComponent<NetworkObject>();
                if (no != null && no.IsSpawned)
                {
                    try { no.Despawn(true); } catch (System.Exception) { /* destroyed below */ }
                }
            }
            catch (System.Exception) { /* destroyed below */ }
            if (go != null) Object.Destroy(go);
        }

        /// <summary>Replaces a baby slime that grew with a creature at the same spot.</summary>
        public static bool FromBaby(SlimeNetworkSync baby, out string? error)
        {
            error = null;
            var round = StartOfRound.Instance;
            if (!IsHost() || round == null || round.elevatorTransform == null) return true;
            var local = round.elevatorTransform.InverseTransformPoint(baby.transform.position);
            var record = new GrownSlimeRecord
            {
                Kind = SlimeKinds.Name(baby.SlimeKind),
                X = local.x, Y = local.y, Z = local.z,
                Fed = baby.Fed.Value,
                LifetimeFed = baby.LifetimeFed,
                SizeStage = SizeStages.StageFor(baby.Fed.Value, baby.Cost.Value, SizeConfig.CostsFor(baby.SlimeKind)),
                SizeFactor = baby.PersonalSize,
            };
            var bounds = round.shipInnerRoomBounds;
            var here = baby.transform.position;
            bool aboard = bounds != null && ShipPresence.IsAboard(bounds.bounds.Contains(here), StandsOnShip(here, round.elevatorTransform));
            var created = TrySpawnObject(record, baby.transform, !aboard, out error);
            if (created == null) return error == null;
            if (!aboard)
            {
                created.GetComponent<BusinessGooAI>()?.PlaceAtSpawn(created.transform.position, InFacilityAt(here));
            }
            var no = baby.NetworkObject;
            if (no != null && no.IsSpawned)
                created.GetComponent<SlimeNetworkSync>().ReplacedClientRpc(new NetworkObjectReference(no));
            created.GetComponent<BusinessGooAI>()?.Celebrate(DanceReason.BecameGrown);
            if (no != null && no.IsSpawned) no.Despawn();
            ModLog.Debug($"A {Growth.KindName(baby.SlimeKind)} grew into a creature.");
            return true;
        }
    }
}
