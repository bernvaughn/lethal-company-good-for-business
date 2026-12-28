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
                bool lured = never != null && DistractRoute.Draws(name, ignored, never);
                bool attacks = SlimeCombat.Attacks(name, goo.Kind, tooBig, ignored, ignoredTooBig, harmless);
                if (!lured && !attacks) continue;

                var flat = monster.transform.position - pos;
                flat.y = 0f;
                float dist = flat.magnitude;
                if (dist > SlimeCombat.MeetRange) continue;

                // A gorilla that took the slime as target grabs it with its own grab: no hold, knock-back or offer from here.
                if (Compat.LethalGorilla.IsGorilla(monster) && Compat.LethalGorilla.TargetsSlime(monster, goo)) continue;
                // A too-big Distraction Slime is held, never hurt, by the monsters it distracts.
                if (lured && goo.IsTooBig)
                {
                    if (DistractRoute.HoldsTooBig(name, ignoredTooBig) && dist <= SlimeCombat.Reach(name) && CanSee(monster, pos)) goo.BeginHold(monster);
                    continue;
                }
                if (!attacks) continue;
                if (monster is MouthDogAI) continue; // the dog hears the slime's noise and lunges by itself
                // The monster must notice the slime first. Only an idle monster that is not busy with a player takes it as a target.
                var profile = MonsterAttack.ProfileFor(name);
                bool sees = CanSee(monster, pos);
                var reason = MonsterAttack.Notice(profile, dist, sees, goo.LastNoiseKind, Time.time - goo.LastNoiseAt);
                if (reason == NoticeReason.None) continue;
                if (!goo.DistractActive && !MonsterAttacks.IsBusy(monster)) goo.ShowScared();
                MonsterAttacks.Offer(monster, goo, reason);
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
    }
}
