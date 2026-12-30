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
        private BeamLine? _line;
        private Transform? _pivot;
        private readonly Color[] _colors = new Color[Segments];
        private float _nextPick;
        private ulong _resolvedId;
        private Transform? _target;
        private SearchlightMark? _mark;
        private ulong _loggedId = ulong.MaxValue;
        private readonly List<SearchCandidate> _candidates = new List<SearchCandidate>(32);
        private readonly List<EnemyAI> _enemies = new List<EnemyAI>(32);
        private string? _notHostileText, _extraText;
        private ISet<string> _notHostile = new HashSet<string>(), _extra = new HashSet<string>();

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
            _line!.Draw(length, LineWidth, strength, _colors);
        }

        public void Off(bool host)
        {
            _line?.Hide();
            Resolve(0UL);
            if (host && _goo.SearchTarget.Value != 0UL) _goo.SearchTarget.Value = 0UL;
            _loggedId = ulong.MaxValue;
        }

        private void Build()
        {
            _line = new BeamLine(_owner, new Vector3(0f, 0.6f, 0f), "SearchlightPivot", "SearchlightSegment", Segments, false);
            _pivot = _line.Pivot;
            var gold = GlowMaterials.Lantern;
            for (int i = 0; i < Segments; i++)
            {
                var c = LanternSearchlightRules.BeamColor((gold.r, gold.g, gold.b), i / (float)(Segments - 1));
                _colors[i] = new Color(c.r, c.g, c.b, 1f) * BaseLine;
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
                    Cached(cfg.CreaturesNotHostileToPlayers.Value, ref _notHostileText, ref _notHostile),
                    Cached(cfg.SearchlightIgnore.Value, ref _extraText, ref _extra));
                if (at >= 0) { picked = _candidates[at].Id; meters = _candidates[at].ShipMeters; name = _candidates[at].Name ?? ""; }
            }
            if (_goo.SearchTarget.Value != picked) _goo.SearchTarget.Value = picked;
            if (picked != _loggedId)
            {
                _loggedId = picked;
                if (ModLog.DebugOn)
                    ModLog.Debug((picked == 0UL ? LanternSearchlightRules.NothingLog : LanternSearchlightRules.LockLog(name, meters)));
            }
        }
    }
}
