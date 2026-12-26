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
        private Light? _beam;
        private Transform? _beamPivot;
        private bool _lighthouseLogged;
        private const float BeamSpinDegreesPerSecond = 30f;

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

        /// <summary>A too-big Lantern on the deck while the ship is landed is a lighthouse.</summary>
        private bool Lighthouse(out int stage)
        {
            stage = 0;
            if (_sync == null || _sync.SlimeKind != SlimeType.Lantern || !_sync.Grown.Value || _sync.Goo == null) return false;
            stage = _sync.Goo.SizeStage.Value;
            if (!_sync.Goo.IsTooBig) return false;
            var round = StartOfRound.Instance;
            return round != null && round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving;
        }

        // A spot light that sweeps round, so the glow shows from far away in fog and at night. Built when first needed.
        private void BuildBeam()
        {
            var pivot = new GameObject("LighthousePivot");
            pivot.transform.SetParent(transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var go = new GameObject("LighthouseBeam");
            go.transform.SetParent(pivot.transform, false);
            _beam = go.AddComponent<Light>();
            _beam.type = LightType.Spot;
            _beam.spotAngle = 25f;
            _beam.color = new Color(1f, 0.85f, 0.55f);
            _beam.shadows = LightShadows.None;
            var hd = go.GetComponent<HDAdditionalLightData>();
            if (hd == null) hd = go.AddComponent<HDAdditionalLightData>();
            hd.SetLightUnit(UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
            hd.EnableShadows(false);
            hd.affectsVolumetric = true;
            hd.volumetricDimmer = 1f;
            _beamPivot = pivot.transform;
        }

        private void RunLighthouse(int stage)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float mult = StageBonusConfig.Lighthouse(stage);
            float lumen = cfg.LighthouseLumen.Value * mult;
            float range = cfg.LighthouseMeters.Value * mult;
            bool on = lumen > 0f && range > 0f;
            _light!.enabled = on;
            if (_beam == null) BuildBeam();
            _beam!.enabled = on;
            if (!on) return;
            _light.range = range;
            if (_hd != null)
            {
                _hd.SetIntensity(lumen, UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
                _hd.affectsVolumetric = true;
                _hd.volumetricDimmer = 1f;
            }
            else _light.intensity = lumen;
            _beam.range = range * 2f;
            var bhd = _beam.GetComponent<HDAdditionalLightData>();
            if (bhd != null) bhd.SetIntensity(lumen, UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
            if (_beamPivot != null) _beamPivot.Rotate(0f, BeamSpinDegreesPerSecond * Time.deltaTime, 0f, Space.Self);
            if (!_lighthouseLogged && _sync != null && _sync.IsServer && cfg.DebugLogging.Value)
            {
                _lighthouseLogged = true;
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Lighthouse on: {lumen:0} lumen, {range:0} m, multiplier {mult:0.##}, size stage {stage}.");
            }
        }

        private void Update()
        {
            if (_light == null || _sync == null) return;
            if (Lighthouse(out int stage)) { RunLighthouse(stage); return; }
            if (_beam != null) _beam.enabled = false;
            _lighthouseLogged = false;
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
