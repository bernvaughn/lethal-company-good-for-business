using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A slime's landing spit (chips, store item, bananas, forage) waits here until the slime has landed and stands still,
    /// so an item never leaves a slime that is still in flight. See <see cref="SpitGate"/>.
    /// </summary>
    internal static class PendingSpits
    {
        private struct Entry { public BusinessGooAI Goo; public Action Run; public float At; }
        private static readonly List<Entry> Queue = new List<Entry>();

        public static void Reset() => Queue.Clear();

        public static void Add(BusinessGooAI goo, Action run) => Queue.Add(new Entry { Goo = goo, Run = run, At = Time.time });

        public static void Tick(StartOfRound round)
        {
            if (Queue.Count == 0) return;
            for (int i = Queue.Count - 1; i >= 0; i--)
            {
                var e = Queue[i];
                if (e.Goo == null || !e.Goo.IsSpawned || e.Goo.isEnemyDead || SpitGate.Expired(e.At, Time.time) || round.inShipPhase)
                {
                    Queue.RemoveAt(i);
                    continue;
                }
                if (!SpitGate.Ready(round.shipHasLanded, SlimeLaunch.IsLaunching(e.Goo.Sync), e.Goo.IsOrbiting, e.Goo.Hopping)) continue;
                Queue.RemoveAt(i);
                try { e.Run(); }
                catch (Exception ex) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Landing spit failed ({e.Goo.Kind}): {ex.Message}"); }
            }
        }
    }
}
