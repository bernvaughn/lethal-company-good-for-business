using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Bees;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A slime takes a clinging Tulip Snake or Snare Flea off a player and eats it. The creature is
    /// unclung, pulled in, then despawned with no kill call, so Sell Bodies leaves no body to sell.
    /// </summary>
    internal static class ClingerFeed
    {
        private static readonly HashSet<ulong> Eating = new HashSet<ulong>();
        private static readonly Dictionary<ulong, float> SlimeBusyUntil = new Dictionary<ulong, float>();

        public static void Reset() { Eating.Clear(); SlimeBusyUntil.Clear(); }

        /// <summary>The creatures of this kind clinging to this player. Dead and already-eaten ones are left out.</summary>
        public static List<EnemyAI> Clingers(PlayerControllerB player, Clinger kind)
        {
            var list = new List<EnemyAI>();
            if (player == null) return list;
            if (kind == Clinger.SnareFlea)
            {
                foreach (var c in ClingerMeal.OrEmpty(CentipedeAI.allCentipedes))
                    if (c != null && !c.isEnemyDead && c.clingingToPlayer == player && c.NetworkObject != null && !Eating.Contains(c.NetworkObjectId)) list.Add(c);
            }
            else
            {
                foreach (var s in UnityEngine.Object.FindObjectsOfType<FlowerSnakeEnemy>())
                    if (s != null && !s.isEnemyDead && s.clingingToPlayer == player && s.NetworkObject != null && !Eating.Contains(s.NetworkObjectId)) list.Add(s);
            }
            return list;
        }

        public static bool SlimeFree(SlimeNetworkSync slime)
        {
            if (slime == null || !slime.IsSpawned || slime.IsCaptured || slime.SlimeKind == Core.SlimeType.None) return false;
            var goo = slime.Goo;
            if (goo != null && (goo.isEnemyDead || goo.IsAway)) return false;
            var bee = slime.GetComponent<BeeLoverAbility>();
            if (bee != null && bee.Away) return false;
            return !(SlimeBusyUntil.TryGetValue(slime.NetworkObjectId, out var until) && Time.time < until);
        }

        /// <summary>Client side guess: the slime is spawned, not captured and not dead. The host decides.</summary>
        public static bool SlimeFreeLocal(SlimeNetworkSync slime)
        {
            if (slime == null || !slime.IsSpawned || slime.IsCaptured || slime.SlimeKind == Core.SlimeType.None) return false;
            var goo = slime.Goo;
            return goo == null || !(goo.isEnemyDead || goo.IsAway);
        }

        /// <summary>Returns true when the slime started to eat one creature.</summary>
        public static bool TryEat(SlimeNetworkSync slime, PlayerControllerB player, Clinger kind, string trigger)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || player == null || player.isPlayerDead) return false;
            if (SessionGateHost.Closed) return false;
            if (!SlimeFree(slime) || !ClingerMeal.SizeOk(slime.Grown.Value)) return false;
            var list = Clingers(player, kind);
            if (list.Count == 0) return false;
            EnemyAI victim = list[0];
            if (kind == Clinger.TulipSnake)
            {
                var picks = new List<(bool, float)>();
                foreach (var e in list)
                {
                    var sn = (FlowerSnakeEnemy)e;
                    picks.Add((Array.IndexOf(FlowerSnakeEnemy.mainSnakes ?? new FlowerSnakeEnemy[0], sn) >= 0, sn.clingPosition));
                }
                int i = ClingerMeal.PickSnake(picks);
                if (i >= 0) victim = list[i];
            }
            ulong id = victim.NetworkObjectId;
            if (!Eating.Add(id)) return false;
            SlimeBusyUntil[slime.NetworkObjectId] = Time.time + RescueRules.EatShowSeconds + 0.5f;
            try
            {
                if (victim is CentipedeAI flea) flea.StopClingingServerRpc(false);
                else if (victim is FlowerSnakeEnemy snake) snake.StopClingingServerRpc((int)player.playerClientId);
            }
            catch (Exception e) { ModLog.WarnEvery($"Could not pull off the {ClingerMeal.Label(kind)}: {e.Message}"); }
            slime.EatSpiderClientRpc(victim.NetworkObject);
            slime.HoldHappy(EatShow.MonsterSeconds + 0.5f);
            slime.StartCoroutine(Finish(slime, victim, player, kind, trigger));
            return true;
        }

        private static IEnumerator Finish(SlimeNetworkSync slime, EnemyAI victim, PlayerControllerB player, Clinger kind, string trigger)
        {
            ulong id = victim != null ? victim.NetworkObjectId : 0;
            yield return new WaitForSeconds(RescueRules.EatShowSeconds);
            try
            {
                if (victim != null && victim.NetworkObject != null && victim.NetworkObject.IsSpawned)
                    { var rmg = RoundManager.Instance; if (rmg != null) rmg.DespawnEnemyOnServer(victim.NetworkObject); } // no KillEnemyServerRpc: Sell Bodies would leave a body
                else yield break;
                if (slime == null || !slime.IsSpawned) yield break;
                var (food, lo, hi, mult, sb) = Roll(kind);
                string line = ClingerMeal.LogLine(ClingerMeal.Label(kind), player != null ? player.playerUsername : "?", food, lo, hi, mult, sb);
                slime.FinishClingerMeal(food, kind, " (" + trigger + ")", line);
            }
            finally { Eating.Remove(id); }
        }

        /// <summary>The food for one creature. Sell Bodies' live range and multiplier when it is installed, else our own settings.</summary>
        public static (int Food, int Min, int Max, float Mult, bool SellBodiesUsed) Roll(Clinger kind)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            int lo, hi; float mult = 1f; bool sb = false;
            if (SellBodies.TryBodyRange(ClingerMeal.SellBodiesName(kind), out lo, out hi))
            {
                sb = true;
                if (SellBodies.TryMultiplier(out var m))
                {
                    var rm = RoundManager.Instance;
                    var level = rm != null ? rm.currentLevel : null;
                    mult = ClingerMeal.Multiplier(m.Enabled, m.Value, m.EnemyOn,
                        level != null ? level.maxEnemyPowerCount : 0, level != null ? level.maxOutsideEnemyPowerCount : 0,
                        m.VanillaOn, rm != null ? rm.scrapValueMultiplier : 1f);
                }
            }
            else if (kind == Clinger.TulipSnake) { lo = cfg.TulipSnakeFoodMin.Value; hi = cfg.TulipSnakeFoodMax.Value; }
            else { lo = cfg.SnareFleaFoodMin.Value; hi = cfg.SnareFleaFoodMax.Value; }
            (lo, hi) = ClingerMeal.Range(lo, hi);
            int food = ClingerMeal.Value(ClingerMeal.Roll(lo, hi, UnityEngine.Random.value), mult);
            return (food, lo, hi, mult, sb);
        }
    }
}
