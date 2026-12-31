using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A thin glowing line made of short additive cylinders, shared by the Lantern searchlight and the Distraction beam.
    /// The pivot is a child of the owner. Point the pivot and call Draw with the length, the width and a level. It can
    /// also carry a small glow sphere at the far end.
    /// </summary>
    internal sealed class BeamLine
    {
        private readonly int _count;
        private readonly Transform[] _segs;
        private readonly Renderer[] _rends;
        private readonly float[] _len;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private Transform? _core;
        private Renderer? _coreRend;
        private float _coreShown = -1f;
        private Transform? _glow;
        private Renderer? _glowRend;
        private float _shown = -1f, _shownWidth = -1f;
        private bool _on;
        private float _coreLen = -1f;

        public bool HaloVisible => _rends.Length > 0 && _rends[0] != null && _rends[0].isVisible;
        public bool CoreVisible => _coreRend != null && _coreRend.isVisible;

        public Transform Pivot { get; }
        public bool IsOn => _on;

        public BeamLine(Transform parent, Vector3 localPosition, string pivotName, string segmentName, int segments, bool endGlow)
        {
            _count = segments;
            _segs = new Transform[segments];
            _rends = new Renderer[segments];
            _len = new float[segments];
            Pivot = new GameObject(pivotName).transform;
            Pivot.SetParent(parent, false);
            Pivot.localPosition = localPosition;
            for (int i = 0; i < segments; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = segmentName;
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                go.transform.SetParent(Pivot, false);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = GlowMaterials.Additive();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                _segs[i] = go.transform;
                _rends[i] = r;
                _len[i] = -1f;
            }
            var cg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cg.name = segmentName + "Core";
            var ccol = cg.GetComponent<Collider>();
            if (ccol != null) Object.Destroy(ccol);
            cg.transform.SetParent(Pivot, false);
            cg.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _coreRend = cg.GetComponent<Renderer>();
            _coreRend.sharedMaterial = GlowMaterials.Core();
            _coreRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _coreRend.receiveShadows = false;
            cg.SetActive(false);
            _core = cg.transform;
            if (endGlow)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = segmentName + "Glow";
                var col = g.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                g.transform.SetParent(Pivot, false);
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = GlowMaterials.Additive();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                g.SetActive(false);
                _glow = g.transform;
                _glowRend = r;
            }
        }

        /// <summary>
        /// Draws the line along the pivot's forward axis. Segment i has colour colors[i] times level. A level of about 0
        /// or a length under 0.1 m hides it. glowSize above 0 shows the end glow at that diameter.
        /// </summary>
        public void Draw(float length, float width, float level, Color[] colors, float glowSize = 0f, Color? glowColor = null)
        {
            if (!(level > 0.0005f && length > 0.1f)) { Hide(); return; }
            float s = Pivot.lossyScale.x;
            if (s < 0.001f) s = 1f;
            bool widthChanged = !Mathf.Approximately(width, _shownWidth);
            for (int i = 0; i < _count; i++)
            {
                var t = _segs[i];
                if (!_on) t.gameObject.SetActive(true);
                if (widthChanged || Mathf.Abs(length - _len[i]) > 0.05f)
                {
                    _len[i] = length;
                    float seg = length / _count;
                    t.localPosition = new Vector3(0f, 0f, (i + 0.5f) * seg / s);
                    t.localScale = new Vector3(width / s, seg * 0.5f / s * 1.02f, width / s);
                }
            }
            _shownWidth = width;
            _on = true;
            if (_core != null && _coreRend != null)
            {
                if (!_core.gameObject.activeSelf) _core.gameObject.SetActive(true);
                if (widthChanged || Mathf.Abs(length - _coreLen) > 0.05f)
                {
                    _coreLen = length;
                    float cw = GlowCore.Width(width) / s;
                    _core.localPosition = new Vector3(0f, 0f, length * 0.5f / s);
                    _core.localScale = new Vector3(cw, length * 0.5f / s, cw);
                }
                float cl = GlowCore.Level(level);
                if (!Mathf.Approximately(cl, _coreShown))
                {
                    _coreShown = cl;
                    var cc = colors[0];
                    float m = Mathf.Max(cc.r, Mathf.Max(cc.g, cc.b));
                    if (m > 0.0001f) cc = cc / m;
                    GlowMaterials.SetCore(_coreRend, _block, cc * cl);
                }
            }
            if (!Mathf.Approximately(level, _shown))
            {
                _shown = level;
                for (int i = 0; i < _count; i++)
                {
                    var col = colors[i] * level;
                    col.a = 1f;
                    SetColor(_rends[i], col);
                }
            }
            if (_glow != null && _glowRend != null)
            {
                bool show = glowSize > 0f;
                if (_glow.gameObject.activeSelf != show) _glow.gameObject.SetActive(show);
                if (show)
                {
                    _glow.localPosition = new Vector3(0f, 0f, length / s);
                    _glow.localScale = Vector3.one * (glowSize / s);
                    var c = (glowColor ?? Color.white) * level;
                    c.a = 1f;
                    SetColor(_glowRend, c);
                }
            }
        }

        private void SetColor(Renderer r, Color col)
        {
            r.GetPropertyBlock(_block);
            _block.SetColor(GlowMaterials.ColorId, col);
            _block.SetColor(GlowMaterials.EmissiveId, col);
            r.SetPropertyBlock(_block);
        }

        public void Hide()
        {
            if (!_on) return;
            for (int i = 0; i < _count; i++) if (_segs[i] != null) _segs[i].gameObject.SetActive(false);
            if (_glow != null) _glow.gameObject.SetActive(false);
            if (_core != null) _core.gameObject.SetActive(false);
            _coreLen = -1f;
            _coreShown = -1f;
            _on = false;
            _shown = -1f;
            _shownWidth = -1f;
        }

        public void Destroy()
        {
            if (Pivot != null) Object.Destroy(Pivot.gameObject);
        }
    }
}
