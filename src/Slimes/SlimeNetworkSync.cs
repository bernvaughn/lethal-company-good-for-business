using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Network state of one baby slime. The host writes it. Every peer, including late joiners,
    /// reads it on spawn. Clients ask the host to feed through one ServerRpc. The host answers with one ClientRpc.
    /// </summary>
    public class SlimeNetworkSync : NetworkBehaviour
    {
        public readonly NetworkVariable<int> Kind = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Total scrap value fed. Only the host writes it.</summary>
        public readonly NetworkVariable<int> Fed = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The host's growth cost. Every screen shows the host's number.</summary>
        public readonly NetworkVariable<int> Cost = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Sticky. Once true it stays true, even if the cost rises later.</summary>
        public readonly NetworkVariable<bool> Grown = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private const float FeedRange = 4f;
        private readonly HashSet<ulong> _eating = new HashSet<ulong>();
        private float _nextCheck;

        /// <summary>Raised on every peer after a feed. The argument is true when the slime grew on this feed.</summary>
        public event System.Action<bool>? FedEvent;

        public SlimeType SlimeKind => (SlimeType)Kind.Value;

        private bool _hasPending;
        private SlimeType _pendingKind;
        private int _pendingFed;
        private bool _pendingGrown;

        /// <summary>Host only. Call before Spawn().</summary>
        public void Init(SlimeType kind, int cost)
        {
            Kind.Value = (int)kind;
            Cost.Value = cost;
        }

        /// <summary>
        /// Host only. Stores the state read from a ship save. Vanilla loads item data around Spawn(),
        /// so apply it now when spawned, otherwise in OnNetworkSpawn.
        /// </summary>
        public void SetPendingSave(SlimeType kind, int fed, bool grown)
        {
            _hasPending = true;
            _pendingKind = kind;
            _pendingFed = fed;
            _pendingGrown = grown;
            if (IsSpawned && IsServer) ApplyPending();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer && _hasPending) ApplyPending();
        }

        private void ApplyPending()
        {
            _hasPending = false;
            Kind.Value = (int)_pendingKind;
            Cost.Value = ConfiguredCost();
            Fed.Value = _pendingFed;
            Grown.Value = _pendingGrown || Growth.IsGrown(_pendingFed, Cost.Value);
        }

        private int ConfiguredCost()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            return Growth.CostFor(SlimeKind, cfg.EquipmentSlimeGrowthCost.Value, cfg.BeeLoverSlimeGrowthCost.Value);
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 1f;
            int cost = ConfiguredCost();
            if (Cost.Value != cost) Cost.Value = cost;
            if (!Grown.Value && Growth.IsGrown(Fed.Value, Cost.Value))
                Grown.Value = true;
        }

        /// <summary>A player asks to feed the item in their hand.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void FeedServerRpc(NetworkObjectReference itemRef, ServerRpcParams rpcParams = default)
        {
            var round = StartOfRound.Instance;
            if (round == null || !itemRef.TryGet(out var itemObj)) return;
            var item = itemObj.GetComponent<GrabbableObject>();
            if (item == null) return;

            PlayerControllerB? sender = null;
            foreach (var p in round.allPlayerScripts)
            {
                if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
            }
            if (sender == null || !sender.isPlayerControlled || sender.isPlayerDead) return;
            if (sender.currentlyHeldObjectServer != item) return;
            if ((sender.transform.position - transform.position).sqrMagnitude > FeedRange * FeedRange) return;
            if (!_eating.Add(itemObj.NetworkObjectId)) return;

            if (HeldItems.CheckFeed(item, Grown.Value) != FeedVerdict.Ok)
            {
                _eating.Remove(itemObj.NetworkObjectId);
                return;
            }

            int value = item.scrapValue;
            Fed.Value = Growth.AddFed(Fed.Value, value);
            bool grewNow = !Grown.Value && Growth.IsGrown(Fed.Value, Cost.Value);
            if (grewNow) Grown.Value = true;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime fed {value}, now {Fed.Value} / {Cost.Value}{(grewNow ? " (grown)" : "")}.");

            FedClientRpc((int)sender.playerClientId, itemRef, grewNow);
            if (itemObj.IsSpawned) itemObj.Despawn();
            _eating.Remove(itemObj.NetworkObjectId);
        }

        /// <summary>Runs on every peer. Removes the item from the holder's slot and plays the sounds.</summary>
        [ClientRpc]
        public void FedClientRpc(int playerIndex, NetworkObjectReference itemRef, bool grewNow)
        {
            var round = StartOfRound.Instance;
            if (round != null && itemRef.TryGet(out var itemObj) && playerIndex >= 0 && playerIndex < round.allPlayerScripts.Length)
            {
                var item = itemObj.GetComponent<GrabbableObject>();
                if (item != null) HeldItems.RemoveFromHolder(round.allPlayerScripts[playerIndex], item);
            }
            FedEvent?.Invoke(grewNow);
        }
    }
}
