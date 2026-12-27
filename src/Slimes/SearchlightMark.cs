using System.Collections.Generic;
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
            l.spotAngle = 55f;
            l.range = 14f;
            l.color = GlowMaterials.Lantern;
            l.shadows = LightShadows.None;
            _hd = _lightGo.GetComponent<HDAdditionalLightData>();
            if (_hd == null) _hd = _lightGo.AddComponent<HDAdditionalLightData>();
            _hd.SetLightUnit(LightUnit.Lumen);
            _hd.SetIntensity(30000f, LightUnit.Lumen);
            _hd.EnableShadows(false);
            _hd.affectsVolumetric = true;
            var mat = GlowMaterials.Additive();
            var tint = new Color(GlowMaterials.Lantern.r, GlowMaterials.Lantern.g, GlowMaterials.Lantern.b, 1f) * 0.35f;
            mat.SetColor(GlowMaterials.ColorId, tint);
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
            // The light follows the monster's own position, so it stays above it.
            if (_lightGo != null) _lightGo.transform.position = transform.position + Vector3.up * 6f;
        }

        private void OnDestroy()
        {
            foreach (var (r, original) in _changed) if (r != null) r.sharedMaterials = original;
            _changed.Clear();
            if (_lightGo != null) Destroy(_lightGo);
        }
    }
}
