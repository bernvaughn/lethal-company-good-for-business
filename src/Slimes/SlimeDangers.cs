using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Patches;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host-side rescue, decoy holds and fear. Contact damage comes from the enemy itself.</summary>
    public static class SlimeDangers
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        // One list of the non-slime enemies for the whole frame. Every slime's scan in that frame reads it.
        private static readonly List<EnemyAI> Monsters = new List<EnemyAI>();
        private static int _snapshotFrame = -1;

        private static List<EnemyAI> Snapshot(RoundManager round)
        {
            int frame = Time.frameCount;
            if (frame != _snapshotFrame)
            {
                _snapshotFrame = frame;
                Monsters.Clear();
                var all = round.SpawnedEnemies;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && !(all[i] is BusinessGooAI)) Monsters.Add(all[i]);
            }
            return Monsters;
        }

        public static void Scan(BusinessGooAI goo)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool tooBig = goo.IsTooBig;
            var pos = goo.transform.position;
            bool eater = goo.Kind == Core.SlimeType.Rescue && goo.IsTooBig && !RescueRules.IsDigesting(goo.DigestUntil, Time.time);
            var notHostile = SlimeCombat.ParseNamesCached(cfg.CreaturesNotHostileToPlayers.Value);
            var never = goo.Kind == SlimeType.Distraction ? BusinessGooAI.NeverDrawn(cfg) : null;

            var monsters = Snapshot(round);
            for (int i = 0; i < monsters.Count; i++)
            {
                var monster = monsters[i];
                if (monster == null || monster == goo || monster.isEnemyDead) continue;
                var name = monster.enemyType != null ? monster.enemyType.enemyName : null;
                if (ModLog.DebugOn && name != null && Seen.Add(name))
                    ModLog.Debug($"Monster seen: '{name}'");
                if (eater && TryEatSpider(goo, monster, name, notHostile, pos)) continue;
                bool lured = never != null && DistractRoute.Draws(name, never);
                bool attacks = SlimeCombat.CanHurt(name, goo.Kind, notHostile, NativeHits.CanAttack(monster));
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
                    if (dist <= SlimeCombat.Reach(name) && CanSee(monster, pos)) goo.BeginHold(monster);
                    continue;
                }
                if (attacks && !goo.DistractActive && CanSee(monster, pos)) goo.ShowScared();
            }
        }

        /// <summary>A too-big Rescue Slime eats a listed spider that attacks it or comes close. An eaten spider deals no hit.</summary>
        private static bool TryEatSpider(BusinessGooAI goo, EnemyAI monster, string? name, ISet<string> notHostile, Vector3 pos)
        {
            if (RescueRules.IsDigesting(goo.DigestUntil, Time.time)) return false;
            var flat = monster.transform.position - pos;
            flat.y = 0f;
            float dist = flat.magnitude;
            bool attacking = NativeHits.CanAttack(monster) && SlimeCombat.Attacks(name, goo.Kind, notHostile) && dist <= SlimeCombat.Reach(name);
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
