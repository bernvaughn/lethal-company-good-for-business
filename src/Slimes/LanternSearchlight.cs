using System.Collections.Generic;
using GoodForBusiness.Configuration;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The searchlight of the leader too-big Lantern. With no target it sweeps slowly, in step on every peer (server time).
    /// The host picks the monster closest to the ship about once a second and writes it to SearchTarget. Every peer
    /// aims at that monster, lights it and outlines it.
    /// </summary>
    internal sealed class LanternSearchlight
    {
        private const float PickEvery = 1f, BaseLumen = 60000f, SweepPitch = 15f;
        private readonly BusinessGooAI _goo;
        private readonly Transform _owner;
        private Transform? _pivot;
        private Light? _light;
        private HDAdditionalLightData? _hd;
        private float _nextPick;
        private ulong _resolvedId;
        private Transform? _target;
        private SearchlightMark? _mark;
        private ulong _loggedId = ulong.MaxValue;
        private readonly List<SearchCandidate> _candidates = new List<SearchCandidate>(32);
        private readonly List<EnemyAI> _enemies = new List<EnemyAI>(32);
        private string? _ignoreText, _harmlessText, _extraText;
        private ISet<string> _ignored = new HashSet<string>(), _harmless = new HashSet<string>(), _extra = new HashSet<string>();

        public LanternSearchlight(BusinessGooAI goo, Transform owner) { _goo = goo; _owner = owner; }

        public void Run(bool host, float factor, float boost, int stage)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (_pivot == null) Build();
            _light!.enabled = true;
            if (host && Time.time >= _nextPick) { _nextPick = Time.time + PickEvery; HostPick(cfg, stage); }
            Resolve(_goo.SearchTarget.Value);
            _hd!.SetIntensity(BaseLumen * factor * boost, LightUnit.Lumen);
            _light.range = LanternSearchlightRules.Reach(cfg.SearchlightMeters.Value, stage, SizeConfig.DoorLimit) * 1.3f;
            if (_target != null)
                _pivot!.rotation = Quaternion.LookRotation(_target.position + Vector3.up - _pivot.position);
            else
            {
                float t = NetworkManager.Singleton != null ? (float)NetworkManager.Singleton.ServerTime.Time : Time.time;
                _pivot!.rotation = Quaternion.Euler(SweepPitch, t * LanternSearchlightRules.SweepDegreesPerSecond, 0f);
            }
        }

        public void Off(bool host)
        {
            if (_light != null) _light.enabled = false;
            Resolve(0UL);
            if (host && _goo.SearchTarget.Value != 0UL) _goo.SearchTarget.Value = 0UL;
            _loggedId = ulong.MaxValue;
        }

        private void Build()
        {
            _pivot = new GameObject("SearchlightPivot").transform;
            _pivot.SetParent(_owner, false);
            _pivot.localPosition = new Vector3(0f, 0.6f, 0f);
            var go = new GameObject("SearchlightBeam");
            go.transform.SetParent(_pivot, false);
            _light = go.AddComponent<Light>();
            _light.type = LightType.Spot;
            _light.spotAngle = 18f;
            _light.color = GlowMaterials.Lantern;
            _light.shadows = LightShadows.None;
            _hd = go.GetComponent<HDAdditionalLightData>();
            if (_hd == null) _hd = go.AddComponent<HDAdditionalLightData>();
            _hd.SetLightUnit(LightUnit.Lumen);
            _hd.EnableShadows(false);
            _hd.affectsVolumetric = true;
            _hd.volumetricDimmer = 1f;
        }

        // Every peer: find the monster by its network id, mark it, and unmark the one before.
        private void Resolve(ulong id)
        {
            if (id == _resolvedId) { if (id == 0UL || _target != null) return; }
            _resolvedId = id;
            if (_mark != null) Object.Destroy(_mark);
            _mark = null;
            _target = null;
            if (id == 0UL) return;
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.SpawnManager == null) { _resolvedId = 0UL; return; }
            if (!nm.SpawnManager.SpawnedObjects.TryGetValue(id, out var obj) || obj == null) { _resolvedId = 0UL; return; }
            _target = obj.transform;
            _mark = SearchlightMark.Put(obj.gameObject);
        }

        private static ISet<string> Cached(string text, ref string? last, ref ISet<string> set)
        {
            if (text != last) { last = text; set = SlimeCombat.ParseNames(text); }
            return set;
        }

        private void HostPick(PluginConfig cfg, int stage)
        {
            var round = RoundManager.Instance;
            var ship = StartOfRound.Instance;
            ulong picked = 0UL;
            float meters = 0f;
            string name = "";
            if (round != null && ship != null && ship.elevatorTransform != null)
            {
                Vector3 shipPos = ship.elevatorTransform.position;
                _candidates.Clear();
                _enemies.Clear();
                var list = round.SpawnedEnemies;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (e == null || e is BusinessGooAI) continue;
                    _enemies.Add(e);
                    _candidates.Add(new SearchCandidate
                    {
                        Name = e.enemyType != null ? e.enemyType.enemyName : e.GetType().Name,
                        ShipMeters = Vector3.Distance(e.transform.position, shipPos),
                        Outside = e.isOutside,
                        Dead = e.isEnemyDead,
                        Id = e.NetworkObjectId,
                    });
                }
                int at = LanternSearchlightRules.Pick(_candidates, _candidates.Count,
                    LanternSearchlightRules.Reach(cfg.SearchlightMeters.Value, stage, SizeConfig.DoorLimit),
                    Cached(cfg.MonstersThatIgnoreSlimes.Value, ref _ignoreText, ref _ignored),
                    Cached(cfg.HarmlessCreatures.Value, ref _harmlessText, ref _harmless),
                    Cached(cfg.SearchlightIgnore.Value, ref _extraText, ref _extra));
                if (at >= 0) { picked = _candidates[at].Id; meters = _candidates[at].ShipMeters; name = _candidates[at].Name ?? ""; }
            }
            if (_goo.SearchTarget.Value != picked) _goo.SearchTarget.Value = picked;
            if (picked != _loggedId)
            {
                _loggedId = picked;
                if (cfg.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + (picked == 0UL ? LanternSearchlightRules.NothingLog : LanternSearchlightRules.LockLog(name, meters)));
            }
        }
    }
}
