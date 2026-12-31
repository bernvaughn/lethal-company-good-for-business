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

        public void Run(Transform parent, bool on, float factor, float boost)
        {
            if (!on) { Off(); return; }
            if (_go == null || _pivot == null) Build(parent);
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

        public bool IsOn => _go != null && _go.activeSelf;

        public void Off()
        {
            if (_go != null && _go.activeSelf) _go.SetActive(false);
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
        }
    }
}
