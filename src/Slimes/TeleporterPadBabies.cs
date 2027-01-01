using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The LethalThings pad ignores items, and a baby slime is an item. A baby lying loose on a pad is sent like the pad
    /// sends a creature: the pad's own prime (cooldown and sound), the charge-up wait, then a spot from the same pick. A baby that
    /// a player holds goes with the player, because a held item follows its holder.
    /// </summary>
    internal sealed class TeleporterPadBabies : MonoBehaviour
    {
        private const float Interval = 0.25f;
        private float _next;
        private readonly HashSet<BabySlimeItem> _pending = new HashSet<BabySlimeItem>();

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + Interval;
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || !LethalThingsTeleporter.Ready) return;
                var pads = LethalThingsTeleporter.LivePads;
                if (pads.Count == 0) return;
                foreach (var sync in SlimeNetworkSync.All)
                {
                    if (sync == null) continue;
                    var baby = sync.GetComponent<BabySlimeItem>();
                    if (baby == null || !LooseOnFloor(baby, sync) || _pending.Contains(baby)) continue;
                    foreach (var pad in pads)
                    {
                        if (pad == null || !pad.IsSpawned) continue;
                        var col = pad.GetComponent<Collider>();
                        if (col == null) continue;
                        var box = col.bounds;
                        box.Expand(new Vector3(0f, 0.6f, 0f));
                        if (!box.Contains(baby.transform.position)) continue;
                        if (LethalThingsTeleporter.CooldownLeft(pad) > 0f) continue;
                        if (!LethalThingsTeleporter.Prime(pad)) continue;
                        _pending.Add(baby);
                        StartCoroutine(Send(pad, baby));
                        break;
                    }
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TeleporterPadBabies.Update", faultEx);
            }
        }

        private static bool LooseOnFloor(BabySlimeItem baby, SlimeNetworkSync sync) =>
            baby.IsSpawned && !baby.isHeld && !baby.isHeldByEnemy && !sync.IsHeldAny && !baby.isInElevator && !baby.isInShipRoom;

        private IEnumerator Send(NetworkBehaviour pad, BabySlimeItem baby)
        {
            yield return new WaitForSeconds(LethalThingsTeleporter.ChargeUp(pad));
            try
            {
                var sync = baby != null ? baby.GetComponent<SlimeNetworkSync>() : null;
                var nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
                // A baby picked up during the charge goes with its holder.
                if (baby == null || sync == null || !LooseOnFloor(baby, sync) || nodes == null) yield break;
                int i = PadDestination.NodeIndex(nodes.Length, Random.value);
                if (i < 0) yield break;
                var spot = RoundManager.Instance!.GetRandomNavMeshPositionInRadiusSpherical(nodes[i].transform.position, PadDestination.Radius);
                var from = baby.transform.position;
                baby.PlaceAtClientRpc(spot, false);
                baby.PadArrivedClientRpc(pad.NetworkObject);
                ModLog.Debug(PadLines.Baby(from.ToString("F1"), spot.ToString("F1")));
            }
            finally
            {
                if (baby != null) _pending.Remove(baby);
            }
        }
    }
}
