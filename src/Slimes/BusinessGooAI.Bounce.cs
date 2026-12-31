using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        private static readonly Dictionary<int, AudioClip> BounceClips = new Dictionary<int, AudioClip>();
        private AudioSource? _bounceAudio;
        private float _lastBounceRpc = -10f;

        /// <summary>A player's game says it bounced on this slime. The host shows it to everyone. Health, path and job stay as they are.</summary>
        [ServerRpc(RequireOwnership = false)]
        internal void BounceServerRpc(float strength)
        {
            try
            {
                if (!IsServer || !IsSpawned || isEnemyDead) return;
                if (Time.time - _lastBounceRpc < 0.2f) return;
                _lastBounceRpc = Time.time;
                if (float.IsNaN(strength)) strength = 0f;
                BounceClientRpc(Mathf.Clamp01(strength), SizeStage.Value, SizeConfig.MaxStage);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.BounceServerRpc", faultEx, this);
            }
        }

        [ClientRpc]
        private void BounceClientRpc(float strength, int stage, int maxStage)
        {
            try
            {
                try
                {
                    GetComponent<BabySlime>()?.StartBounce(strength);
                    float volume = BounceBoing.Volume(GoodForBusinessPlugin.ModConfig.BounceSoundVolume.Value, strength);
                    if (volume <= 0f) return;
                    if (_bounceAudio == null)
                    {
                        var go = new GameObject("BounceSFX");
                        go.transform.SetParent(transform, false);
                        _bounceAudio = go.AddComponent<AudioSource>();
                        _bounceAudio.playOnAwake = false;
                        _bounceAudio.spatialBlend = 1f;
                        _bounceAudio.rolloffMode = AudioRolloffMode.Linear;
                        _bounceAudio.minDistance = BounceBoing.MinDistance;
                        _bounceAudio.maxDistance = BounceBoing.MaxDistance;
                        _bounceAudio.outputAudioMixerGroup = EnemySfxGroup();
                    }
                    int st = System.Math.Max(0, stage);
                    int key = System.Math.Max(0, maxStage) * 64 + st;
                    if (!BounceClips.TryGetValue(key, out var clip) || clip == null)
                    {
                        var data = BounceBoing.Samples(BounceBoing.BaseHz(st, maxStage));
                        clip = AudioClip.Create("GfbBounceBoing" + key, data.Length, 1, BounceBoing.SampleRate, false);
                        clip.SetData(data, 0);
                        BounceClips[key] = clip;
                    }
                    _bounceAudio.clip = clip;
                    _bounceAudio.volume = volume;
                    _bounceAudio.Play();
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Bounce effect failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.BounceClientRpc", faultEx, this);
            }
        }
    }
}
