using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>Host only. This slime makes a noise: hop landing, spit, dance or hurt. Dogs in hearing range may hear it.</summary>
        internal void EmitNoise(SlimeNoise kind)
        {
            if (!IsServer || isEnemyDead) return;
            try { DogBites.FeedDogs(this, kind); }
            catch (System.Exception e) { ModLog.WarnEvery($"Slime noise problem: {e.Message}"); }
        }

        internal void ShowDogBite(MouthDogAI dog)
        {
            if (IsServer && IsSpawned && dog.NetworkObject != null)
                DogBiteClientRpc(new NetworkObjectReference(dog.NetworkObject));
        }

        [ClientRpc]
        private void DogBiteClientRpc(NetworkObjectReference dogRef)
        {
            try
            {
                if (!dogRef.TryGet(out var obj)) return;
                var dog = obj.GetComponent<MouthDogAI>();
                if (dog != null && dog.killPlayerSFX != null && dog.creatureSFX != null)
                    dog.creatureSFX.PlayOneShot(dog.killPlayerSFX);
                if (_sync != null && !IsServer)
                    _sync.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.DogBiteClientRpc", faultEx, this);
            }
        }
    }
}
