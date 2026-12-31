using System.Collections.Generic;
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
        private static readonly List<LanternGlow> All = new List<LanternGlow>();
        private static readonly List<(int stage, ulong id)> Live = new List<(int, ulong)>();
        private static readonly List<LanternGlow> Owners = new List<LanternGlow>();
        private static int _electFrame = -1;
        private static LanternGlow? _leader;
        private readonly LanternBeacon _beacon = new LanternBeacon();
        private LanternSearchlight? _search;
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

        private void OnEnable() { All.Add(this); }

        private int _beaconState = -1;
        private string _beaconWeather = "";
        private float _renderLogAt = -1f;

        private static string WeatherName()
        {
            var tod = TimeOfDay.Instance;
            return tod == null ? "unknown" : tod.currentLevelWeather.ToString();
        }

        private void LogBeacon(bool on, string reason)
        {
            int state = on ? 1 : 0;
            string w = WeatherName();
            if (state != _beaconState)
            {
                _beaconState = state;
                if (ModLog.DebugOn) ModLog.Debug(GlowLog.Beacon(on, reason, _shownFactor < 0f ? 1f : _shownFactor, w));
                _renderLogAt = on ? Time.time + 2f : -1f;
                _beaconWeather = w;
            }
            else if (on && w != _beaconWeather)
            {
                _beaconWeather = w;
                _renderLogAt = Time.time + 2f;
            }
            if (_renderLogAt > 0f && Time.time >= _renderLogAt)
            {
                _renderLogAt = -1f;
                if (ModLog.DebugOn) LogRender(w);
            }
        }

        private void LogRender(string weather)
        {
            try
            {
                bool fog = false, vol = false;
                float mfp = 0f;
                try
                {
                    var f = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<Fog>();
                    if (f != null) { fog = f.enabled.value; mfp = f.meanFreePath.value; vol = f.enableVolumetricFog.value; }
                }
                catch (System.Exception e) { ModLog.Debug("Glow render: fog read failed: " + e.Message); }
                var d = GlowMaterials.Describe(GlowMaterials.Additive()).Split('|');
                ModLog.Debug(GlowLog.Render(weather, fog, mfp, vol, d[0], d[1], GlowMaterials.Additive().renderQueue,
                    _beacon.HaloVisible, _beacon.CoreVisible));
            }
            catch (System.Exception e) { ModLog.Debug("Glow render line failed: " + e.Message); }
        }

        private void OnDisable()
        {
            if (_beaconState == 1 && ModLog.DebugOn) ModLog.Debug(GlowLog.Beacon(false, "disabled", _shownFactor < 0f ? 1f : _shownFactor, WeatherName()));
            _beaconState = -1;
            All.Remove(this);
            _beacon.Off();
            _search?.Off(_sync != null && _sync.IsServer);
        }

        /// <summary>
        /// A too-big Lantern that lives on a moon with the ship landed gives a beacon, a searchlight and door glows.
        /// Every input is synced, so every peer agrees. Off on the chain, in orbit and when the slime is dead.
        /// </summary>
        private bool Giant(out int stage)
        {
            stage = 0;
            if (_sync == null || _sync.SlimeKind != SlimeType.Lantern || !_sync.Grown.Value || _sync.Goo == null) return false;
            var goo = _sync.Goo;
            stage = goo.SizeStage.Value;
            return goo.GiantOnMoon.Value;
        }

        /// <summary>The Lantern that runs the searchlight and door glows: the biggest stage, then the lowest id.</summary>
        private bool IsLeader()
        {
            if (_electFrame != Time.frameCount)
            {
                _electFrame = Time.frameCount;
                Live.Clear();
                Owners.Clear();
                foreach (var g in All)
                {
                    if (g == null || !g.Giant(out int st) || g._sync == null || g._sync.Goo == null) continue;
                    Live.Add((st, g._sync.Goo.NetworkObjectId));
                    Owners.Add(g);
                }
                int at = LanternSearchlightRules.Leader(Live, Live.Count);
                _leader = at >= 0 ? Owners[at] : null;
            }
            return _leader == this;
        }

        private void RunGiant(int stage)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float f = _shownFactor < 0f ? 1f : _shownFactor;
            var goo = _sync?.Goo;
            if (goo == null) return;
            float boost = StageBonusConfig.GiantBoost(stage, goo.FirstGiantStage.Value);
            _beacon.Run(transform, cfg.GiantBeacon.Value, f, boost);
            LogBeacon(cfg.GiantBeacon.Value, cfg.GiantBeacon.Value ? "giant on moon" : "GiantBeacon setting off");
            bool leader = IsLeader();
            bool host = _sync != null && _sync.IsServer;
            if (leader && cfg.GiantSearchlight.Value)
            {
                _search ??= new LanternSearchlight(goo, transform);
                _search.Run(host, f, boost, stage);
            }
            else _search?.Off(host);
            if (leader && cfg.GiantDoorGlow.Value) LanternDoorGlow.Run(f);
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
        private void HostFactor(bool giant, int stage)
        {
            if (_sync == null || _sync.SlimeKind != SlimeType.Lantern) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var round = StartOfRound.Instance;
            var goo = _sync.Goo;
            SlimePlace raw = _sync.Grown.Value && goo != null
                ? SlimeRosterReader.PlaceOfGrown(_sync, goo, round)
                : SlimeRosterReader.PlaceOfBaby(_sync, GetComponent<BabySlimeItem>());
            LightPlace place;
            switch (raw)
            {
                case SlimePlace.Facility: place = LightPlace.Facility; break;
                case SlimePlace.Ship:
                case SlimePlace.Deck: place = LightPlace.Ship; break;
                default: place = LightPlace.Outside; break;
            }
            if (place != LightPlace.Facility && ((round != null && round.inShipPhase) || (goo != null && goo.IsOrbiting))) place = LightPlace.Orbit;
            float dark = place == LightPlace.Outside || giant ? OutsideDarkness() : 0f;
            // A giant Lantern stands outside, so it follows the outdoor rule, not the ship rule.
            float f = giant
                ? LanternDim.OutdoorFactor(dark, cfg.LanternDaylightFactor.Value)
                : LanternDim.Factor(place, dark, cfg.LanternShipLightFactor.Value, cfg.LanternDaylightFactor.Value);
            f = LanternDim.Quantise(f);
            if (!Mathf.Approximately(f, _sync.LightFactor.Value)) _sync.LightFactor.Value = f;
            if (ModLog.DebugOn && (place != _loggedPlace || Mathf.Abs(f - _loggedFactor) >= 0.05f))
            {
                _loggedPlace = place;
                _loggedFactor = f;
                ModLog.Debug($"Lantern light: {(giant ? "Giant" : place.ToString())}, factor {f:0.##}, size stage {stage}");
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

        private BabySlime? _baby;

        // After BabySlime.Update, so the beam turns with the pose the body shows this frame.
        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("lantern late");
            try
            {
                if (!_beacon.IsOn) return;
                if (_baby == null) _baby = GetComponent<BabySlime>();
                if (_baby == null) return;
                _beacon.Aim(_baby.BodyCentre ?? transform.position, _baby.BeamTilt);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LanternGlow.LateUpdate", faultEx);
            }
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("lantern");
            try
            {
                if (_light == null || _sync == null) return;
                bool giant = Giant(out int stage);
                if (_sync.IsServer && Time.time >= _nextHostTick)
                {
                    _nextHostTick = Time.time + HostTick;
                    HostFactor(giant, stage);
                }
                float target = LanternDim.Quantise(_sync.LightFactor.Value);
                _shownFactor = _shownFactor < 0f ? target : LanternDim.Fade(_shownFactor, target, Time.deltaTime);
                UpdateBody();
                if (giant) RunGiant(stage);
                else
                {
                    if (_beaconState == 1)
                        LogBeacon(false, _sync.SlimeKind != SlimeType.Lantern || !_sync.Grown.Value ? "not a grown Lantern" : "GiantOnMoon false");
                    _beacon.Off();
                    _search?.Off(_sync.IsServer);
                }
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
            catch (System.Exception faultEx)
            {
                ModFault.Report("LanternGlow.Update", faultEx);
            }
        }
    }
}
