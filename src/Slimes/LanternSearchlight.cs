using System.Collections.Generic;
using GoodForBusiness.Configuration;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The searchlight of the leader too-big Lantern. With no target it sweeps slowly, in step on every peer (server time).
    /// The host picks the monster closest to the ship about once a second and writes it to SearchTarget. Every peer
    /// aims at that monster, lights it and outlines it.
    /// </summary>
    internal sealed class LanternSearchlight
    {
        private const float PickEvery = 1f, SweepPitch = 15f, BaseLine = 3f, LineWidth = 0.12f;
        private const int Segments = 8;
        private readonly BusinessGooAI _goo;
        private readonly Transform _owner;
        private Transform? _pivot;
        private readonly Transform[] _segs = new Transform[Segments];
        private readonly Renderer[] _rends = new Renderer[Segments];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly float[] _len = new float[Segments];
        private float _shown = -1f;
        private bool _lineOn;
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
            if (host && Time.time >= _nextPick) { _nextPick = Time.time + PickEvery; HostPick(cfg, stage); }
            Resolve(_goo.SearchTarget.Value);
            float server = NetworkManager.Singleton != null ? (float)NetworkManager.Singleton.ServerTime.Time : Time.time;
            float reach = LanternSearchlightRules.Reach(cfg.SearchlightMeters.Value, stage, _goo.FirstGiantStage.Value);
            Vector3 origin = _pivot!.position;
            if (_target != null)
                _pivot.rotation = Quaternion.LookRotation(_target.position + Vector3.up - origin);
            else
                _pivot.rotation = Quaternion.Euler(SweepPitch, server * LanternSearchlightRules.SweepDegreesPerSecond, 0f);
            float length;
            if (_target != null) length = Vector3.Distance(origin, _target.position + Vector3.up);
            else
            {
                length = reach;
                var ship = StartOfRound.Instance;
                int mask = ship != null ? ship.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
                if (Physics.Raycast(origin, _pivot.forward, out var hit, reach, mask, QueryTriggerInteraction.Ignore)) length = hit.distance;
            }
            float strength = LanternSearchlightRules.BeamStrength(cfg.SearchlightBrightness.Value, factor, boost);
            DrawLine(length, strength);
            _mark?.SetLevel(strength, LanternSearchlightRules.PulseLevel(server));
        }

        private void DrawLine(float length, float strength)
        {
            bool on = strength > 0.0005f && length > 0.1f;
            if (!on)
            {
                if (_lineOn) { for (int i = 0; i < Segments; i++) _segs[i].gameObject.SetActive(false); _lineOn = false; _shown = -1f; }
                return;
            }
            float s = _owner.lossyScale.x;
            if (s < 0.001f) s = 1f;
            for (int i = 0; i < Segments; i++)
            {
                var t = _segs[i];
                if (!_lineOn) t.gameObject.SetActive(true);
                if (Mathf.Abs(length - _len[i]) > 0.05f)
                {
                    _len[i] = length;
                    float seg = length / Segments;
                    t.localPosition = new Vector3(0f, 0f, (i + 0.5f) * seg / s);
                    t.localScale = new Vector3(LineWidth / s, seg * 0.5f / s * 1.02f, LineWidth / s);
                }
            }
            _lineOn = true;
            if (Mathf.Approximately(strength, _shown)) return;
            _shown = strength;
            var gold = GlowMaterials.Lantern;
            for (int i = 0; i < Segments; i++)
            {
                var c = LanternSearchlightRules.BeamColor((gold.r, gold.g, gold.b), i / (float)(Segments - 1));
                var col = new Color(c.r, c.g, c.b, 1f) * (strength * BaseLine);
                col.a = 1f;
                _rends[i].GetPropertyBlock(_block);
                _block.SetColor(GlowMaterials.ColorId, col);
                _block.SetColor(GlowMaterials.EmissiveId, col);
                _rends[i].SetPropertyBlock(_block);
            }
        }

        public void Off(bool host)
        {
            if (_lineOn) { for (int i = 0; i < Segments; i++) if (_segs[i] != null) _segs[i].gameObject.SetActive(false); _lineOn = false; _shown = -1f; }
            Resolve(0UL);
            if (host && _goo.SearchTarget.Value != 0UL) _goo.SearchTarget.Value = 0UL;
            _loggedId = ulong.MaxValue;
        }

        private void Build()
        {
            _pivot = new GameObject("SearchlightPivot").transform;
            _pivot.SetParent(_owner, false);
            _pivot.localPosition = new Vector3(0f, 0.6f, 0f);
            for (int i = 0; i < Segments; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "SearchlightSegment";
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                go.transform.SetParent(_pivot, false);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = GlowMaterials.Additive();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                _segs[i] = go.transform;
                _rends[i] = r;
                _len[i] = -1f;
            }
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
                    LanternSearchlightRules.Reach(cfg.SearchlightMeters.Value, stage, _goo.FirstGiantStage.Value),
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
