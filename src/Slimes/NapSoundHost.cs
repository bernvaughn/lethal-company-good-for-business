using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Every client. A soft, slow breath from the nearest four napping slimes, 3D, about 10 m with a gentle linear rolloff. Four pooled audio sources are moved
    /// to the picked slimes, so a herd never drones. The clips are made in code, as the bounce sound is.
    /// </summary>
    internal sealed class NapSoundHost : MonoBehaviour
    {
        private const float Volume = NapVoices.Volume, FadeSeconds = 0.5f, PickSeconds = 0.5f;
        internal static readonly List<BabySlime> Sleepers = new List<BabySlime>();
        private static readonly AudioClip?[] Clips = new AudioClip?[NapSnore.Variants];
        private readonly AudioSource?[] _sources = new AudioSource?[NapVoices.Max];
        private readonly BabySlime?[] _assigned = new BabySlime?[NapVoices.Max];
        private readonly int[] _playing = new int[NapVoices.Max];
        private float _nextPick;
        private float[] _distances = new float[16];

        public static void Register(BabySlime s) { if (!Sleepers.Contains(s)) Sleepers.Add(s); }
        public static void Unregister(BabySlime s) => Sleepers.Remove(s);

        private static AudioClip Clip(int variant)
        {
            var c = Clips[variant];
            if (c != null) return c;
            var data = NapSnore.Samples(variant);
            c = AudioClip.Create("GfbNapBreath" + variant, data.Length, 1, NapSnore.SampleRate, false);
            c.SetData(data, 0);
            Clips[variant] = c;
            return c;
        }

        private AudioSource Source(int i)
        {
            var s = _sources[i];
            if (s != null) return s;
            var go = new GameObject("NapSFX" + i);
            go.transform.SetParent(transform, false);
            s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = NapVoices.MinMeters;
            s.maxDistance = NapVoices.AudibleMeters;
            s.volume = 0f;
            s.outputAudioMixerGroup = BusinessGooAI.EnemySfxGroup();
            _sources[i] = s;
            return s;
        }

        private void Update()
        {
            try
            {
                if (Sleepers.Count == 0 && AllIdle()) return;
                if (Time.time >= _nextPick) { _nextPick = Time.time + PickSeconds; Pick(); }
                float step = Time.deltaTime / FadeSeconds * Volume;
                for (int i = 0; i < _sources.Length; i++)
                {
                    var src = _sources[i];
                    if (src == null) continue;
                    var s = _assigned[i];
                    if (s != null && s.Napping && s.isActiveAndEnabled)
                    {
                        src.transform.position = s.transform.position;
                        src.volume = Mathf.MoveTowards(src.volume, Volume, step);
                    }
                    else
                    {
                        _assigned[i] = null;
                        src.volume = Mathf.MoveTowards(src.volume, 0f, step);
                        if (src.volume <= 0f && src.isPlaying) src.Stop();
                    }
                }
            }
            catch (System.Exception faultEx) { ModFault.Report("NapSoundHost.Update", faultEx); }
        }

        private bool AllIdle()
        {
            foreach (var s in _sources) if (s != null && s.isPlaying) return false;
            return true;
        }

        private void Pick()
        {
            var round = StartOfRound.Instance;
            var listener = round != null && round.audioListener != null ? round.audioListener.transform : null;
            if (listener == null) return;
            int n = Sleepers.Count;
            if (_distances.Length < n) _distances = new float[n + 8];
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Sleepers[i] != null ? Vector3.Distance(Sleepers[i].transform.position, listener.position) : float.MaxValue;
            for (int k = 0; k < _playing.Length; k++) _playing[k] = _assigned[k] != null ? Sleepers.IndexOf(_assigned[k]!) : -1;
            var picked = NapVoices.Pick(d, NapVoices.Max, NapVoices.Range, _playing);
            // Slimes that already have a source keep it. The others take a free source.
            var keep = new HashSet<BabySlime>();
            foreach (int i in picked) keep.Add(Sleepers[i]);
            for (int k = 0; k < _assigned.Length; k++)
                if (_assigned[k] != null && !keep.Contains(_assigned[k]!)) _assigned[k] = null;
            foreach (int i in picked)
            {
                var s = Sleepers[i];
                if (System.Array.IndexOf(_assigned, s) >= 0) continue;
                for (int k = 0; k < _assigned.Length; k++)
                {
                    if (_assigned[k] != null) continue;
                    var src = Source(k);
                    ulong id = s.SlimeId;
                    _assigned[k] = s;
                    src.clip = Clip(NapSnore.VariantFor(id));
                    src.pitch = NapSnore.Pitch(id);
                    src.transform.position = s.transform.position;
                    src.volume = 0f;
                    src.Play();
                    if (ModLog.DebugOn) ModLog.DebugRepeat("nap|voice", NapVoices.LogText(id, d[i], Volume * NapVoices.Gain(d[i])), 5);
                    src.time = NapSnore.StartFraction(id) * src.clip.length * 0.99f;
                    break;
                }
            }
        }
    }
}
