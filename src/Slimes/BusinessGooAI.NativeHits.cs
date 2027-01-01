using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        internal float LastMonsterHitAt = -99f;

        internal void ReportMonsterHit(EnemyAI monster, string call, int force, bool kill)
        {
            if (!IsSpawned || !monster.IsSpawned) return;
            if (IsServer) ApplyMonsterHit(monster, call, force, kill);
            else if (monster.IsOwner)
                MonsterHitServerRpc(new NetworkObjectReference(monster.NetworkObject), call, force, kill);
        }

        // A Baboon Hawk can be owned by another player. Only that owner can report its hit.
        [ServerRpc(RequireOwnership = false)]
        private void MonsterHitServerRpc(NetworkObjectReference source, string call, int force, bool kill, ServerRpcParams rpc = default)
        {
            try
            {
                if (!source.TryGet(out var obj) || obj.OwnerClientId != rpc.Receive.SenderClientId) return;
                var monster = obj.GetComponent<EnemyAI>();
                if (monster == null || monster is BusinessGooAI || monster is MouthDogAI) return;
                if ((monster.transform.position - transform.position).sqrMagnitude > SlimeCombat.MeetRange * SlimeCombat.MeetRange) return;
                ApplyMonsterHit(monster, call, force, kill);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.MonsterHitServerRpc", faultEx, this);
            }
        }

        internal void ApplyMonsterHit(EnemyAI monster, string call, int force, bool kill)
        {
            if (!IsServer || monster.isEnemyDead || isEnemyDead || Captured || IsFloating) return;
            WakeNap(WakeReason.Hit);
            var cfg = GoodForBusinessPlugin.ModConfig;
            var sets = new ThreatSets(cfg);
            string name = NameOf(monster);
            bool allowed = SlimeCombat.Attacks(name, Kind, sets.NotHostile);
            int damage = SlimeHit.Damage(allowed, SlimeHit.InGrace(Time.time, LastMonsterHitAt), kill, force, cfg.MonsterHitDamage.Value);
            if (damage == 0 || (IsTooBig && Kind == SlimeType.Distraction && DrawsMonster(monster))) return;

            LastMonsterHitAt = Time.time;
            EndDanceStates("the slime is hit");
            TakeHit(damage, monster);
            if (ModLog.DebugOn) ModLog.Debug(SlimeHit.LogLine(name, call, damage, enemyHP));
        }
    }
}
