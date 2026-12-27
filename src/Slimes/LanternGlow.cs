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
        private const float HostTick = 0.25f;
        private static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        private float _shownFactor = -1f;
        private float _nextHostTick;
        private LightPlace _loggedPlace = (LightPlace)(-1);
        private float _loggedFactor = -1f;
        private Renderer? _body;
        private float _shownStrength = -1f;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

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
            float f = _shownFactor < 0f ? 1f : _shownFactor;
            float lumen = cfg.LighthouseLumen.Value * mult * f;
            float range = cfg.LighthouseMeters.Value * mult * f;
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
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Lighthouse on: {lumen:0} lumen, {range:0} m, multiplier {mult:0.##}, light factor {f:0.##}, size stage {stage}.");
            }
        }

        private static SkyWeather Weather(LevelWeatherType w)
        {
            switch (w)
            {
                case LevelWeatherType.DustClouds: return SkyWeather.Dust;
                case LevelWeatherType.Rainy: return SkyWeather.Rainy;
                case LevelWeatherType.Stormy: return SkyWeather.Stormy;
                case LevelWeatherType.Foggy: return SkyWeather.Foggy;
                case LevelWeatherType.Flooded: return SkyWeather.Flooded;
                case LevelWeatherType.Eclipsed: return SkyWeather.Eclipsed;
                default: return SkyWeather.Clear;
            }
        }

        /// <summary>
        /// Darkness outside from the synced clock and weather. The sun light is not used: the game dims it on a peer
        /// whose player is inside, so peers would disagree.
        /// </summary>
        private static float OutsideDarkness()
        {
            var tod = TimeOfDay.Instance;
            if (tod == null) return 0f;
            bool clock = tod.currentLevel != null && tod.currentLevel.planetHasTime && tod.currentDayTimeStarted;
            return LanternDim.Darkness(tod.normalizedTimeOfDay, tod.numberOfHours, clock, Weather(tod.currentLevelWeather));
        }

        // Host only: the one light factor every peer fades toward.
        private void HostFactor(bool lighthouse, int stage)
        {
            if (_sync == null || _sync.SlimeKind != SlimeType.Lantern) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var round = StartOfRound.Instance;
            var goo = _sync.Goo;
            SlimePlace raw = _sync.Grown.Value && goo != null
                ? SlimeRosterReader.PlaceOfGrown(_sync, goo, round)
                : SlimeRosterReader.PlaceOfBaby(_sync, GetComponent<BabySlimeItem>(), round);
            LightPlace place;
            switch (raw)
            {
                case SlimePlace.Facility: place = LightPlace.Facility; break;
                case SlimePlace.Ship:
                case SlimePlace.Deck: place = LightPlace.Ship; break;
                default: place = LightPlace.Outside; break;
            }
            if (place != LightPlace.Facility && ((round != null && round.inShipPhase) || (goo != null && goo.IsFloating))) place = LightPlace.Orbit;
            float dark = place == LightPlace.Outside || lighthouse ? OutsideDarkness() : 0f;
            // The lighthouse lights the ground round the ship, so it follows the outdoor rule, not the ship rule.
            float f = lighthouse
                ? LanternDim.OutdoorFactor(dark, cfg.LanternDaylightFactor.Value)
                : LanternDim.Factor(place, dark, cfg.LanternShipLightFactor.Value, cfg.LanternDaylightFactor.Value);
            f = LanternDim.Quantise(f);
            if (!Mathf.Approximately(f, _sync.LightFactor.Value)) _sync.LightFactor.Value = f;
            if (cfg.DebugLogging.Value && (place != _loggedPlace || Mathf.Abs(f - _loggedFactor) >= 0.05f))
            {
                _loggedPlace = place;
                _loggedFactor = f;
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Lantern light: {(lighthouse ? "Lighthouse" : place.ToString())}, factor {f:0.##}, size stage {stage}");
            }
        }

        // The body glow follows the config live; the property block keeps the shared material shared.
        private void UpdateBody()
        {
            float strength = GoodForBusinessPlugin.ModConfig.LanternGlowStrength.Value;
            if (Mathf.Approximately(strength, _shownStrength)) return;
            if (_body == null) _body = GetComponent<BabySlime>()?.BodyRenderer;
            if (_body == null) return;
            _shownStrength = strength;
            var e = LanternDim.BodyEmissive(strength);
            _body.GetPropertyBlock(_block);
            _block.SetColor(EmissiveId, new Color(e.R, e.G, e.B));
            _body.SetPropertyBlock(_block);
        }

        private void Update()
        {
            if (_light == null || _sync == null) return;
            bool lighthouse = Lighthouse(out int stage);
            if (_sync.IsServer && Time.time >= _nextHostTick)
            {
                _nextHostTick = Time.time + HostTick;
                HostFactor(lighthouse, stage);
            }
            float target = LanternDim.Quantise(_sync.LightFactor.Value);
            _shownFactor = _shownFactor < 0f ? target : LanternDim.Fade(_shownFactor, target, Time.deltaTime);
            UpdateBody();
            if (lighthouse) { RunLighthouse(stage); return; }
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
            intensity *= _shownFactor;
            range *= _shownFactor;
            _light.range = range;
            if (_hd != null) _hd.SetIntensity(intensity, UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
            else _light.intensity = intensity;
        }
    }
}
