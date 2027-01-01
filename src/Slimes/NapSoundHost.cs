using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Every client. Soft sleepy bubbles from the nearest four napping slimes, 3D, about 10 m with a gentle linear rolloff. Four pooled audio sources are moved
    /// to the picked slimes, so a herd never drones. The clips are made in code, as the bounce sound is.
    /// </summary>
    internal sealed class NapSoundHost : MonoBehaviour
    {
        private const float FadeSeconds = 0.5f, PickSeconds = 0.5f;
        internal static readonly List<BabySlime> Sleepers = new List<BabySlime>();
        private static readonly AudioClip?[] Clips = new AudioClip?[NapSnore.Variants];
        private readonly AudioSource?[] _sources = new AudioSource?[NapVoices.Max];
        private readonly BabySlime?[] _assigned = new BabySlime?[NapVoices.Max];
        private readonly int[] _playing = new int[NapVoices.Max];
        private float _nextPick;
        private float _volume = NapVoices.VolumeDefault;
        private bool _clipBuilt;
        // Yawn requests of this frame, and four one-shot sources for them.
        private static readonly List<(BabySlime slime, float delay)> YawnAsks = new List<(BabySlime, float)>();
        private static readonly AudioClip?[] YawnClips = new AudioClip?[NapYawn.Variants];
        private readonly AudioSource?[] _yawnSources = new AudioSource?[NapVoices.Max];
        private float[] _distances = new float[16];

        public static void Register(BabySlime s) { if (!Sleepers.Contains(s)) Sleepers.Add(s); }
        public static void Unregister(BabySlime s) => Sleepers.Remove(s);

        /// <summary>Asks for a soft yawn at a waking slime. Only the nearest few of the frame play. Look only: nothing waits for it.</summary>
        public static void Yawn(BabySlime s, float delay) => YawnAsks.Add((s, delay));

        private static AudioClip YawnClip(int variant)
        {
            var c = YawnClips[variant];
            if (c != null) return c;
            var data = NapYawn.Samples(variant);
            c = AudioClip.Create("GfbNapYawn" + variant, data.Length, 1, NapYawn.SampleRate, false);
            c.SetData(data, 0);
            YawnClips[variant] = c;
            return c;
        }

        private void PlayYawns()
        {
            var round = StartOfRound.Instance;
            var listener = round != null && round.audioListener != null ? round.audioListener.transform : null;
            int n = YawnAsks.Count;
            _volume = NapVoices.SourceVolume(GoodForBusinessPlugin.ModConfig.NapSoundVolume.Value);
            if (_volume <= 0f) n = 0;
            if (listener != null && n > 0)
            {
                var d = new float[n];
                for (int i = 0; i < n; i++) d[i] = YawnAsks[i].slime != null ? Vector3.Distance(YawnAsks[i].slime.transform.position, listener.position) : float.MaxValue;
                foreach (int i in NapVoices.Pick(d, NapVoices.Max, NapVoices.Range, null))
                {
                    var ask = YawnAsks[i];
                    for (int k = 0; k < _yawnSources.Length; k++)
                    {
                        var src = _yawnSources[k];
                        if (src == null)
                        {
                            var go = new GameObject("NapYawnSFX" + k);
                            go.transform.SetParent(transform, false);
                            src = go.AddComponent<AudioSource>();
                            src.playOnAwake = false;
                            src.spatialBlend = 1f;
                            src.rolloffMode = AudioRolloffMode.Linear;
                            src.minDistance = NapVoices.MinMeters;
                            src.maxDistance = NapVoices.AudibleMeters;
                            src.outputAudioMixerGroup = BusinessGooAI.EnemySfxGroup();
                            _yawnSources[k] = src;
                        }
                        if (src.isPlaying) continue; // a busy pool drops the request
                        ulong id = ask.slime.SlimeId;
                        src.transform.position = ask.slime.transform.position;
                        src.clip = YawnClip((int)(id % (ulong)NapYawn.Variants));
                        src.pitch = NapSnore.Pitch(id);
                        src.volume = _volume;
                        src.PlayDelayed(ask.delay);
                        break;
                    }
                }
            }
            YawnAsks.Clear();
        }

        /// <summary>The loop clip, or null when another clip was built in this pass already (one build per pass).</summary>
        private AudioClip? Clip(int variant)
        {
            var c = Clips[variant];
            if (c != null) return c;
            if (_clipBuilt) return null;
            _clipBuilt = true;
            var data = NapSnore.Samples(variant);
            c = AudioClip.Create("GfbNapBubble" + variant, data.Length, 1, NapSnore.SampleRate, false);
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
                if (YawnAsks.Count > 0) PlayYawns();
                if (Sleepers.Count == 0 && AllIdle()) return;
                if (Time.time >= _nextPick) { _nextPick = Time.time + PickSeconds; Pick(); }
                float step = Time.deltaTime / FadeSeconds * Mathf.Max(_volume, 0.05f);
                for (int i = 0; i < _sources.Length; i++)
                {
                    var src = _sources[i];
                    if (src == null) continue;
                    var s = _assigned[i];
                    if (s != null && s.Napping && s.isActiveAndEnabled)
                    {
                        src.transform.position = s.transform.position;
                        src.volume = Mathf.MoveTowards(src.volume, _volume, step);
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
            foreach (var s in _yawnSources) if (s != null && s.isPlaying) return false;
            return true;
        }

        private void Pick()
        {
            var round = StartOfRound.Instance;
            var listener = round != null && round.audioListener != null ? round.audioListener.transform : null;
            if (listener == null) return;
            _volume = NapVoices.SourceVolume(GoodForBusinessPlugin.ModConfig.NapSoundVolume.Value);
            _clipBuilt = false;
            int n = Sleepers.Count;
            if (_distances.Length < n) _distances = new float[n + 8];
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Sleepers[i] != null ? Vector3.Distance(Sleepers[i].transform.position, listener.position) : float.MaxValue;
            for (int k = 0; k < _playing.Length; k++) _playing[k] = _assigned[k] != null ? Sleepers.IndexOf(_assigned[k]!) : -1;
            var picked = _volume <= 0f ? new int[0] : NapVoices.Pick(d, NapVoices.Max, NapVoices.Range, _playing);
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
                    ulong id = s.SlimeId;
                    var clip = Clip(NapSnore.VariantFor(id));
                    if (clip == null) break; // built next pass
                    var src = Source(k);
                    _assigned[k] = s;
                    src.clip = clip;
                    src.pitch = NapSnore.Pitch(id);
                    src.transform.position = s.transform.position;
                    src.volume = 0f;
                    src.Play();
                    if (ModLog.DebugOn) ModLog.DebugRepeat("nap|voice", NapVoices.LogText(id, d[i], _volume * NapVoices.Gain(d[i])), 5);
                    src.time = NapSnore.StartFraction(id) * src.clip.length * 0.99f;
                    break;
                }
            }
        }
    }
}
