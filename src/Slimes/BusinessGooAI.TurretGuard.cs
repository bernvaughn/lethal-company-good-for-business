using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The Distraction Slime's target rule (the threat nearest the player nearest to it) and its way of going near a turret.
    /// The aura itself is <see cref="TurretAuraDriver"/> and works whatever the slime does.
    /// </summary>
    public partial class BusinessGooAI
    {
        // Host. The threat now chosen, since when, and the guard spot for a turret.
        private DistractThreat? _tgThreat;
        private float _tgSince, _tgNext;
        private Turret? _tgTurret;
        private Vector3? _tgSpot;
        private readonly HashSet<ulong> _tgSkipLogged = new HashSet<ulong>();

        /// <summary>Every peer. The host holds a turret off: the block patch keeps vanilla from switching it on.</summary>
        [ClientRpc]
        internal void TurretHeldClientRpc(NetworkObjectReference turret, bool held)
        {
            if (IsServer || !turret.TryGet(out var obj)) return;
            TurretAuraHold.Set(obj.NetworkObjectId, held, false);
        }

        internal bool GuardingTurret => _tgTurret != null;

        /// <summary>From PickDestination. A slime at its guard spot stays there.</summary>
        private bool GuardRest()
        {
            if (_tgTurret == null) return false;
            _plan.Rest(1f);
            return true;
        }

        /// <summary>Players on one side (inside or outside) with their names.</summary>
        private static List<((float x, float z) pos, string name)> SidePlayers(bool inside)
        {
            var list = new List<((float x, float z) pos, string name)>();
            var round = StartOfRound.Instance;
            if (round == null) return list;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory == inside)
                    list.Add((Flat2(p.transform.position), p.playerUsername));
            return list;
        }

        /// <summary>True when the turret stands in the facility. The facility floor is far below the outdoor ground, so the entrance heights tell.</summary>
        private static bool TurretInside(Turret t)
        {
            if (!_doorIn.HasValue || !_doorOut.HasValue) return false;
            float y = t.transform.position.y;
            return Mathf.Abs(y - _doorIn.Value.y) < Mathf.Abs(y - _doorOut.Value.y);
        }

        private static Turret? TurretById(ulong id)
        {
            foreach (var t in TurretAuraDriver.Turrets) if (t != null && t.IsSpawned && TurretAuraDriver.IdOf(t) == id) return t;
            return null;
        }

        private void EndGuard(string why)
        {
            if (_tgTurret == null && !_tgThreat.HasValue) return;
            if (_tgTurret != null) DanceEnd(why);
            _tgTurret = null;
            _tgSpot = null;
            _tgThreat = null;
        }

        /// <summary>
        /// Host only, from RunDistraction. Applies the target rule. Returns true while the slime guards a turret (the monster rules then skip).
        /// A monster that wins leaves the existing draw rules to run.
        /// </summary>
        private bool TurretGuardTick(StartOfRound round, ISet<string> never)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float range = TurretAura.RangeFor(cfg.DisablesTurrets.Value, IsTooBig, InFacility, cfg.TurretDisableRangeTooBig.Value, cfg.TurretDisableRange.Value);
            if (range <= 0f) { EndGuard("no turret aura here"); return false; }
            bool lost = _tgThreat.HasValue && _tgThreat.Value.Kind == ThreatKind.Turret && (_tgTurret == null || !_tgTurret.IsSpawned);
            if (Time.time >= _tgNext || lost)
            {
                _tgNext = Time.time + ThreatPick.ReevaluateSeconds;
                Choose(round, never);
            }
            if (_tgTurret == null) return false;
            return GuardStep(round, range);
        }

        private void Choose(StartOfRound round, ISet<string> never)
        {
            bool inside = InFacility;
            var players = SidePlayers(inside);
            var threats = new List<DistractThreat>();
            foreach (var t in TurretAuraDriver.Turrets)
            {
                if (t == null || !t.IsSpawned) continue;
                ulong id = TurretAuraDriver.IdOf(t);
                bool held = TurretAuraHold.IsHeld(t);
                if (!t.turretActive && !held) continue;
                if (TurretInside(t) != inside) continue;
                var p = t.transform.position;
                threats.Add(new DistractThreat
                {
                    Kind = ThreatKind.Turret, Id = id, Name = "Turret", Pos = Flat2(p),
                    Held = held, Wanted = TurretHoldWatch.Wanted(id),
                });
            }
            var monster = _dTarget != null && !_dTarget.isEnemyDead ? _dTarget : PickDrawn(round, never);
            if (monster != null)
                threats.Add(new DistractThreat { Kind = ThreatKind.Monster, Id = IdOf(monster), Name = NameOf(monster), Pos = Flat2(monster.transform.position) });
            var choice = ThreatPick.Choose(Flat2(transform.position), players, threats, _tgThreat, Time.time - _tgSince);
            if (!choice.Found) { EndGuard("no threat"); return; }
            bool changed = !_tgThreat.HasValue || _tgThreat.Value.Kind != choice.Threat.Kind || _tgThreat.Value.Id != choice.Threat.Id;
            if (!changed && (choice.Threat.Kind == ThreatKind.Monster || (_tgTurret != null && _tgTurret.IsSpawned))) return;
            _tgThreat = choice.Threat;
            _tgSince = Time.time;
            if (DistractDebug) ModLog.Debug(ThreatPick.Line(choice));
            if (choice.Threat.Kind == ThreatKind.Monster) { if (_tgTurret != null) { DanceEnd("target is a monster"); } _tgTurret = null; _tgSpot = null; return; }
            var turret = TurretById(choice.Threat.Id);
            if (turret == null) { _tgThreat = null; return; }
            if (_dTarget != null) EndDistraction("guarding a turret");
            _tgTurret = turret;
            _tgSpot = null;
        }

        /// <summary>Moves to a spot near the turret, inside the aura and outside its line of fire, then dances there.</summary>
        private bool GuardStep(StartOfRound round, float range)
        {
            var t = _tgTurret!;
            if (_tgSpot == null)
            {
                var aim = t.aimPoint != null ? t.aimPoint : t.transform;
                var facingT = t.forwardFacingPos != null ? t.forwardFacingPos : aim;
                var origin = t.centerPoint != null ? t.centerPoint.position : t.transform.position;
                var state = (TurretState)Mathf.Clamp((int)t.turretMode, 0, 3);
                // The aura lands the moment the slime is in range, so keep a margin inside the edge.
                if (!TurretGuardSpot.Pick(Flat2(origin), (facingT.forward.x, facingT.forward.z), (aim.forward.x, aim.forward.z), t.rotationRange, state, Flat2(transform.position), range, TargetRadius, out var spot, out var why))
                {
                    ulong id = TurretAuraDriver.IdOf(t);
                    if (_tgSkipLogged.Add(id) && DistractDebug) ModLog.Debug($"Distraction Slime skips Turret #{id}: {why}.");
                    _tgTurret = null;
                    _tgThreat = null;
                    return false;
                }
                var spot3 = new Vector3(spot.x, origin.y, spot.z);
                if (UnityEngine.AI.NavMesh.SamplePosition(spot3, out var hit, Mathf.Min(3f, range * 0.2f), UnityEngine.AI.NavMesh.AllAreas)
                    && Vector3.Distance(hit.position, t.transform.position) <= range * 0.75f
                    && !TurretCone.Targeted(Flat2(origin), Flat2(facingT.forward), Flat2(aim.forward), t.rotationRange, Flat2(hit.position), TargetRadius, false))
                    spot3 = hit.position;
                _tgSpot = spot3;
                if (DistractDebug) ModLog.Debug($"Distraction Slime guards Turret #{TurretAuraDriver.IdOf(t)} at {Vector3.Distance(spot3, t.transform.position):0.0} m (range {range:0.#}).");
            }
            var at = _tgSpot.Value;
            float flat = DistractRoute.Dist(Flat2(transform.position), Flat2(at));
            if (flat > Mathf.Min(1.5f, range * 0.15f) || Mathf.Abs(transform.position.y - at.y) > 3f
                || Vector3.Distance(transform.position, t.transform.position) > range)
            {
                if (_mode != Mode.Out) { _mode = Mode.Out; _plan.Rest(0f); }
                if (GoFast(round, at, HelperJump.Reason("guard", "Turret")) is string stuck && ModLog.DebugOn) ModLog.DebugEvery($"Distraction Slime cannot set off to the turret: {stuck}.");
                return true;
            }
            if (!_dance.On && GoodForBusinessPlugin.ModConfig.DanceWhileDistracting.Value && _sync != null)
            {
                var line = _dance.Start(Time.time, "Turret", DistractRoute.Dist(Flat2(transform.position), Flat2(t.transform.position)));
                _sync.DistractDancing.Value = true;
                if (line != null) ModLog.Debug(line);
            }
            _plan.Rest(1f);
            return true;
        }
    }
}
