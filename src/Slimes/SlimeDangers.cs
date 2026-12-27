using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Lets listed monsters attack a slime they meet. The slime never draws a monster:
    /// we only steer a monster that is already close, and only when it has no player target.
    /// </summary>
    public static class SlimeDangers
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static readonly Dictionary<EnemyAI, float> NextHit = new Dictionary<EnemyAI, float>();

        public static void Scan(BusinessGooAI goo)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var ignored = SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value);
            var ignoredTooBig = SlimeCombat.ParseNames(cfg.MonstersThatIgnoreTooBigSlimes.Value);
            bool tooBig = goo.IsTooBig;
            var pos = goo.transform.position;
            bool eater = goo.Kind == Core.SlimeType.Rescue && goo.IsTooBig && !RescueRules.IsDigesting(goo.DigestUntil, Time.time);
            var harmless = SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value);
            var never = goo.Kind == SlimeType.Distraction ? SlimeCombat.Merge(SlimeCombat.ParseNames(cfg.DistractionNeverDistracts.Value), SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value)) : null;

            foreach (var monster in round.SpawnedEnemies.ToArray())
            {
                if (monster == null || monster == goo || monster.isEnemyDead || monster is BusinessGooAI) continue;
                var name = monster.enemyType != null ? monster.enemyType.enemyName : null;
                if (cfg.DebugLogging.Value && name != null && Seen.Add(name))
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Monster seen: '{name}'");
                if (eater && TryEatSpider(goo, monster, name, ignored, ignoredTooBig, tooBig, pos)) continue;
                bool lured = never != null && DistractRoute.Draws(name, ignored, never, tooBig, ignoredTooBig);
                bool attacks = SlimeCombat.Attacks(name, goo.Kind, tooBig, ignored, ignoredTooBig, harmless);
                if (!lured && !attacks) continue;

                var flat = monster.transform.position - pos;
                flat.y = 0f;
                float dist = flat.magnitude;
                if (dist > SlimeCombat.MeetRange) continue;
                if (!CanSee(monster, pos)) continue;

                // A too-big Distraction Slime is held, never hurt, by the monsters it distracts.
                if (lured && goo.IsTooBig)
                {
                    if (dist <= SlimeCombat.Reach(name)) goo.BeginHold(monster);
                    continue;
                }
                if (!attacks) continue;
                if (!goo.DistractActive) // the job steers the monster itself
                {
                    goo.ShowScared();
                    try { Steer(monster, pos); }
                    catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Monster steer problem: {e.Message}"); }
                }

                if (dist > SlimeCombat.Reach(name)) continue;
                if (NextHit.TryGetValue(monster, out var next) && Time.time < next) continue;
                NextHit[monster] = Time.time + SlimeCombat.HitCooldownSeconds;
                goo.TakeHit(cfg.MonsterHitDamage.Value, monster);
                if (goo.isEnemyDead) return;
            }
        }

        /// <summary>A too-big Rescue Slime eats a listed spider that attacks it or comes close. An eaten spider deals no hit.</summary>
        private static bool TryEatSpider(BusinessGooAI goo, EnemyAI monster, string? name, ISet<string> ignored, ISet<string> ignoredTooBig, bool tooBig, Vector3 pos)
        {
            if (RescueRules.IsDigesting(goo.DigestUntil, Time.time)) return false;
            var flat = monster.transform.position - pos;
            flat.y = 0f;
            float dist = flat.magnitude;
            bool attacking = SlimeCombat.Attacks(name, goo.Kind, tooBig, ignored, ignoredTooBig) && dist <= SlimeCombat.Reach(name);
            if (!attacking && !CanSee(monster, pos)) return false;
            return RescueEater.TryEat(goo, monster, name, dist, attacking);
        }

        private static bool CanSee(EnemyAI monster, Vector3 slimePos)
        {
            var from = monster.eye != null ? monster.eye.position : monster.transform.position + Vector3.up;
            return !Physics.Linecast(from, slimePos + Vector3.up * 0.4f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Best effort. Only a host-owned monster with no player target is steered.</summary>
        private static void Steer(EnemyAI monster, Vector3 target)
        {
            if (!monster.IsOwner) return;
            if (monster is RadMechAI) return; // its own threat logic moves it
            if (monster.targetPlayer != null) return;
            if (monster is MouthDogAI dog)
            {
                dog.EnrageDogOnLocalClient(target, 0f, false, false);
                return;
            }
            if (monster is ForestGiantAI giant && giant.chasingPlayer != null) return;
            monster.SetDestinationToPosition(target);
        }
    }
}
