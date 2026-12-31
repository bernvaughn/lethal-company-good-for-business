using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Observe the dog's own hunt. Each lunge can bite one slime at the mouth.</summary>
    public static class DogBites
    {
        private static readonly Dictionary<MouthDogAI, bool> DogBit = new Dictionary<MouthDogAI, bool>();
        private static readonly Dictionary<BusinessGooAI, (MouthDogAI dog, float at)> DogHeard = new Dictionary<BusinessGooAI, (MouthDogAI, float)>();
        private const float DogTargetSeconds = 4f;
        private static int _lastFrame = -1;

        private static string NameOf(EnemyAI m) => m.enemyType != null ? m.enemyType.enemyName : m.GetType().Name;

        public static EnemyAI? TargetOf(BusinessGooAI goo)
        {
            if (DogHeard.TryGetValue(goo, out var heard))
            {
                var dog = heard.dog;
                if (dog != null && !dog.isEnemyDead && Time.time - heard.at < DogTargetSeconds && AttacksSlime(dog, goo) && (dog.currentBehaviourStateIndex >= 1 || dog.inLunge)) return dog;
            }
            return null;
        }

        /// <summary>A slime made a noise. Each host-owned dog in hearing range that attacks this slime hears it through its own hearing.</summary>
        public static void FeedDogs(BusinessGooAI goo, SlimeNoise kind)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return;
            var pos = goo.transform.position;
            float range = SlimeHit.HearingRange(kind);
            foreach (var m in round.SpawnedEnemies)
            {
                var dog = m as MouthDogAI;
                if (dog == null || dog.isEnemyDead || !dog.IsOwner) continue;
                if (dog.currentBehaviourStateIndex > 1 || dog.inLunge || dog.endingLunge) continue;
                if (Vector3.Distance(dog.transform.position, pos) > range) continue;
                if (!AttacksSlime(dog, goo)) continue;
                dog.DetectNoise(pos, 0.6f, 0, 50000 + (int)(goo.NetworkObjectId % 10000));
                DogHeard[goo] = (dog, Time.time);
            }
        }

        private static bool AttacksSlime(EnemyAI monster, BusinessGooAI goo)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            return SlimeCombat.Attacks(NameOf(monster), goo.Kind, SlimeCombat.ParseNamesCached(cfg.CreaturesNotHostileToPlayers.Value));
        }

        /// <summary>Once per frame on the host.</summary>
        public static void Tick()
        {
            if (Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;
            try
            {
                TickDogs();
            }
            catch (Exception e) { ModLog.WarnEvery($"Dog bite tick problem: {e.Message}"); }
        }

        private static void TickDogs()
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return;
            foreach (var m in round.SpawnedEnemies)
            {
                var dog = m as MouthDogAI;
                if (dog == null || dog.isEnemyDead || !dog.IsOwner) continue;
                if (!dog.inLunge) { DogBit.Remove(dog); continue; }
                DogBit.TryGetValue(dog, out bool bit);
                if (bit || dog.mouthGrip == null) continue;
                var mouth = dog.mouthGrip.position;
                BusinessGooAI? best = null;
                float bestD = SlimeHit.DogBiteReach;
                foreach (var goo in GooSpawner.Live)
                {
                    if (goo == null || goo.isEnemyDead || goo.Captured || goo.IsFloating) continue;
                    float d = Vector3.Distance(goo.transform.position + Vector3.up * 0.3f, mouth);
                    if (d > bestD) continue;
                    if (!AttacksSlime(dog, goo) && !Lures(dog, goo)) continue;
                    best = goo; bestD = d;
                }
                if (best == null) continue;
                DogBit[dog] = true;
                Bite(dog, best);
            }
        }

        private static bool Lures(EnemyAI dog, BusinessGooAI goo)
        {
            if (goo.Kind != SlimeType.Distraction) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            return DistractRoute.Draws(NameOf(dog), BusinessGooAI.NeverDrawn(cfg));
        }

        private static void Bite(MouthDogAI dog, BusinessGooAI goo)
        {
            goo.ShowDogBite(dog);
            if (goo.Kind == SlimeType.Distraction && goo.IsTooBig && Lures(dog, goo))
            {
                goo.BeginHold(dog); // held, not hurt
                return;
            }
            goo.ApplyMonsterHit(dog, "lunge", 0, true);
        }
    }
}
