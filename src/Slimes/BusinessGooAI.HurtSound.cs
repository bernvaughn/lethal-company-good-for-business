using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        internal static readonly HurtSoundGate HurtGate = new HurtSoundGate();
        private static readonly Dictionary<int, AudioClip> HurtClips = new Dictionary<int, AudioClip>();
        private AudioSource? _hurtAudio;

        /// <summary>Host only. A hit that did not kill. The host applies the rate limits, so every peer hears the same set.</summary>
        private void PlayHurtForAll()
        {
            if (!IsServer || !IsSpawned) return;
            if (!HurtGate.TryStart((int)NetworkObjectId, Time.time)) return;
            HurtSoundClientRpc(SizeStage.Value);
        }

        [ClientRpc]
        private void HurtSoundClientRpc(int stage)
        {
            try
            {
                if (isEnemyDead) return;
                float volume = GoodForBusinessPlugin.ModConfig.HurtSoundVolume.Value;
                if (volume <= 0f) return;
                if (_hurtAudio == null)
                {
                    var go = new GameObject("HurtSFX");
                    go.transform.SetParent(transform, false);
                    _hurtAudio = go.AddComponent<AudioSource>();
                    _hurtAudio.playOnAwake = false;
                    _hurtAudio.spatialBlend = 1f;
                    _hurtAudio.rolloffMode = AudioRolloffMode.Linear;
                    _hurtAudio.minDistance = HurtNote.MinDistance;
                    _hurtAudio.maxDistance = HurtNote.MaxDistance;
                    var round = StartOfRound.Instance;
                    if (round != null && round.ship3DAudio != null)
                        _hurtAudio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
                }
                int key = System.Math.Max(0, stage);
                if (!HurtClips.TryGetValue(key, out var clip) || clip == null)
                {
                    var data = HurtNote.Samples(HurtNote.StartHz(key));
                    clip = AudioClip.Create("GfbHurtNote" + key, data.Length, 1, HurtNote.SampleRate, false);
                    clip.SetData(data, 0);
                    HurtClips[key] = clip;
                }
                _hurtAudio.PlayOneShot(clip, Mathf.Clamp01(volume));
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Hurt sound failed: {e.Message}");
            }
        }
    }
}
