using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        private DistractBeams? _beams;
        private readonly List<ulong> _beamTurretIds = new List<ulong>(4);
        private readonly List<(ulong id, float meters)> _beamTurretCandidates = new List<(ulong id, float meters)>(8);
        private readonly List<Turret> _heldTurrets = new List<Turret>(8);
        private float _nextTurretPublish;

        private bool HoldingTurret => _sync != null && _sync.BeamTurret0.Value != 0UL && !isEnemyDead;

        /// <summary>The time this peer last started the call. Drives the beam pulse. Negative before the first one.</summary>
        internal float LastCallTime = -DistractCall.RepeatSeconds;

        /// <summary>Host only. Writes the held monster's id (0 for none) to the synced beam target, only when it changes.</summary>
        private void PublishBeam()
        {
            if (_sync == null || !_sync.IsServer || !_sync.IsSpawned) return;
            ulong id = _dTarget != null && _dTarget.IsSpawned ? _dTarget.NetworkObjectId : 0UL;
            if (_sync.BeamMonster.Value != id) _sync.BeamMonster.Value = id;
        }

        /// <summary>Host only. The turrets the aura (TurretAuraDriver) holds off within this slime's range.</summary>
        private void HostHeldTurrets(List<Turret> into) { into.Clear(); TurretAuraDriver.HeldInRange(this, into); }

        /// <summary>Host only. Writes the 4 turret slots, nearest first, only when the set changes.</summary>
        private void PublishBeamTurrets()
        {
            if (_sync == null || !_sync.IsServer || !_sync.IsSpawned) return;
            _heldTurrets.Clear();
            if (!isEnemyDead && Kind == SlimeType.Distraction) HostHeldTurrets(_heldTurrets);
            _beamTurretCandidates.Clear();
            foreach (var t in _heldTurrets)
            {
                if (t == null || !t.IsSpawned) continue;
                _beamTurretCandidates.Add((t.NetworkObjectId, Vector3.Distance(transform.position, t.transform.position)));
            }
            var ids = DistractBeamRules.PickTurrets(_beamTurretCandidates);
            for (int i = 0; i < DistractBeamRules.MaxTurrets; i++)
            {
                ulong id = i < ids.Count ? ids[i] : 0UL;
                var v = _sync.BeamTurret(i);
                if (v.Value != id) v.Value = id;
            }
        }

        /// <summary>Every peer, from LateUpdate. Host also publishes the turret slots about 4 times a second.</summary>
        private void BeamTick()
        {
            if (Kind != SlimeType.Distraction || _sync == null) { _beams?.Off(); return; }
            if (_sync.IsServer && Time.time >= _nextTurretPublish)
            {
                _nextTurretPublish = Time.time + 0.25f;
                PublishBeamTurrets();
            }
            // Turret holds have no lure RPC. Use the synced slots even when beams are hidden.
            if (DistractCall.ShouldPlay(false, HoldingTurret, Time.time - LastCallTime))
                PlayCall();
            bool show = GoodForBusinessPlugin.ModConfig.ShowBeam.Value;
            if (!show) { _beams?.Off(); return; }
            bool any = _sync.BeamMonster.Value != 0UL || _sync.BeamTurret0.Value != 0UL || _sync.BeamTurret1.Value != 0UL
                || _sync.BeamTurret2.Value != 0UL || _sync.BeamTurret3.Value != 0UL;
            if (!any && (_beams == null || !_beams.Active)) return;
            _beams ??= new DistractBeams(this);
            _beams.Run(_sync, isEnemyDead);
        }
    }
}
