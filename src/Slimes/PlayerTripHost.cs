using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Picks who goes into the facility for a hurt player (<see cref="PlayerInsideTrip"/>). Once every two seconds:
    /// the most hurt player inside with nobody on the way gets the nearest free door-size Medic. A second Medic goes only when the first
    /// gave up or died (its claim is gone), or for a second hurt player. The slimes then run the trip themselves.
    /// A second purpose (the Rescue Slime and a Snare Flea) adds its own player list and "needs help" rule here.
    /// </summary>
    internal static class PlayerTripHost
    {
        private const float Interval = 2f;
        private static float _next;
        private static readonly Dictionary<(int slime, int player), float> GaveUp = new Dictionary<(int, int), float>();

        public static void Reset()
        {
            _next = 0f;
            GaveUp.Clear();
            BusinessGooAI.WaitClaims.Sweep(_ => false);
            BusinessGooAI.MedicClaims.Sweep(_ => false);
        }

        /// <summary>This slime gave up on this player. It stays off that player for a while, and another Medic may go.</summary>
        public static void NoteGaveUp(int slime, PlayerControllerB player) => GaveUp[(slime, player.GetInstanceID())] = Time.time + PlayerInsideTrip.GaveUpSeconds;

        private static bool Gave(int slime, PlayerControllerB player) =>
            GaveUp.TryGetValue((slime, player.GetInstanceID()), out float until) && Time.time < until;

        public static void Tick()
        {
            if (Time.time < _next) return;
            _next = Time.time + Interval;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var round = StartOfRound.Instance;
            if (cfg == null || round == null || !cfg.GoesToHurtPlayers.Value || !cfg.ComesInsideForHurtPlayers.Value) return;
            if (!round.shipHasLanded || round.hangarDoorsClosed || GoodForBusiness.Patches.ShipRecall.Active) return;

            var live = new HashSet<int>();
            var medics = new List<BusinessGooAI>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || g.Kind != SlimeType.Medic || g.isEnemyDead || !g.IsSpawned) continue;
                live.Add(g.GetInstanceID());
                if (g.PlayerTripReady && Free(g)) medics.Add(g);
            }
            BusinessGooAI.MedicClaims.Sweep(live.Contains);
            BusinessGooAI.WaitClaims.Sweep(live.Contains);
            if (medics.Count == 0) return;

            int level = cfg.HurtPlayerHealth.Value;
            var players = new List<PlayerControllerB>();
            var tp = new List<TripPlayer>();
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || !p.isInsideFactory || p.health >= level) continue;
                players.Add(p);
                tp.Add(new TripPlayer { Health = p.health, Claimed = BusinessGooAI.MedicClaims.HolderOf(p) != 0, Straight = 0f });
            }
            if (players.Count == 0) return;

            var routes = new Dictionary<int, Dictionary<int, float?>>();
            Dictionary<int, float?> RoutesFor(int pi)
            {
                if (!routes.TryGetValue(pi, out var r)) routes[pi] = r = BusinessGooAI.TripInsideRoutes(round, players[pi].transform.position);
                return r;
            }
            float range = cfg.HurtPlayerRangeMeters.Value;
            var cands = new Dictionary<(int, int), TripCandidate>();
            var result = PlayerInsideTrip.Assign(tp, medics.Count, level, (pi, si) =>
            {
                if (tp[pi].Claimed) return default;
                var g = medics[si];
                var c = g.TripCandidateFor(players[pi], RoutesFor(pi), Gave(g.GetInstanceID(), players[pi]), range);
                c.Free = true;
                cands[(pi, si)] = c;
                return c;
            });
            foreach (var (pi, si, door) in result)
            {
                var g = medics[si];
                var p = players[pi];
                if (!BusinessGooAI.MedicClaims.TryClaim(g.GetInstanceID(), p)) continue;
                float inside = RoutesFor(pi).TryGetValue(door, out var rt) && rt.HasValue ? rt.Value : 0f;
                float leg = cands.TryGetValue((pi, si), out var c) ? c.Leg : 0f;
                if (!g.BeginPlayerTrip(round, p, door, leg, inside, false)) BusinessGooAI.MedicClaims.Release(g.GetInstanceID(), p);
            }
        }

        /// <summary>The slime is free to go now (it carries nothing, flees nothing, is not in a launch).</summary>
        private static bool Free(BusinessGooAI g)
        {
            var sync = g.Sync;
            if (sync == null || !sync.Grown.Value || !ClingerFeed.SlimeFree(sync)) return false;
            if (g.IsAway || g.HeldByOther || g.IsFloating || g.InChain || ShipChainHost.Holds(g)) return false;
            if (SlimeEjection.IsEjecting(sync) || SlimeLaunch.IsLaunching(sync)) return false;
            return !g.Fleeing;
        }
    }
}
