using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A Snare Flea blinds its player. The nearest free grown slime within <c>SnareFleaComeMeters</c> sets off
    /// for the player (<see cref="BusinessGooAI.FleaTarget"/>); the auto rescue timer then eats the flea once it is in reach.
    /// </summary>
    internal static class FleaComeHost
    {
        private const float StuckSeconds = 15f;

        private sealed class Come
        {
            public BusinessGooAI Slime = null!;
            public Vector3 LastPos;
            public float LastMove;
        }

        private static readonly Dictionary<ulong, Come> Active = new Dictionary<ulong, Come>();
        private static readonly HashSet<ulong> NoneLogged = new HashSet<ulong>();
        private static readonly HashSet<(ulong, ulong)> GaveUp = new HashSet<(ulong, ulong)>();
        private static readonly List<ulong> Drop = new List<ulong>();

        public static void Reset()
        {
            foreach (var c in Active.Values) if (c.Slime != null) c.Slime.FleaTarget = null;
            Active.Clear();
            NoneLogged.Clear();
            GaveUp.Clear();
        }

        public static void Tick()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float range = cfg != null ? cfg.SnareFleaComeMeters.Value : 0f;
            var seen = new HashSet<ulong>();
            if (range > 0f)
            {
                foreach (var flea in new List<CentipedeAI>(ClingerMeal.OrEmpty(CentipedeAI.allCentipedes)))
                {
                    if (flea == null || flea.isEnemyDead || flea.NetworkObject == null || !flea.NetworkObject.IsSpawned) continue;
                    var player = flea.clingingToPlayer;
                    if (player == null || player.isPlayerDead) continue;
                    ulong id = flea.NetworkObjectId;
                    seen.Add(id);
                    Handle(id, player, range);
                }
            }
            Drop.Clear();
            foreach (var k in Active.Keys) if (!seen.Contains(k)) Drop.Add(k);
            foreach (var k in Drop) Release(k);
            Drop.Clear();
            foreach (var k in NoneLogged) if (!seen.Contains(k)) Drop.Add(k);
            foreach (var k in Drop) NoneLogged.Remove(k);
            if (seen.Count == 0) GaveUp.Clear();
        }

        private static void Release(ulong fleaId)
        {
            if (Active.TryGetValue(fleaId, out var c) && c.Slime != null) c.Slime.FleaTarget = null;
            Active.Remove(fleaId);
        }

        private static void Handle(ulong fleaId, PlayerControllerB player, float range)
        {
            if (Active.TryGetValue(fleaId, out var cur))
            {
                var g = cur.Slime;
                bool ok = g != null && g.FleaTarget == player && Eligible(g, fleaId, player, true);
                if (ok && Vector3.Distance(g!.transform.position, cur.LastPos) > 0.5f) { cur.LastPos = g.transform.position; cur.LastMove = Time.time; }
                if (ok && Time.time - cur.LastMove > StuckSeconds)
                {
                    GaveUp.Add((fleaId, g!.NetworkObjectId));
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Slime gave up the way to a Snare Flea: no progress");
                    ok = false;
                }
                if (ok) return;
                Release(fleaId);
            }

            var cands = new List<ClingerMeal.ComeCandidate>();
            var slimes = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !Eligible(g, fleaId, player, false)) continue;
                var c = new ClingerMeal.ComeCandidate
                {
                    Distance = Vector3.Distance(g.transform.position, player.transform.position),
                    IsRescue = g.Kind == SlimeType.Rescue,
                    CanWalk = true,
                    SameSide = g.InFacility == player.isInsideFactory,
                    RouteOk = true,
                    TooBig = g.IsTooBig,
                    PlayerInside = player.isInsideFactory,
                };
                if (c.Distance <= range && c.SameSide) c.RouteOk = BusinessGooAI.NavLength(g.transform.position, player.transform.position, out _);
                cands.Add(c);
                slimes.Add(g);
            }
            int pick = ClingerMeal.PickComer(cands, range);
            string name = player.playerUsername ?? "?";
            if (pick < 0)
            {
                if (NoneLogged.Add(fleaId)) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + ClingerMeal.NoComerLogLine(name, range));
                return;
            }
            var slime = slimes[pick];
            NoneLogged.Remove(fleaId);
            Active[fleaId] = new Come { Slime = slime, LastPos = slime.transform.position, LastMove = Time.time };
            slime.FleaTarget = player;
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + ClingerMeal.ComeLogLine(name, slime.Kind.ToString(), cands[pick].Distance));
            slime.Sync?.FleaCall();
        }

        /// <summary>The slime is free to walk to the player now. A slime that already walks to this player stays eligible.</summary>
        private static bool Eligible(BusinessGooAI g, ulong fleaId, PlayerControllerB player, bool current)
        {
            var sync = g.Sync;
            if (sync == null || !g.IsSpawned || g.isEnemyDead || !sync.Grown.Value || !ClingerFeed.SlimeFree(sync)) return false;
            if (g.IsAway || g.Captured || g.IsFloating || g.InChain || ShipChainHost.Holds(g)) return false;
            if (SlimeEjection.IsEjecting(sync) || SlimeLaunch.IsLaunching(sync)) return false;
            if (g.Fleeing || g.Errand != null || GoodForBusiness.Patches.ShipRecall.Active) return false;
            if (GaveUp.Contains((fleaId, g.NetworkObjectId))) return false;
            if (g.FleaTarget != null && !(current && g.FleaTarget == player)) return false;
            if (g.InFacility != player.isInsideFactory) return false;
            if (g.IsTooBig && player.isInsideFactory) return false;
            return true;
        }
    }
}
