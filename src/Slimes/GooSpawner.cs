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

        public static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            GrownSlimeStore.Cleared += DespawnAll;
        }

        private static void DespawnAll()
        {
            foreach (var goo in Live.ToArray())
            {
                if (goo != null && goo.IsSpawned && goo.IsServer) goo.NetworkObject.Despawn();
            }
            Live.Clear();
        }

        private static bool IsHost() => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        public static bool Spawn(GrownSlimeRecord record) => SpawnObject(record) != null;

        internal static GameObject? SpawnObject(GrownSlimeRecord record)
        {
            var prefab = GooRegistration.Prefab;
            var round = StartOfRound.Instance;
            if (!IsHost() || prefab == null || round == null || round.elevatorTransform == null) return null;
            if (!SlimeKinds.TryParse(record.Kind, out var kind)) return null;

            var ship = round.elevatorTransform;
            var pos = ship.TransformPoint(new Vector3(record.X, record.Y, record.Z));
            var bounds = round.shipInnerRoomBounds;
            if (bounds != null && !bounds.bounds.Contains(pos))
            {
                var c = bounds.bounds.center;
                pos = c;
                if (Physics.Raycast(c, Vector3.down, out var hit, 10f)) pos = hit.point + Vector3.up * 0.05f;
            }

            var go = Object.Instantiate(prefab, pos, Quaternion.identity);
            var sync = go.GetComponent<SlimeNetworkSync>();
            var ai = go.GetComponent<BusinessGooAI>();
            var cfg = GoodForBusinessPlugin.ModConfig;
            sync.Init(kind, cfg.GrowthCostFor(kind), record.SizeFactor);
            sync.Fed.Value = record.Fed;
            sync.Grown.Value = true;
            ai.Prepare(record.SizeStage, record.Health, record.AbilityUsedToday);
            go.GetComponent<NetworkObject>().Spawn(true);
            return go;
        }

        /// <summary>Replaces a baby slime that grew with a creature at the same spot.</summary>
        public static void FromBaby(SlimeNetworkSync baby)
        {
            var round = StartOfRound.Instance;
            if (!IsHost() || round == null || round.elevatorTransform == null) return;
            var local = round.elevatorTransform.InverseTransformPoint(baby.transform.position);
            var record = new GrownSlimeRecord
            {
                Kind = SlimeKinds.Name(baby.SlimeKind),
                X = local.x, Y = local.y, Z = local.z,
                Fed = baby.Fed.Value,
                SizeStage = 0,
                SizeFactor = baby.PersonalSize,
            };
            var created = SpawnObject(record);
            if (created == null) return;
            var no = baby.NetworkObject;
            if (no != null && no.IsSpawned)
                created.GetComponent<SlimeNetworkSync>().ReplacedClientRpc(new NetworkObjectReference(no));
            if (no != null && no.IsSpawned) no.Despawn();
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] A {Growth.KindName(baby.SlimeKind)} grew into a creature.");
        }
    }
}
