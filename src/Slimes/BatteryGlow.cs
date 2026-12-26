using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The glow of a Battery Slime. It runs on every peer and reads the synced charge. A per-renderer
    /// property block scales the emissive colour, so the shared material cache stays shared.
    /// A small bright core on the crown follows the same charge.
    /// </summary>
    public class BatteryGlow : MonoBehaviour
    {
        private static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");

        private SlimeNetworkSync? _sync;
        private Renderer? _body;
        private Renderer? _core;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _shown = -1f;
        private float _shownStrength = -1f;

        private void Awake()
        {
            _sync = GetComponentInParent<SlimeNetworkSync>();
        }

        private void Build()
        {
            _body = GetComponentInParent<BabySlime>()?.BodyRenderer ?? GetComponentInChildren<MeshRenderer>();
            if (_body == null) return;
            var filter = _body.GetComponent<MeshFilter>();
            var bounds = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds : new Bounds(Vector3.up * 0.5f, Vector3.one);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BatteryCore";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(_body.transform, false);
            go.transform.localPosition = new Vector3(bounds.center.x, bounds.max.y * 0.92f, bounds.center.z);
            go.transform.localScale = Vector3.one * Mathf.Max(0.05f, bounds.size.y * 0.22f);
            _core = go.GetComponent<Renderer>();
            var shader = Shader.Find("HDRP/Lit");
            if (shader != null && _core != null)
            {
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.8f, 1f, 0.3f));
                if (mat.HasProperty("_UseEmissiveIntensity")) mat.SetFloat("_UseEmissiveIntensity", 0f);
                mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                _core.sharedMaterial = mat;
            }
            if (_core != null) _core.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Color ToColor((float R, float G, float B) c) => new Color(c.R, c.G, c.B);

        private void Update()
        {
            if (_sync == null || _sync.SlimeKind != SlimeType.Battery) return;
            if (_body == null) { Build(); if (_body == null) return; }
            float glow = BatteryCharge.Glow(_sync.Charge.Value);
            float strength = GoodForBusinessPlugin.ModConfig.BatteryGlowStrength.Value;
            float charge = _sync.Charge.Value;
            if (Mathf.Abs(glow - _shown) < 0.005f && Mathf.Approximately(strength, _shownStrength)) return;
            _shown = glow;
            _shownStrength = strength;
            _body.GetPropertyBlock(_block);
            _block.SetColor(EmissiveId, ToColor(BatteryCharge.BodyEmissive(charge, strength)));
            _body.SetPropertyBlock(_block);
            if (_core != null)
            {
                _core.GetPropertyBlock(_block);
                _block.SetColor(EmissiveId, ToColor(BatteryCharge.CoreEmissive(charge, strength)));
                _core.SetPropertyBlock(_block);
            }
        }
    }
}
