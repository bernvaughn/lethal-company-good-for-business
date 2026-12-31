using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A thin column of light straight up from a too-big Lantern. No light component, so no shadows.</summary>
    internal sealed class LanternBeacon
    {
        private const float Height = 400f, Width = 0.6f, BaseStrength = 3f;
        private GameObject? _go;
        private Transform? _pivot;
        private Vector3 _aimPos;
        private Quaternion _aimRot = Quaternion.identity;
        private bool _aimed;
        private Renderer? _renderer;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _shown = -1f;
        private Renderer? _coreRenderer;
        private GameObject? _core;

        public bool HaloVisible => _renderer != null && _renderer.isVisible;
        public bool CoreVisible => _coreRenderer != null && _coreRenderer.isVisible;
        public Renderer? HaloRenderer => _renderer;

        public void Run(Transform parent, bool on, float factor, float boost)
        {
            if (!on) { Off(); return; }
            if (_go == null || _pivot == null) Build(parent);
            if (!_go!.activeSelf) _go.SetActive(true);
            if (_core != null && !_core.activeSelf) _core.SetActive(true);
            float s = BaseStrength * factor * boost;
            if (Mathf.Approximately(s, _shown)) return;
            _shown = s;
            var c = GlowMaterials.Lantern * s;
            c.a = 1f;
            _renderer!.GetPropertyBlock(_block);
            _block.SetColor(GlowMaterials.ColorId, c);
            _block.SetColor(GlowMaterials.EmissiveId, c);
            _renderer.SetPropertyBlock(_block);
            if (_coreRenderer != null) GlowMaterials.SetCore(_coreRenderer, _block, GlowMaterials.Lantern * GlowCore.Level(s));
        }

        public bool IsOn => _go != null && _go.activeSelf;

        public void Off()
        {
            if (_go != null && _go.activeSelf) _go.SetActive(false);
            if (_core != null && _core.activeSelf) _core.SetActive(false);
            _shown = -1f;
            _aimed = false;
        }

        /// <summary>Turns the beam about the body centre. Writes only when the pose changed.</summary>
        public void Aim(Vector3 centre, Quaternion tilt)
        {
            if (_pivot == null || _go == null || !_go.activeSelf) return;
            if (_aimed && _aimPos == centre && _aimRot == tilt) return;
            _aimed = true; _aimPos = centre; _aimRot = tilt;
            _pivot.SetPositionAndRotation(centre, tilt);
        }

        private void Build(Transform parent)
        {
            var pivot = new GameObject("LanternBeaconPivot");
            pivot.transform.SetParent(parent, false);
            _pivot = pivot.transform;
            _aimed = false;
            _go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _go.name = "LanternBeacon";
            var col = _go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            _go.transform.SetParent(_pivot, false);
            _go.transform.localPosition = new Vector3(0f, Height * 0.5f, 0f);
            _go.transform.localScale = new Vector3(Width, Height * 0.5f, Width);
            _renderer = _go.GetComponent<Renderer>();
            _renderer.sharedMaterial = GlowMaterials.Additive();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "LanternBeaconCore";
            var ccol = core.GetComponent<Collider>();
            if (ccol != null) Object.Destroy(ccol);
            core.transform.SetParent(_pivot, false);
            core.transform.localPosition = new Vector3(0f, Height * 0.5f, 0f);
            float cw = GlowCore.Width(Width);
            core.transform.localScale = new Vector3(cw, Height * 0.5f, cw);
            _coreRenderer = core.GetComponent<Renderer>();
            _coreRenderer.sharedMaterial = GlowMaterials.Core();
            _coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _coreRenderer.receiveShadows = false;
            _core = core;
        }
    }
}
