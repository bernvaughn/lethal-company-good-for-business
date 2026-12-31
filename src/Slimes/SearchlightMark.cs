using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// On the monster a searchlight is locked on: a spot light from above and a glow silhouette (the shared additive
    /// material added after the monster's own, so it shows through fog). It restores the monster's materials when removed.
    /// It builds at lock only, never per frame.
    /// </summary>
    internal sealed class SearchlightMark : MonoBehaviour
    {
        private readonly List<(Renderer r, Material[] original)> _changed = new List<(Renderer, Material[])>();
        private GameObject? _lightGo;
        private HDAdditionalLightData? _hd;
        private static Material? _markMat;
        private float _lumen = -1f, _tint = -1f;
        private const float SpotLumen = 30000f;

        // Own copy, so tinting it never touches the beacon's shared material.
        private static Material MarkMaterial() => _markMat != null ? _markMat : (_markMat = new Material(GlowMaterials.Additive()) { name = "GFB_SearchlightMark" });

        /// <summary>Sets the spot and outline level. strength is brightness x day factor x boost; pulse is 0.3..1.</summary>
        public void SetLevel(float strength, float pulse)
        {
            float lumen = SpotLumen * strength * pulse;
            if (_hd != null && Mathf.Abs(lumen - _lumen) > 50f) { _lumen = lumen; _hd.SetIntensity(lumen, LightUnit.Lumen); }
            float tint = Mathf.Min(1f, strength) * pulse;
            if (Mathf.Abs(tint - _tint) > 0.005f)
            {
                _tint = tint;
                var red = LanternSearchlightRules.Red;
                MarkMaterial().SetColor(GlowMaterials.ColorId, new Color(red.r, red.g, red.b, 1f) * (0.35f * tint * 4f));
            }
        }

        public static SearchlightMark Put(GameObject monster)
        {
            var m = monster.GetComponent<SearchlightMark>();
            return m != null ? m : monster.AddComponent<SearchlightMark>();
        }

        private void Start()
        {
            _lightGo = new GameObject("SearchlightSpot");
            _lightGo.transform.SetParent(transform, false);
            _lightGo.transform.position = transform.position + Vector3.up * 6f;
            _lightGo.transform.rotation = Quaternion.LookRotation(Vector3.down);
            var l = _lightGo.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 30f;
            l.range = 10f;
            l.color = new Color(LanternSearchlightRules.Red.r, LanternSearchlightRules.Red.g, LanternSearchlightRules.Red.b);
            l.shadows = LightShadows.None;
            _hd = _lightGo.GetComponent<HDAdditionalLightData>();
            if (_hd == null) _hd = _lightGo.AddComponent<HDAdditionalLightData>();
            _hd.SetLightUnit(LightUnit.Lumen);
            _hd.SetIntensity(0f, LightUnit.Lumen);
            _hd.EnableShadows(false);
            _hd.affectsVolumetric = false;
            var mat = MarkMaterial();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                var old = r.sharedMaterials;
                var next = new Material[old.Length + 1];
                old.CopyTo(next, 0);
                next[old.Length] = mat;
                r.sharedMaterials = next;
                _changed.Add((r, old));
            }
        }

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("searchlight");
            try
            {
                // The light follows the monster's own position, so it stays above it.
                if (_lightGo != null) _lightGo.transform.position = transform.position + Vector3.up * 6f;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SearchlightMark.LateUpdate", faultEx);
            }
        }

        private void OnDestroy()
        {
            foreach (var (r, original) in _changed) if (r != null) r.sharedMaterials = original;
            _changed.Clear();
            if (_lightGo != null) Destroy(_lightGo);
        }
    }
}
