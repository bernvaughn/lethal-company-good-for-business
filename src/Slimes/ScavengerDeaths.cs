using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>One crewmate death a too-big Scavenger Slime may fetch.</summary>
    internal sealed class DeathRecord
    {
        public int Player;
        public float Time;
        public bool Inside;
        public Vector3 Place;
        public List<GrabbableObject> Items = new List<GrabbableObject>();
    }

    /// <summary>
    /// Host only. Watches the crew. While a player lives, it keeps the list of items in their slots.
    /// When the player dies, that list becomes the items to bring back. No game RPC is patched.
    /// </summary>
    internal static class ScavengerDeaths
    {
        /// <summary>A body needs a moment to spawn before it can be fetched.</summary>
        public const float SettleSeconds = 2.5f;

        private static readonly DeathQueue Queue = new DeathQueue();
        private static readonly Dictionary<int, DeathRecord> Records = new Dictionary<int, DeathRecord>();
        private static readonly Dictionary<int, List<GrabbableObject>> Snapshots = new Dictionary<int, List<GrabbableObject>>();
        private static readonly HashSet<int> Known = new HashSet<int>();
        private static float _next;

        public static void Clear()
        {
            Queue.Clear();
            Records.Clear();
            Snapshots.Clear();
            Known.Clear();
        }

        /// <summary>Call from any Scavenger tick. It runs at most twice a second.</summary>
        public static void Poll(StartOfRound round)
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.5f;
            if (round.inShipPhase) { Clear(); return; }
            var players = round.allPlayerScripts;
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (!p.isPlayerDead)
                {
                    if (!p.isPlayerControlled) continue;
                    if (Known.Remove(i)) { Queue.Remove(i); Records.Remove(i); }
                    var snap = new List<GrabbableObject>();
                    if (p.ItemSlots != null)
                        foreach (var it in p.ItemSlots) if (it != null) snap.Add(it);
                    Snapshots[i] = snap;
                    continue;
                }
                if (!Known.Add(i)) continue;
                var rec = new DeathRecord { Player = i, Time = Time.time, Inside = p.isInsideFactory, Place = p.transform.position };
                if (Snapshots.TryGetValue(i, out var items)) rec.Items = items;
                Snapshots.Remove(i);
                Records[i] = rec;
                Queue.Add(i, rec.Time);
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Scavenger: crewmate {i} died {(rec.Inside ? "inside" : "outside")}, {rec.Items.Count} item(s) were held.");
            }
        }

        /// <summary>Takes the oldest settled death off the queue, or null.</summary>
        public static DeathRecord? Claim()
        {
            int id = Queue.Next();
            if (id < 0 || !Records.TryGetValue(id, out var rec)) return null;
            if (Time.time - rec.Time < SettleSeconds) return null;
            Queue.Remove(id);
            return rec;
        }

        /// <summary>A trip ended without the load. The death goes back in the queue, with its first time.</summary>
        public static void Release(DeathRecord rec)
        {
            if (!Known.Contains(rec.Player)) return;
            Queue.Add(rec.Player, rec.Time);
        }
    }
}
