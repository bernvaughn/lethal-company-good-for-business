using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using GoodForBusiness.Core;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Lasting states that came from one-shot ClientRpcs: carried items (Porter, Forager, Scavenger) and the Casino chips bag.
    /// A client that connects late missed them. The host sends them again to that one client.
    /// A play test has not checked this. Tests cover the rules only.
    /// </summary>
    internal static class LateJoinResend
    {
        /// <summary>Chips bags the slimes made, with the value they were made with. Host only.</summary>
        private static readonly List<GrabbableObject> ChipBags = new List<GrabbableObject>();
        private static bool _hooked;
        private const float Delay = 4f;

        internal static void RecordChip(GrabbableObject? bag)
        {
            if (bag != null && !ChipBags.Contains(bag)) ChipBags.Add(bag);
        }

        internal static void Hook(NetworkManager? manager)
        {
            if (_hooked || manager == null || !manager.IsServer) return;
            manager.OnClientConnectedCallback += OnConnected;
            _hooked = true;
        }

        internal static void Unhook(NetworkManager? manager)
        {
            if (!_hooked) return;
            if (manager != null) manager.OnClientConnectedCallback -= OnConnected;
            _hooked = false;
            ChipBags.Clear();
        }

        private static void OnConnected(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || clientId == manager.LocalClientId) return;
            foreach (var sync in SlimeNetworkSync.All)
            {
                if (sync != null && sync.IsSpawned) { sync.StartCoroutine(Send(sync, clientId)); return; }
            }
        }

        private static IEnumerator Send(SlimeNetworkSync runner, ulong clientId)
        {
            // Wait until the client has spawned the objects.
            yield return new WaitForSeconds(Delay);
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.ConnectedClients.ContainsKey(clientId)) yield break;
            var target = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } } };
            int carried = 0, bags = 0;
            foreach (var sync in new List<SlimeNetworkSync>(SlimeNetworkSync.All))
            {
                if (sync == null || !sync.IsSpawned) continue;
                var goo = sync.GetComponent<BusinessGooAI>();
                if (goo == null) continue;
                carried += goo.ResendCarryTo(sync, target);
            }
            int doors = 0;
            BusinessGooAI.ScoutUnlocked.RemoveAll(d => d == null);
            foreach (var d in BusinessGooAI.ScoutUnlocked)
            {
                if (d.NetworkObject == null || !d.NetworkObject.IsSpawned) continue;
                runner.ScoutDoorClientRpc(new NetworkBehaviourReference(d), target);
                doors++;
            }
            ChipBags.RemoveAll(b => b == null || b.NetworkObject == null || !b.NetworkObject.IsSpawned || b.scrapValue <= 0);
            foreach (var bag in ChipBags)
            {
                runner.CasinoChipClientRpc(bag.NetworkObject, bag.scrapValue, target);
                bags++;
            }
            ModLog.Debug($"Late join: sent {carried} carried items, {doors} unlocked doors and {bags} chips bags to client {clientId}.");
        }
    }
}
