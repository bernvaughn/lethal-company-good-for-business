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
            HurtSoundClientRpc(SizeStage.Value, SizeConfig.MaxStage);
        }

        private static UnityEngine.Audio.AudioMixerGroup? _enemyGroup;

        /// <summary>The mixer group vanilla monsters use for their sounds, else the ship's 3D group, else none.</summary>
        internal static UnityEngine.Audio.AudioMixerGroup? EnemySfxGroup()
        {
            if (_enemyGroup != null) return _enemyGroup;
            var round = StartOfRound.Instance;
            string from = "";
            if (round?.levels != null)
            {
                foreach (var level in round.levels)
                {
                    if (level?.Enemies == null) continue;
                    foreach (var e in level.Enemies)
                    {
                        var ai = e?.enemyType?.enemyPrefab != null ? e.enemyType.enemyPrefab.GetComponent<EnemyAI>() : null;
                        var g = ai != null && ai.creatureSFX != null ? ai.creatureSFX.outputAudioMixerGroup : null;
                        if (g == null) continue;
                        _enemyGroup = g;
                        from = e!.enemyType.enemyName;
                        break;
                    }
                    if (_enemyGroup != null) break;
                }
            }
            if (_enemyGroup == null && round != null && round.ship3DAudio != null)
            {
                _enemyGroup = round.ship3DAudio.outputAudioMixerGroup;
                from = "ship3DAudio";
            }
            if (_enemyGroup != null && ModLog.DebugOn)
                ModLog.Debug($"Hurt sound mixer group: {_enemyGroup.name} (from {from})");
            return _enemyGroup;
        }

        [ClientRpc]
        private void HurtSoundClientRpc(int stage, int maxStage)
        {
            try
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
                        _hurtAudio.outputAudioMixerGroup = EnemySfxGroup();
                    }
                    int st = System.Math.Max(0, stage);
                    int key = System.Math.Max(0, maxStage) * 64 + st;
                    if (!HurtClips.TryGetValue(key, out var clip) || clip == null)
                    {
                        var data = HurtNote.Samples(HurtNote.StartHz(st, maxStage));
                        clip = AudioClip.Create("GfbHurtNote" + key, data.Length, 1, HurtNote.SampleRate, false);
                        clip.SetData(data, 0);
                        HurtClips[key] = clip;
                    }
                    _hurtAudio.clip = clip;
                    _hurtAudio.volume = Mathf.Clamp01(volume);
                    _hurtAudio.PlayDelayed(HurtNote.DelaySeconds);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Hurt sound failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.HurtSoundClientRpc", faultEx, this);
            }
        }
    }
}
