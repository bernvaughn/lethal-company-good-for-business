using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        internal SlimeNoise LastNoiseKind = SlimeNoise.None;
        internal float LastNoiseAt = -99f;
        internal float LastMonsterHitAt = -99f;

        /// <summary>Host only. This slime makes a noise: hop landing, spit, dance or hurt. Dogs in hearing range may hear it.</summary>
        internal void EmitNoise(SlimeNoise kind)
        {
            if (!IsServer || isEnemyDead) return;
            LastNoiseKind = kind;
            LastNoiseAt = Time.time;
            try { MonsterAttacks.FeedDogs(this, kind); }
            catch (System.Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Slime noise problem: {e.Message}"); }
        }

        /// <summary>Host to all peers. Plays the visible and audible part of a monster's attack on a slime, and a short flinch.</summary>
        internal void ShowMonsterAttack(EnemyAI monster, int style, int phase)
        {
            if (!IsServer || !IsSpawned || monster == null || monster.NetworkObject == null) return;
            MonsterAttackClientRpc(new NetworkObjectReference(monster.NetworkObject), style, phase);
        }

        [ClientRpc]
        private void MonsterAttackClientRpc(NetworkObjectReference monsterRef, int style, int phase)
        {
            try
            {
                if (!monsterRef.TryGet(out var obj)) return;
                var monster = obj.GetComponent<EnemyAI>();
                if (monster == null) return;
                MonsterAttacks.PlayAttackVisual(monster, (AttackStyle)style, (AttackPhase)phase);
                if ((AttackPhase)phase == AttackPhase.Hit && _sync != null && !IsServer)
                    _sync.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Monster attack show failed: {e.Message}");
            }
        }
    }
}
