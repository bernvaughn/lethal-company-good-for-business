using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Every client. A small code-built "Zzz" over the nearest eight nappers within 40 m of the camera. Pooled quads, one shared
    /// unlit material. Far nappers cost one distance check every half second and nothing else.
    /// </summary>
    internal sealed class NapZzzHost : MonoBehaviour
    {
        private const float PickSeconds = 0.5f;
        private const int TexSize = 32;
        private sealed class Mark
        {
            public Transform T = null!;
            public Renderer R = null!;
            public BabySlime? Owner;
            public float Born = -100f;
            public int Index;
            public SlimeType Kind;
            public float Scale = 1f;
            public bool Live;
        }
        private static Material? _mat;
        private static MaterialPropertyBlock? _block;
        private readonly Mark[] _marks = new Mark[NapZzz.MaxSlimes * NapZzz.MarksPerSlime];
        private readonly Dictionary<BabySlime, float> _next = new Dictionary<BabySlime, float>();
        private readonly Dictionary<BabySlime, int> _count = new Dictionary<BabySlime, int>();
        private List<BabySlime> _picked = new List<BabySlime>();
        private float _nextPick;
        private int _live;

        private static Material? Material_()
        {
            if (_mat != null) return _mat;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var ink = NapZzz.GlyphTexels(TexSize);
            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "GfbNapZ" };
            var px = new Color32[TexSize * TexSize];
            for (int i = 0; i < px.Length; i++)
                px[i] = ink[i] ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _mat = new Material(shader) { name = "GfbNapZ", mainTexture = tex };
            return _mat;
        }

        private Mark? Free()
        {
            for (int i = 0; i < _marks.Length; i++)
            {
                var m = _marks[i];
                if (m == null)
                {
                    var mat = Material_();
                    if (mat == null) return null;
                    var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    go.name = "NapZ" + i;
                    var col = go.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    go.transform.SetParent(transform, false);
                    var r = go.GetComponent<Renderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    go.SetActive(false);
                    m = _marks[i] = new Mark { T = go.transform, R = r };
                }
                if (!m.Live) return m;
            }
            return null;
        }

        private void Update()
        {
            try
            {
                var sleepers = NapSoundHost.Sleepers;
                if (sleepers.Count == 0 && _live == 0) return;
                using var timer = FrameWatch.Time("nap zzz");
                var round = StartOfRound.Instance;
                var cam = round != null && round.activeCamera != null ? round.activeCamera.transform : null;
                if (cam == null) return;
                float now = Time.time;
                if (now >= _nextPick) { _nextPick = now + PickSeconds; PickNear(sleepers, cam.position); }
                foreach (var s in _picked)
                {
                    if (s == null || !s.Napping || !s.isActiveAndEnabled) continue;
                    if (_count.TryGetValue(s, out int c) && c >= NapZzz.MaxAlive) continue;
                    if (!_next.TryGetValue(s, out float due)) { due = now + NapZzz.Interval(s.SlimeId) * 0.5f; _next[s] = due; }
                    if (now < due) continue;
                    var m = Free();
                    _next[s] = now + NapZzz.Interval(s.SlimeId);
                    if (m == null) continue;
                    m.Owner = s; m.Born = now; m.Live = true; m.Kind = s.NapKind; m.Scale = s.NapBodyScale;
                    m.Index = _count.TryGetValue(s, out int n) ? n : 0;
                    _count[s] = m.Index + 1;
                    m.T.gameObject.SetActive(true);
                }
                _block ??= new MaterialPropertyBlock();
                _live = 0;
                foreach (var m in _marks)
                {
                    if (m == null || !m.Live) continue;
                    float age = now - m.Born;
                    if (age >= NapZzz.LifeSeconds || m.Owner == null)
                    {
                        m.Live = false; m.T.gameObject.SetActive(false);
                        if (m.Owner != null && _count.TryGetValue(m.Owner, out int c)) _count[m.Owner] = System.Math.Max(0, c - 1);
                        continue;
                    }
                    _live++;
                    var head = m.Owner.NapHeadTop;
                    var off = NapZzz.Offset(age, m.Scale, m.Index);
                    float size = NapZzz.Size(age, m.Scale);
                    m.T.position = head + cam.right * off.X + Vector3.up * (off.Y + 0.1f * size);
                    // A Unity quad shows its face to a viewer looking along its +Z, so the camera rotation is the right billboard.
                    // Do not parent the marks to a slime (flip, squash, slope and stack would reach them).
                    m.T.rotation = cam.rotation;
                    m.T.localScale = new Vector3(size, size, 1f);
                    var col = NapZzz.Color(m.Kind);
                    _block.SetColor("_Color", new Color(col.R, col.G, col.B, NapZzz.Alpha(age)));
                    m.R.SetPropertyBlock(_block);
                }
            }
            catch (System.Exception faultEx) { ModFault.Report("NapZzzHost.Update", faultEx); }
        }

        private void PickNear(List<BabySlime> sleepers, Vector3 eye)
        {
            int n = sleepers.Count;
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = sleepers[i] != null ? Vector3.Distance(sleepers[i].transform.position, eye) : float.MaxValue;
            var idx = NapVoices.Pick(d, NapZzz.MaxSlimes, NapZzz.Range, null);
            _picked = new List<BabySlime>(idx.Length);
            foreach (int i in idx) { var sl = sleepers[i]; if (sl != null) _picked.Add(sl); }
            // forget slimes that left the list
            var gone = new List<BabySlime>();
            foreach (var k in _next.Keys) if (!sleepers.Contains(k)) gone.Add(k);
            foreach (var k in gone) { _next.Remove(k); _count.Remove(k); }
        }
    }
}
