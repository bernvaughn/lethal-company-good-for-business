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
        // The turrets one guard spot holds, the first is _tgTurret. _tgLeft is the group left for a lure; _tgLured is set once the lure ran.
        private readonly List<Turret> _tgGroup = new List<Turret>();
        private List<Turret>? _tgLeft;
        private bool _tgLured;
        private float _tgLeftAt;
        private Vector3? _tgSpot;
        private readonly HashSet<ulong> _tgSkipLogged = new HashSet<ulong>();

        /// <summary>Every peer. The host holds a turret off: the block patch keeps vanilla from switching it on.</summary>
        [ClientRpc]
        internal void TurretHeldClientRpc(NetworkObjectReference turret, bool held)
        {
            try
            {
                if (IsServer || !turret.TryGet(out var obj)) return;
                TurretAuraHold.Set(obj.NetworkObjectId, held, false);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.TurretHeldClientRpc", faultEx, this);
            }
        }

        internal bool GuardingTurret => _tgTurret != null;
        /// <summary>True when a turret this slime guards fired in the last 30 s.</summary>
        internal bool GuardedFiredRecently()
        {
            foreach (var g in GuardedTurrets) if (g != null && TurretAuraDriver.Fire.FiredRecently(TurretAuraDriver.IdOf(g))) return true;
            return false;
        }

        /// <summary>The turrets this slime guards from its spot. Empty when it guards none.</summary>
        internal IReadOnlyList<Turret> GuardedTurrets => _tgGroup;

        /// <summary>The monster this slime leads now, or null.</summary>
        internal EnemyAI? LedMonster => _dTarget;

        /// <summary>Other too-big Distraction Slimes outside that count for the split.</summary>
        private IEnumerable<BusinessGooAI> SplitPeers()
        {
            if (!IsTooBig || InFacility) yield break;
            foreach (var o in GooSpawner.Live)
                if (o != null && o != this && o.IsSpawned && !o.isEnemyDead && o.Kind == SlimeType.Distraction && o.IsTooBig && !o.InFacility && !o.Captured && !o.IsAway)
                    yield return o;
        }

        private static List<ulong> Ids(IEnumerable<Turret> turrets)
        {
            var ids = new List<ulong>();
            foreach (var t in turrets) if (t != null) ids.Add(TurretAuraDriver.IdOf(t));
            return ids;
        }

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

        /// <summary>
        /// Host only. True when a slime of a job kind stands in this turret's whole sweep, or a Porter hunts it or waits on it.
        /// A hold on such a turret does not end. <paramref name="who"/> and <paramref name="meters"/> name the slime for the log.
        /// </summary>
        internal static bool TurretPinned(Turret t, out string who, out float meters)
        {
            who = ""; meters = 0f;
            ulong id = TurretAuraDriver.IdOf(t);
            var gt = MakeGuardTurret(t);
            var zone = TurretCone.JobZone(gt.Pos, gt.Facing, gt.RotationRange, gt.State == TurretState.Berserk);
            bool inside = TurretInside(t);
            var round = StartOfRound.Instance;
            foreach (var o in GooSpawner.Live)
            {
                if (o == null || !o.IsSpawned || o.isEnemyDead || o.Kind == SlimeType.Distraction || o.Captured || o.IsAway) continue;
                if (round != null && o.IsAboard(round)) continue;
                if (o.InFacility != inside) continue;
                var at = Flat2(o.transform.position);
                float d = Vector3.Distance(o.transform.position, t.transform.position);
                bool hunting = o._porter != null && o._porter.TrapTurret == t;
                if (hunting || HoldPin.Pinned(zone, o.TargetRadius, new[] { at }, false))
                {
                    who = o.Kind == SlimeType.Porter ? "Porter Slime" : o.Kind + " Slime";
                    meters = d;
                    return true;
                }
            }
            if (TurretHoldWatch.Wanted(id)) { who = "a job slime waiting on it"; return true; }
            return false;
        }

        internal static bool IsPinned(ulong turretId)
        {
            var t = TurretById(turretId);
            return t != null && TurretPinned(t, out _, out _);
        }

        private static Turret? TurretById(ulong id)
        {
            foreach (var t in TurretAuraDriver.Turrets) if (t != null && t.IsSpawned && TurretAuraDriver.IdOf(t) == id) return t;
            return null;
        }

        private void EndGuard(string why)
        {
            _tgLeft = null;
            _tgLured = false;
            if (_tgTurret == null && !_tgThreat.HasValue) return;
            if (_tgTurret != null)
            {
                if (DistractDebug) ModLog.Debug(GuardLeave.LeaveLine(Ids(_tgGroup), why));
                DanceEnd(why);
            }
            _tgTurret = null;
            _tgGroup.Clear();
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
            if (_tgLeft != null) ReturnToLeft();
            bool lost = _tgThreat.HasValue && _tgThreat.Value.Kind == ThreatKind.Turret && (_tgTurret == null || !_tgTurret.IsSpawned);
            if (Time.time >= _tgNext || lost)
            {
                _tgNext = Time.time + ThreatPick.ReevaluateSeconds;
                Choose(round, never);
            }
            if (_tgTurret == null) return false;
            return GuardStep(round, range);
        }

        /// <summary>After a lure, goes straight back to the group it left, with no new target pick.</summary>
        private void ReturnToLeft()
        {
            if (_dTarget != null) _tgLured = true;
            if (!GuardLeave.ReturnNow(true, _dTarget != null, _tgLured, Time.time - _tgLeftAt)) return;
            var left = _tgLeft!;
            _tgLeft = null;
            _tgLured = false;
            var first = left.Count > 0 ? left[0] : null;
            if (first == null || !first.IsSpawned || (!first.turretActive && !TurretAuraHold.IsHeld(first))) return;
            var taken = new HashSet<ulong>();
            foreach (var o in SplitPeers()) foreach (var g in o.GuardedTurrets) if (g != null) taken.Add(TurretAuraDriver.IdOf(g));
            if (taken.Contains(TurretAuraDriver.IdOf(first))) return;
            _tgGroup.Clear();
            foreach (var t in left) if (t != null && t.IsSpawned && !taken.Contains(TurretAuraDriver.IdOf(t))) _tgGroup.Add(t);
            _tgTurret = first;
            _tgSpot = null;
            _tgThreat = new DistractThreat { Kind = ThreatKind.Turret, Id = TurretAuraDriver.IdOf(first), Name = "Turret", Pos = Flat2(first.transform.position) };
            _tgSince = Time.time;
            _tgNext = Time.time + ThreatPick.ReevaluateSeconds;
            if (DistractDebug) ModLog.Debug(GuardLeave.ReturnLine(Ids(_tgGroup)));
        }

        private void Choose(StartOfRound round, ISet<string> never)
        {
            bool inside = InFacility;
            var players = SidePlayers(inside);
            var threats = new List<DistractThreat>();
            var peers = new List<BusinessGooAI>(SplitPeers());
            var takenTurrets = new HashSet<ulong>();
            foreach (var o in peers) foreach (var g in o.GuardedTurrets) if (g != null) takenTurrets.Add(TurretAuraDriver.IdOf(g));
            var slimes = new List<GuardSlime> { new GuardSlime { Id = IdOf(this), Pos = Flat2(transform.position), Free = true } };
            foreach (var o in peers) slimes.Add(new GuardSlime { Id = IdOf(o), Pos = Flat2(o.transform.position), Free = !o.GuardingTurret && o.LedMonster == null });
            bool split = IsTooBig && !inside;
            ulong me = IdOf(this);
            float now = Time.time;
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
                    Held = held, Protects = held && IsPinned(id), Wanted = TurretHoldWatch.Wanted(id),
                    Taken = split && takenTurrets.Contains(id),
                    FiredRecently = TurretAuraDriver.Fire.FiredRecently(id),
                    ShotSlime = TurretAuraDriver.Fire.ShootsSlime(id, now),
                    Rescuer = split && GuardSplit.NearestFree(Flat2(p), slimes) == me,
                });
            }
            var monster = _dTarget != null && !_dTarget.isEnemyDead ? _dTarget : PickDrawn(round, never);
            if (monster != null)
            {
                var victim = VictimOf(monster);
                threats.Add(new DistractThreat
                {
                    Kind = ThreatKind.Monster, Id = IdOf(monster), Name = NameOf(monster), Pos = Flat2(monster.transform.position),
                    ChasesPlayer = IsChasing(monster), NearWorker = NearWorkingSlime(round, monster),
                    HasVictim = victim != null && victim.isInsideFactory == inside, Victim = victim != null ? Flat2(victim.transform.position) : default, VictimName = victim != null ? victim.playerUsername : null,
                });
            }
            var choice = ThreatPick.Choose(Flat2(transform.position), players, threats, _tgThreat, Time.time - _tgSince);
            if (!choice.Found) { EndGuard("no threat"); return; }
            bool changed = !_tgThreat.HasValue || _tgThreat.Value.Kind != choice.Threat.Kind || _tgThreat.Value.Id != choice.Threat.Id;
            if (!changed && (choice.Threat.Kind == ThreatKind.Monster || (_tgTurret != null && _tgTurret.IsSpawned))) return;
            _tgThreat = choice.Threat;
            _tgSince = Time.time;
            if (DistractDebug) ModLog.Debug(ThreatPick.Line(choice));
            if (choice.Threat.Kind == ThreatKind.Monster)
            {
                if (_tgTurret != null)
                {
                    if (DistractDebug) ModLog.Debug(GuardLeave.LeaveLine(Ids(_tgGroup), GuardLeave.Reason(choice)));
                    _tgLeft = new List<Turret>(_tgGroup);
                    _tgLured = false;
                    _tgLeftAt = Time.time;
                    DanceEnd("target is a monster");
                }
                _tgTurret = null; _tgGroup.Clear(); _tgSpot = null;
                return;
            }
            var turret = TurretById(choice.Threat.Id);
            if (turret == null) { _tgThreat = null; return; }
            if (_dTarget != null) EndDistraction("guarding a turret");
            _tgTurret = turret;
            _tgGroup.Clear();
            _tgGroup.Add(turret);
            _tgLeft = null;
            _tgSpot = null;
        }

        /// <summary>A live slime of another kind that works outside, within the start distance of the monster.</summary>
        private static bool NearWorkingSlime(StartOfRound round, EnemyAI monster)
        {
            var at = Flat2(monster.transform.position);
            foreach (var o in GooSpawner.Live)
            {
                if (o == null || !o.IsSpawned || o.isEnemyDead || o.Kind == SlimeType.Distraction || o.InFacility || o.Captured || o.IsAway || o.IsAboard(round)) continue;
                if (DistractRoute.Dist(Flat2(o.transform.position), at) <= DistractStart.MinStartMeters) return true;
            }
            return false;
        }

        private static GuardTurret MakeGuardTurret(Turret t)
        {
            var aim = t.aimPoint != null ? t.aimPoint : t.transform;
            var facingT = t.forwardFacingPos != null ? t.forwardFacingPos : aim;
            var origin = t.centerPoint != null ? t.centerPoint.position : t.transform.position;
            return new GuardTurret
            {
                Id = TurretAuraDriver.IdOf(t), Pos = Flat2(origin), Facing = (facingT.forward.x, facingT.forward.z), Fire = (aim.forward.x, aim.forward.z),
                RotationRange = t.rotationRange, State = (TurretState)Mathf.Clamp((int)t.turretMode, 0, 3),
            };
        }

        /// <summary>True when the point is within the limit of every guarded turret and out of the fire of each.</summary>
        private bool SpotHoldsAll(Vector3 p, float limit)
        {
            foreach (var g in _tgGroup)
            {
                if (g == null || !g.IsSpawned) continue;
                if (Vector3.Distance(p, g.transform.position) > limit) return false;
                var gt = MakeGuardTurret(g);
                if (TurretCone.Targeted(gt.Pos, gt.Facing, gt.Fire, gt.RotationRange, Flat2(p), TargetRadius, false)) return false;
            }
            return true;
        }

        private bool InRangeOfAll(float range)
        {
            foreach (var g in _tgGroup)
                if (g != null && g.IsSpawned && Vector3.Distance(transform.position, g.transform.position) > range) return false;
            return true;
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
                var here = Flat2(transform.position);
                // Turrets near enough for one spot to hold them all, except the ones another slime guards.
                var taken = new HashSet<ulong>();
                foreach (var o in SplitPeers()) foreach (var g in o.GuardedTurrets) if (g != null) taken.Add(TurretAuraDriver.IdOf(g));
                var all = new List<GuardTurret>();
                var byId = new Dictionary<ulong, Turret>();
                foreach (var other in TurretAuraDriver.Turrets)
                {
                    if (other == null || !other.IsSpawned || (!other.turretActive && !TurretAuraHold.IsHeld(other)) || TurretInside(other) != InFacility) continue;
                    ulong oid = TurretAuraDriver.IdOf(other);
                    if (other != t && taken.Contains(oid)) continue;
                    all.Add(MakeGuardTurret(other));
                    byId[oid] = other;
                }
                var main = MakeGuardTurret(t);
                var members = TurretGuardSpot.Group(all, main, range, TargetRadius);
                (float x, float z) spot;
                string why = "";
                var guarded = new List<Turret> { t };
                bool ok = false;
                if (members.Count > 1 && TurretGuardSpot.PickGroup(members, here, range, TargetRadius, out spot, out var held, out why))
                {
                    ok = true;
                    guarded.Clear();
                    foreach (var m in held) if (byId.TryGetValue(m.Id, out var mt)) guarded.Add(mt);
                    if (guarded.Count == 0 || guarded[0] != t) { guarded.Remove(t); guarded.Insert(0, t); }
                }
                else ok = TurretGuardSpot.Pick(main.Pos, main.Facing, (aim.forward.x, aim.forward.z), t.rotationRange, state, here, range, TargetRadius, out spot, out why);
                if (!ok)
                {
                    ulong id = TurretAuraDriver.IdOf(t);
                    if (_tgSkipLogged.Add(id) && DistractDebug) ModLog.Debug($"Distraction Slime skips Turret #{id}: {why}.");
                    _tgTurret = null;
                    _tgGroup.Clear();
                    _tgThreat = null;
                    return false;
                }
                _tgGroup.Clear();
                _tgGroup.AddRange(guarded);
                var spot3 = new Vector3(spot.x, origin.y, spot.z);
                float snapLimit = guarded.Count > 1 ? range - TargetRadius : range * 0.75f;
                if (UnityEngine.AI.NavMesh.SamplePosition(spot3, out var hit, Mathf.Min(3f, range * 0.2f), UnityEngine.AI.NavMesh.AllAreas)
                    && SpotHoldsAll(hit.position, snapLimit))
                    spot3 = hit.position;
                _tgSpot = spot3;
                if (DistractDebug)
                {
                    if (guarded.Count > 1)
                    {
                        var dists = new List<string>();
                        foreach (var g in guarded) dists.Add($"{Vector3.Distance(spot3, g.transform.position):0.0} m");
                        ModLog.Debug($"Distraction Slime guards Turret {GuardLeave.TurretList(Ids(guarded))} from one spot: {string.Join(", ", dists)} (range {range:0.#}).");
                    }
                    else ModLog.Debug($"Distraction Slime guards Turret #{TurretAuraDriver.IdOf(t)} at {Vector3.Distance(spot3, t.transform.position):0.0} m (range {range:0.#}).");
                }
            }
            var at = _tgSpot.Value;
            if (DistractDebug && !InRangeOfAll(range)) ModLog.DebugEvery($"Distraction Slime is past its range of a guarded turret: mode {_mode}, {DistractRoute.Dist(Flat2(transform.position), Flat2(at)):0.0} m from its spot.");
            float flat = DistractRoute.Dist(Flat2(transform.position), Flat2(at));
            if (flat > Mathf.Min(1.5f, range * 0.15f) || Mathf.Abs(transform.position.y - at.y) > 3f
                || !InRangeOfAll(TurretGuardSpot.KeepMeters(range, _tgGroup.Count > 1, TargetRadius)))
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
