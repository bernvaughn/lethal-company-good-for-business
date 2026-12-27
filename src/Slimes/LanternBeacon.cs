using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A thin column of light straight up from a too-big Lantern. No light component, so no shadows.</summary>
    internal sealed class LanternBeacon
    {
        private const float Height = 400f, Width = 0.6f, BaseStrength = 3f;
        private GameObject? _go;
        private Renderer? _renderer;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _shown = -1f;

        public void Run(Transform parent, bool on, float factor, float boost)
        {
            if (!on) { Off(); return; }
            if (_go == null) Build(parent);
            if (!_go!.activeSelf) _go.SetActive(true);
            float s = BaseStrength * factor * boost;
            if (Mathf.Approximately(s, _shown)) return;
            _shown = s;
            var c = GlowMaterials.Lantern * s;
            c.a = 1f;
            _renderer!.GetPropertyBlock(_block);
            _block.SetColor(GlowMaterials.ColorId, c);
            _block.SetColor(GlowMaterials.EmissiveId, c);
            _renderer.SetPropertyBlock(_block);
        }

        public void Off()
        {
            if (_go != null && _go.activeSelf) _go.SetActive(false);
            _shown = -1f;
        }

        private void Build(Transform parent)
        {
            _go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _go.name = "LanternBeacon";
            var col = _go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            _go.transform.SetParent(parent, false);
            _go.transform.localPosition = new Vector3(0f, Height * 0.5f, 0f);
            _go.transform.localScale = new Vector3(Width, Height * 0.5f, Width);
            _renderer = _go.GetComponent<Renderer>();
            _renderer.sharedMaterial = GlowMaterials.Additive();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }
    }
}
