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
        private Transform? _glow;
        private Renderer? _glowRend;
        private float _shown = -1f, _shownWidth = -1f;
        private bool _on;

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
