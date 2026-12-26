using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The light of a Lantern Slime. It runs on every peer. Each peer works the light out from the synced
    /// kind, fill and personal size, so no extra network data is needed.
    /// </summary>
    public class LanternGlow : MonoBehaviour
    {
        private Light? _light;
        private HDAdditionalLightData? _hd;
        private SlimeNetworkSync? _sync;

        private void Awake()
        {
            _sync = GetComponentInParent<SlimeNetworkSync>();
            var go = new GameObject("LanternLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            _light = go.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.8f, 0.45f);
            _light.shadows = LightShadows.None;
            _hd = go.GetComponent<HDAdditionalLightData>();
            if (_hd == null) _hd = go.AddComponent<HDAdditionalLightData>();
            _hd.SetLightUnit(UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
            _hd.EnableShadows(false);
            _light.enabled = false;
        }

        private void Update()
        {
            if (_light == null || _sync == null) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            float mult = _sync.Grown.Value && _sync.Goo != null ? StageBonusConfig.Lantern(_sync.Goo.SizeStage.Value) : 1f;
            var (intensity, range) = LanternLight.For(_sync.GrownFill, _sync.PersonalSize,
                cfg.LanternBabyLightIntensity.Value, cfg.LanternGrownLightIntensity.Value,
                cfg.LanternBabyLightRange.Value, cfg.LanternGrownLightRange.Value, mult);
            bool on = _sync.SlimeKind == SlimeType.Lantern && intensity > 0f && range > 0f;
            _light.enabled = on;
            if (!on) return;
            _light.range = range;
            if (_hd != null) _hd.SetIntensity(intensity, UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
            else _light.intensity = intensity;
        }
    }
}
