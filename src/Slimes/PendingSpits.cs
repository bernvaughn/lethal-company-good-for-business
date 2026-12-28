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
        private struct Entry { public BusinessGooAI Goo; public Action Run; public float At; public bool OnGround; public float Wake; }
        private static readonly List<Entry> Queue = new List<Entry>();

        public static void Reset() => Queue.Clear();

        /// <param name="onGround">The spit runs only when the slime stands on ground (the casino chips): never above the roof, in the wait set or floating.</param>
        /// <param name="delay">Seconds before the first try.</param>
        public static void Add(BusinessGooAI goo, Action run, bool onGround = false, float delay = 0f) =>
            Queue.Add(new Entry { Goo = goo, Run = run, At = Time.time, OnGround = onGround, Wake = Time.time + delay });

        public static void Tick(StartOfRound round)
        {
            if (Queue.Count == 0) return;
            for (int i = Queue.Count - 1; i >= 0; i--)
            {
                var e = Queue[i];
                if (e.OnGround && e.Goo != null && e.Goo.IsSpawned && SpitGate.ClockPaused(e.Goo.IsFloating, e.Goo.IsOnRoof, LandingLaunchHost.WaitsForSpot(e.Goo)))
                {
                    e.At = Time.time; Queue[i] = e; // the clock starts when the slime stands on the ground
                }
                if (e.Goo == null || !e.Goo.IsSpawned || e.Goo.isEnemyDead || SpitGate.Expired(e.At, Time.time) || round.inShipPhase)
                {
                    Queue.RemoveAt(i);
                    continue;
                }
                if (Time.time < e.Wake) continue;
                if (e.OnGround)
                {
                    if (!SpitGate.ReadyOnGround(round.shipHasLanded, SlimeLaunch.IsLaunching(e.Goo.Sync), e.Goo.IsFloating, e.Goo.Hopping, e.Goo.IsOnRoof,
                            LandingLaunchHost.WaitsForSpot(e.Goo), e.Goo.Grounded(round))) continue;
                }
                else if (!SpitGate.Ready(round.shipHasLanded, SlimeLaunch.IsLaunching(e.Goo.Sync), e.Goo.IsOrbiting, e.Goo.Hopping)) continue;
                Queue.RemoveAt(i);
                try { e.Run(); }
                catch (Exception ex) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Landing spit failed ({e.Goo.Kind}): {ex.Message}"); }
            }
        }
    }
}
