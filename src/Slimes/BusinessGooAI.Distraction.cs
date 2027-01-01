using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The Distraction Slime. The host picks a listed outdoor monster near the crew, hops away from the crew and the ship,
    /// and draws the monster after it with a bubbling call. A too-big slime is held by the monster, never killed.
    /// </summary>
    public partial class BusinessGooAI
    {
        private static readonly AudioClip?[] _callClips = new AudioClip?[DistractCall.Variants];
        private static readonly System.Random _callRandom = new System.Random();
        private int _lastVariant = -1;
        // Host: the monster being led, and when the next lure and call go out.
        private EnemyAI? _dTarget;
        // Kept so a log line works after Unity destroys the monster (a destroyed object throws on .name).
        private string? _dTargetName;
        private readonly LureProgress _lureProgress = new LureProgress();
        private bool _lureContact;

        /// <summary>Host only. Sets the drawn monster and the synced beacon flag with it.</summary>
        private void SetDTarget(EnemyAI? target)
        {
            _dTarget = target;
            _dTargetName = target != null ? NameOf(target) : null;
            PublishBeam();
            if (_sync != null && _sync.IsServer && _sync.IsSpawned && _sync.Distracting.Value != (target != null)) _sync.Distracting.Value = target != null;
        }
        private float _dNextLure;
        private float _dNextCall;
        // Hold. Every peer pins the slime to the monster's mouth or hand until _holdEnd. The host also keeps _holdHost.
        private EnemyAI? _holdMonster;
        private Transform? _holdPoint;
        private float _holdEnd;
        private bool _holdHost;
        internal bool HoldHost => _holdHost;
        private float _noGrabUntil;

        // Every peer. The monster being pulled off its path, and until when. The owner re-applies the pull each frame.
        private EnemyAI? _drawMonster;
        private float _drawUntil;
        private Vector3 _drawPos;
        private bool _drawRedirect;
        private readonly RedirectWatch _redirectWatch = new RedirectWatch();
        private Vector3 _lastSetDestination;
        private static readonly HashSet<string> CannotRedirectLogged = new HashSet<string>();

        // Host. The verdict on the current draw: made DrawOutcome.CheckSeconds after it starts.
        private float _outcomeAt = -1f;
        private float _outcomeSlimeDist;
        private bool _outcomeLured;
        private string? _outcomeBlock;
        // The owner counts the frames in which the monster's own AI replaced our destination.
        private int _redirFrames, _redirReplaced;
        private static readonly ChaseTracker Chases = new ChaseTracker();
        // Shared by every Distraction Slime: a monster one slime gave up on is off the list for all of them.
        private static readonly LureWaits Waits = new LureWaits();
        private readonly Dictionary<ulong, int> _waitLogged = new Dictionary<ulong, int>();
        private static float _chaseWatchAt;

        private bool DistractDebug => ModLog.DebugOn;

        /// <summary>Host only. True while this slime leads a monster.</summary>
        internal bool DistractActive => !ReferenceEquals(_dTarget, null);

        private static (float x, float z) Flat2(Vector3 v) => (v.x, v.z);

        private static string NameOf(EnemyAI m) => m.enemyType != null ? m.enemyType.enemyName : m.name;

        /// <summary>True when this Distraction Slime draws the monster: it can threaten the crew and passes the draw lists.</summary>
        private bool DrawsMonster(EnemyAI m)
        {
            return DistractRoute.Draws(NameOf(m), NeverDrawn(GoodForBusinessPlugin.ModConfig));
        }

        /// <summary>Monsters a Distraction Slime never draws: NeverDistracts plus the creatures not hostile to players.</summary>
        internal static ISet<string> NeverDrawn(Configuration.PluginConfig cfg)
        {
            return SlimeCombat.MergeNamesCached(cfg.DistractionNeverDistracts.Value, cfg.CreaturesNotHostileToPlayers.Value);
        }

        // Gorillas: their targetPlayer is always set near players, so the state says whether one chases.
        private static bool IsChasing(EnemyAI m) => m is BaboonBirdAI hawk ? HawkFocus(hawk) != null && hawk.aggressiveMode == 2 // aggressiveMode 2 as "attacking" is unproven until a play test
            : m is GiantKiwiAI kiwi ? (object?)kiwi.attackingThreat is PlayerControllerB
            : Compat.LethalGorilla.IsGorilla(m) ? Compat.LethalGorilla.ChasesPlayer(m) : Compat.JpogRaptor.IsRaptor(m) ? Compat.JpogRaptor.ChasesPlayer(m) : m is HoarderBugAI ? AngerOf(m) == true : m.targetPlayer != null || (m is ForestGiantAI g && g.chasingPlayer != null);

        /// <summary>The player a baboon hawk is focused on, or null.</summary>
        private static PlayerControllerB? HawkFocus(BaboonBirdAI h)
            => h.focusingOnThreat && h.focusedThreat != null && h.focusedThreat.type == ThreatType.Player ? h.focusedThreat.threatScript as PlayerControllerB : null;

        /// <summary>The player a monster attacks, when known.</summary>
        private static PlayerControllerB? VictimOf(EnemyAI m)
            => m is BaboonBirdAI h ? HawkFocus(h) : m is GiantKiwiAI k ? (object?)k.attackingThreat as PlayerControllerB : m.targetPlayer;

        /// <summary>The Kidnapper fox menaces a player it stares at. Hawks are judged as a group in PickDrawn.</summary>
        private static PlayerControllerB? FoxStare(EnemyAI m) => m is BushWolfEnemy fox ? fox.staringAtPlayer : null;

        /// <summary>Players on the slime's side in the same order as PlayerSpots.</summary>
        private static List<PlayerControllerB> SidePlayerScripts(bool inside)
        {
            var list = new List<PlayerControllerB>();
            var round = StartOfRound.Instance;
            if (round == null) return list;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory == inside) list.Add(p);
            return list;
        }

        /// <summary>Null when the monster has no anger state. A Hoarding bug is angry only while it chases or is angry at a player.</summary>
        private static bool? AngerOf(EnemyAI m)
        {
            if (m is HoarderBugAI h) return h.inChase || (h.isAngry && h.angryAtPlayer != null);
            return null;
        }

        private LureFacts FactsOf(EnemyAI m, ISet<string> never)
        {
            if (m == null) return new LureFacts { Exists = false }; // a destroyed monster is Unity-null
            return new LureFacts
            {
                Exists = true,
                Spawned = m.NetworkObject != null && m.NetworkObject.IsSpawned,
                Dead = m.isEnemyDead,
                AiEnabled = m.enabled,
                Active = m.gameObject.activeInHierarchy,
                Drawn = DistractRoute.Draws(NameOf(m), never) && m.isOutside == !InFacility,
                Angry = AngerOf(m),
            };
        }
        private string DrawLine(EnemyAI m, string verb)
        {
            string chase = IsChasing(m) && m.targetPlayer != null ? $", chasing {m.targetPlayer.playerUsername}" : IsChasing(m) ? ", chasing a player" : "";
            return $"Distraction Slime ({SizeText()}, stage {SizeStage.Value}) {verb} {NameOf(m)}, {DistractRoute.Dist(Flat2(transform.position), Flat2(m.transform.position)):0} m away{chase}.";
        }

        private string SizeText() => IsTooBig ? "too big" : "grown";

        private readonly DistractDance _dance = new DistractDance();

        /// <summary>Host only. The dance starts when a draw starts and ends with the lure. The synced flag is visual only.</summary>
        private void DanceStart(EnemyAI monster)
        {
            if (!GoodForBusinessPlugin.ModConfig.DanceWhileDistracting.Value || _sync == null) return;
            var line = _dance.Start(Time.time, NameOf(monster), DistractRoute.Dist(Flat2(transform.position), Flat2(monster.transform.position)));
            _sync.DistractDancing.Value = true;
            if (line != null) ModLog.Debug(line);
        }

        private void DanceEnd(string why)
        {
            var line = _dance.End(Time.time, why);
            if (_sync != null && _sync.IsServer && _sync.DistractDancing.Value) _sync.DistractDancing.Value = false;
            if (line != null) ModLog.Debug(line);
        }

        private void EndDistraction(string why)
        {
            DanceEnd(why);
            if (_dTarget != null && Compat.JpogRaptor.IsRaptor(_dTarget)) Compat.JpogRaptor.Release(_dTarget);
            if (ReferenceEquals(_dTarget, null)) return;
            if (DistractDebug) ModLog.Debug($"Distraction Slime releases {_dTargetName}: {why}.");
            SetDTarget(null);
            if (_mode == Mode.Out) _plan.Rest(1f);
        }

        private static List<(float x, float z)> PlayerSpots(bool inside = false)
        {
            var list = new List<(float x, float z)>();
            var round = StartOfRound.Instance;
            if (round == null) return list;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory == inside)
                    list.Add(Flat2(p.transform.position));
            return list;
        }

        /// <summary>Host only. Returns true while the job runs, so the normal wander and roam rules skip this tick.</summary>
        private bool RunDistraction(StartOfRound round)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (RunDistractInside(round)) return true;
            bool can = cfg.SlimesWander.Value && round.shipHasLanded && !round.hangarDoorsClosed && !ShipRecall.Active
                && (!InFacility || !IsTooBig) && !IsAway && !TooBigCompany(round) && round.elevatorTransform != null;
            if (!can) { EndGuard("the ship is not open and landed"); EndDistraction("the ship is not open and landed"); return false; }
            var never = NeverDrawn(cfg);
            if (TurretGuardTick(round, never)) return true;
            ChaseWatchTick(never);
            OutcomeTick();
            if (!ReferenceEquals(_dTarget, null))
            {
                var ended = LureEnd.Check(FactsOf(_dTarget!, never));
                if (ended != LureEndReason.None)
                {
                    EndDistraction(ended.Text());
                    return false;
                }
                float notice0 = DistractReach();
                var cur = new DistractMonster { Outside = _dTarget.isOutside, Pos = Flat2(_dTarget.transform.position), Y = _dTarget.transform.position.y };
                if (DistractRoute.ShouldRelease(Flat2(transform.position), transform.position.y, !InFacility, cur, notice0))
                {
                    bool side = cur.Outside != !InFacility;
                    EndDistraction(side ? "inside/outside the facility" : $"too far, {DistractRoute.Dist3(Flat2(transform.position), transform.position.y, cur.Pos, cur.Y):0} m (release at {notice0 * DistractRoute.ReleaseFactor:0} m)");
                    return false;
                }
                if (_lureProgress.Feed(Time.time, DistractRoute.Dist3(Flat2(transform.position), transform.position.y, cur.Pos, cur.Y), _lureContact))
                {
                    var failed = _dTarget;
                    string failedName = _dTargetName ?? "monster";
                    EndDistraction(LureEndReason.NoProgress.Text());
                    if (failed != null)
                    {
                        ulong fid = IdOf(failed);
                        var (nearNow, victimNow) = WaitFacts(failed);
                        Waits.Note(fid, Time.time, SlimeLaunch.LandingId, nearNow, victimNow);
                        int n = Waits.Failures(fid);
                        if (DistractDebug) ModLog.Debug(LureWaits.GiveUpLine(failedName, n, LureWaits.WaitSeconds(n)));
                    }
                    return false;
                }
                _lureContact = false;
            }
            else
            {
                var pick = PickDrawn(round, never);
                if (pick == null) return false;
                SetDTarget(pick);
                _dNextLure = 0f;
                _dNextCall = 0f;
                _dNextRepick = Time.time + 1f;
                _mode = Mode.Out;
                _plan.Rest(0f);
                if (DistractDebug) ModLog.Debug(DrawLine(pick, "draws"));
                DanceStart(pick);
                _lureProgress.Begin(Time.time, DistractRoute.Dist3(Flat2(transform.position), transform.position.y, Flat2(pick.transform.position), pick.transform.position.y));
                _lureContact = false;
                NoteGorillaDraw();
                BeginOutcome();
            }
            // While leading a calm monster, look once per second for one that chases a player, and swap to it.
            if (_dTarget != null && Time.time >= _dNextRepick)
            {
                _dNextRepick = Time.time + 1f;
                var other = PickDrawn(round, never);
                if (other != null && other != _dTarget && DistractRoute.ShouldSwitch(IsChasing(_dTarget), IsChasing(other)))
                {
                    if (DistractDebug) ModLog.Debug(DrawLine(_dTarget, "releases"));
                    if (Compat.JpogRaptor.IsRaptor(_dTarget)) Compat.JpogRaptor.Release(_dTarget);
                    SetDTarget(other);
                    _dNextLure = 0f;
                    if (DistractDebug) ModLog.Debug(DrawLine(_dTarget, "draws"));
                    DanceStart(_dTarget);
                    _lureProgress.Begin(Time.time, DistractRoute.Dist3(Flat2(transform.position), transform.position.y, Flat2(_dTarget.transform.position), _dTarget.transform.position.y));
                    _lureContact = false;
                    NoteGorillaDraw();
                    BeginOutcome();
                }
            }
            var target = _dTarget;
            if (target is null || !target) return false;
            var elevator = round.elevatorTransform; // the gate above checked it, so a null here ends the tick
            if (elevator is null) return false;
            // A chase beyond the lure reach: jump to the distraction distance first, then lure as usual.
            _dApproach = JumpReach > 0f && DistractRoute.Dist3(Flat2(transform.position), transform.position.y, Flat2(target.transform.position), target.transform.position.y) > cfg.DistractionNoticeMeters.Value;
            if (_dApproach) { DistractApproach(round, cfg.DistractionNoticeMeters.Value); return true; }
            // Quiet while the slime is near the crew or the ship, or the monster would pass a player to reach it.
            bool chasing = IsChasing(target);
            bool redirect = chasing && DistractRoute.CanRedirect(Flat2(transform.position), Flat2(target.transform.position), PlayerSpots(InFacility), Flat2(elevator.position), cfg.DistractionNoticeMeters.Value, DistractRoute.SafeMeters);
            bool holdCall = DistractRoute.CanCallFromHere(Flat2(transform.position), Flat2(target.transform.position), PlayerSpots(InFacility), IsTooBig, DistractRoute.SafeMeters);
            if (holdCall) redirect = chasing;
            if (Time.time >= _dNextLure && target.NetworkObject != null
                && (redirect || holdCall || !chasing && DistractRoute.CanLure(Flat2(transform.position), Flat2(target.transform.position), PlayerSpots(InFacility), Flat2(elevator.position), DistractRoute.SafeMeters)))
            {
                _outcomeBlock = null;
                if (Compat.LethalGorilla.IsGorilla(target)) LeadGorillas(round, never);
                else if (Compat.JpogRaptor.IsRaptor(target)) LeadRaptor(target);
                _outcomeLured = true;
                bool siren = Time.time >= _dNextCall;
                _dNextLure = Time.time + 1f;
                if (siren) _dNextCall = Time.time + DistractCall.RepeatSeconds;
                LureClientRpc(new NetworkObjectReference(target.NetworkObject), transform.position, siren, cfg.DistractionNoticeMeters.Value, redirect && !Compat.LethalGorilla.IsGorilla(target) && !Compat.JpogRaptor.IsRaptor(target)); // a gorilla and a raptor are steered by their own states
            }
            if (!_outcomeLured && Time.time >= _dNextLure) _outcomeBlock = chasing ? "the slime stayed quiet: too near the crew or a player is in the way" : "the slime stayed quiet: too near the crew or the ship";
            if (!_outcomeLured && _outcomeBlock != null && Time.time >= _dNextLure && Compat.LethalGorilla.IsGorilla(target) && !Compat.LethalGorilla.TargetsSlime(target, this) && !_gateShutLogged)
            {
                _gateShutLogged = true;
                ModLog.Debug(GorillaDraw.NotSettable(NameOf(target), "lure gate shut: " + _outcomeBlock));
            }
            if (_mode != Mode.Out && !_holdHost) _mode = Mode.Out;
            return true;
        }

        private float _dNextRepick;
        private bool _dApproach;
        private Vector3? _dApproachSpot;
        private float _dApproachLogAt;

        /// <summary>The reach of this slime to a chase. The lure reach, or the jump reach when it can jump.</summary>
        internal float DistractReach()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float notice = cfg.DistractionNoticeMeters.Value;
            float jump = JumpReach;
            if (jump <= 0f) return notice;
            return Mathf.Max(notice, Mathf.Min(IsTooBig ? cfg.DistractionJumpReachMetersTooBig.Value : cfg.DistractionJumpReachMeters.Value, jump));
        }

        /// <summary>Host only. The slime is beyond the lure reach of a chasing monster: super jump to its distraction distance, or walk there.</summary>
        private void DistractApproach(StartOfRound round, float notice)
        {
            var m = _dTarget;
            if (m == null) return;
            var mpos = m.transform.position;
            var players = PlayerSpots(InFacility);
            var ship = Flat2(round.elevatorTransform.position);
            float meters = HelperJump.DistractMeters(SlimeCombat.Reach(m.enemyType != null ? m.enemyType.enemyName : null), TargetRadius);
            (float x, float z)? chased = m.targetPlayer != null && m.targetPlayer.isInsideFactory == InFacility ? Flat2(m.targetPlayer.transform.position) : ((float x, float z)?)null;
            var monster = Flat2(mpos);
            List<(float x, float z)> Ring() => HelperJump.DistractRing(monster, chased, players, ship, meters, notice);
            var ring = Ring();
            if (ring.Count == 0)
            {
                _dApproachSpot = null;
                if (Time.time >= _dApproachLogAt) { _dApproachLogAt = Time.time + 10f; ModLog.Debug($"Distraction Slime has no safe spot at {meters:0} m from {NameOf(m)}; it stays."); }
                return;
            }
            var spot = new Vector3(ring[0].x, mpos.y, ring[0].z);
            _dApproachSpot = spot;
            if (_mode != Mode.Out) { _mode = Mode.Out; _plan.Rest(0f); }
            if (GoFast(round, spot, HelperJump.Reason("distract", NameOf(m)), Ring, urgent: IsChasing(m)) is string stuck && Time.time >= _dApproachLogAt)
            {
                _dApproachLogAt = Time.time + 10f;
                ModLog.Debug($"Distraction Slime cannot set off: {stuck}.");
            }
        }
        private bool _gateShutLogged;
        private readonly HashSet<ulong> _gorillaLogged = new HashSet<ulong>();

        private static ulong IdOf(EnemyAI m) => m.NetworkObject != null ? m.NetworkObject.NetworkObjectId : (ulong)m.GetInstanceID();

        /// <summary>Host only. A new draw: forget the gorillas logged for the last one, and log the pack when the monster is a gorilla.</summary>
        private void NoteGorillaDraw()
        {
            _gorillaLogged.Clear();
            _gateShutLogged = false;
            if (_dTarget == null || !Compat.LethalGorilla.IsGorilla(_dTarget)) return;
            ModLog.Debug(GorillaDraw.Draws(NameOf(_dTarget), 1 + Compat.LethalGorilla.Pack(_dTarget).Count));
        }

        /// <summary>Host only, at the lure gate. The drawn gorilla and each pack member that passes the same rules take the slime as target.</summary>
        private void LeadGorillas(StartOfRound round, ISet<string> never)
        {
            if (_dTarget == null) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var here = Flat2(transform.position);
            var ship = Flat2(round.elevatorTransform.position);
            var group = new List<EnemyAI> { _dTarget };
            foreach (var m in Compat.LethalGorilla.Pack(_dTarget))
            {
                if (!DistractRoute.Draws(NameOf(m), never)) continue;
                var at = Flat2(m.transform.position);
                bool ok = Compat.LethalGorilla.ChasesPlayer(m)
                    ? DistractRoute.CanRedirect(here, at, PlayerSpots(InFacility), ship, cfg.DistractionNoticeMeters.Value, DistractRoute.SafeMeters) || DistractRoute.CanCallFromHere(here, at, PlayerSpots(InFacility), IsTooBig, DistractRoute.SafeMeters)
                    : DistractRoute.CanLure(here, at, PlayerSpots(InFacility), ship, DistractRoute.SafeMeters);
                if (ok) group.Add(m);
            }
            foreach (var g in group)
            {
                if (g.isEnemyDead) continue;
                bool seen = _gorillaLogged.Contains(IdOf(g));
                if (!Compat.LethalGorilla.TargetsSlime(g, this))
                {
                    bool took = Compat.LethalGorilla.TakeTarget(g, this, out var why);
                    if (g == _dTarget) _outcomeBlock = took ? null : why ?? "unknown";
                    if (!seen)
                    {
                        _gorillaLogged.Add(IdOf(g));
                        ModLog.Debug((took ? GorillaDraw.Takes(NameOf(g)) : GorillaDraw.NotSettable(NameOf(g), why ?? "unknown")));
                    }
                }
                else if (!seen)
                {
                    // The gorilla already targets the slime: say so once, so the line is never missing.
                    _gorillaLogged.Add(IdOf(g));
                    ModLog.Debug(GorillaDraw.Already(NameOf(g)));
                }
                Compat.LethalGorilla.KeepTarget(g, this);
            }
        }
        /// <summary>Host only, at the lure gate. The raptor walks to the slime through its own help-call mode.</summary>
        private void LeadRaptor(EnemyAI r)
        {
            if (r.isEnemyDead) return;
            if (Compat.JpogRaptor.WhyNotTaken(r) == null) { Compat.JpogRaptor.KeepTarget(r, transform); return; }
            bool took = Compat.JpogRaptor.TakeTarget(r, transform, out var why);
            if (r == _dTarget) _outcomeBlock = took ? null : why ?? "unknown";
            if (!took && why != null && CannotRedirectLogged.Add(NameOf(r)))
                ModLog.Debug($"Distraction Slime cannot redirect '{NameOf(r)}': {why}.");
        }

        /// <summary>Host only. A draw started: check what the monster did after CheckSeconds.</summary>
        private void BeginOutcome()
        {
            if (_dTarget == null) return;
            _outcomeAt = Time.time + DrawOutcome.CheckSeconds;
            _outcomeSlimeDist = Vector3.Distance(transform.position, _dTarget.transform.position);
            _outcomeLured = false;
            _outcomeBlock = null;
            _redirFrames = _redirReplaced = 0;
        }

        /// <summary>Host only. Logs once per draw whether the monster took the slime as target.</summary>
        private void OutcomeTick()
        {
            if (_outcomeAt < 0f || Time.time < _outcomeAt) return;
            _outcomeAt = -1f;
            var m = _dTarget;
            if (m == null || m.isEnemyDead) return;
            string? kindWhy = null;
            bool? kind = Compat.LethalGorilla.IsGorilla(m) ? Compat.LethalGorilla.TargetsSlime(m, this) : (bool?)null;
            int? state = null;
            if (Compat.JpogRaptor.IsRaptor(m))
            {
                kindWhy = Compat.JpogRaptor.WhyNotTaken(m);
                kind = kindWhy == null;
                state = m.currentBehaviourStateIndex;
            }
            bool replaced = _redirFrames > 0 && _redirReplaced * 2 > _redirFrames;
            float delta = Vector3.Distance(transform.position, m.transform.position) - _outcomeSlimeDist;
            string? player = m.targetPlayer != null ? m.targetPlayer.playerUsername : null;
            var v = DrawOutcome.Judge(kind, _outcomeBlock, replaced, player, delta, kindWhy);
            ModLog.Debug((v.Takes ? DistractStart.Takes(NameOf(m), state) : DistractStart.Keeps(NameOf(m), player, v.Reason ?? "unknown", state)));
        }

        /// <summary>
        /// Host only, once per AI tick for all Distraction Slimes (the first caller within a quarter second runs it).
        /// Finds each chase that starts on a player, and logs once per chase when no slime is within the reach.
        /// </summary>
        private void ChaseWatchTick(ISet<string> never)
        {
            if (Time.time < _chaseWatchAt) return;
            _chaseWatchAt = Time.time + 0.25f;
            var enemies = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (enemies == null) return;
            foreach (var e in enemies)
            {
                if (e == null) continue;
                ulong id = IdOf(e);
                bool chasing = !e.isEnemyDead && e.isOutside && DistractRoute.Draws(NameOf(e), never) && IsChasing(e);
                if (!Chases.Update(id, chasing) || !chasing) continue;
                float best = float.PositiveInfinity;
                bool covered = false;
                foreach (var g in GooSpawner.Live)
                {
                    if (g == null || g.Kind != SlimeType.Distraction || g.isEnemyDead || g.InFacility || g.IsAway) continue;
                    float d = Vector3.Distance(g.transform.position, e.transform.position);
                    best = Mathf.Min(best, d);
                    if (!DistractStart.OutOfReach(d, g.DistractReach())) covered = true;
                }
                if (float.IsPositiveInfinity(best) || covered) continue;
                if (Chases.TryMarkTooFar(id)) ModLog.Debug(DistractStart.TooFar(best));
            }
        }

        internal static void ResetChases() => Chases.Reset();
        internal static void ResetLureWaits() => Waits.Reset();

        /// <summary>Host only. Whether the monster is within the danger distance of a player, and the id of the player it chases (-1 for none).</summary>
        private (bool near, long victim) WaitFacts(EnemyAI m)
        {
            float speed = m.agent != null ? m.agent.speed : 0f;
            float reach = GoodForBusinessPlugin.ModConfig.DistractionNoticeMeters.Value;
            bool near = DistractRoute.NearestPlayer(Flat2(m.transform.position), PlayerSpots(InFacility)) <= DistractStart.StartMeters(speed, reach);
            var v = VictimOf(m);
            return (near, v != null ? (long)v.playerClientId : -1L);
        }

        /// <summary>Monsters already logged as skipped this landing. Cleared at take-off.</summary>
        internal static readonly HashSet<ulong> SkipLogged = new HashSet<ulong>();
        internal static void ClearFarLogs() { _hawkLogged.Clear(); _farLogged.Clear(); }

        /// <summary>Host only. The drawn monster to lead now, or null.</summary>
        private EnemyAI? PickDrawn(StartOfRound round, ISet<string> never)
        {
            var enemies = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (enemies == null || enemies.Count == 0) return null;
            var ms = new List<DistractMonster>(enemies.Count);
            // Another too-big Distraction Slime outside already leads this monster or its group: the second one takes another.
            var led = new HashSet<EnemyAI>();
            foreach (var o in SplitPeers()) if (o.LedMonster != null) led.Add(o.LedMonster);
            var scripts = SidePlayerScripts(InFacility);
            var spots = new List<(float x, float z)>();
            foreach (var p in scripts) spots.Add(Flat2(p.transform.position));
            // Baboon hawks outside are judged together: a group near a player is a threat before it attacks.
            var hawkIdx = new List<int>();
            var hawkFacts = new List<HawkFacts>();
            for (int k = 0; k < enemies.Count; k++)
            {
                if (!(enemies[k] is BaboonBirdAI h) || h.isEnemyDead || h.isOutside == InFacility) continue;
                var f = HawkFocus(h);
                hawkIdx.Add(k);
                hawkFacts.Add(new HawkFacts { Pos = Flat2(h.transform.position), FocusedPlayer = f != null ? scripts.IndexOf(f) : -1 });
            }
            var hawkMenace = new Dictionary<int, (int victim, int size)>();
            var hawkGroup = new Dictionary<int, int>();
            var hawkGroupIds = DistractMenace.Groups(hawkFacts.ConvertAll(f => f.Pos), DistractMenace.HawkGroupMeters);
            for (int k = 0; k < hawkIdx.Count; k++)
            {
                hawkGroup[hawkIdx[k]] = hawkGroupIds[k] + 1;
                if (DistractMenace.HawkMenaces(k, hawkFacts, spots, out int victim, out int size)) hawkMenace[hawkIdx[k]] = (victim, size);
            }
            var ledGroups = new HashSet<int>();
            for (int k = 0; k < enemies.Count; k++)
                if (enemies[k] != null && led.Contains(enemies[k]) && hawkGroup.TryGetValue(k, out int lg)) ledGroups.Add(lg);
            int mi = 0;
            foreach (var e in enemies)
            {
                bool menaces = hawkMenace.ContainsKey(mi);
                var stare = e != null ? FoxStare(e) : null;
                float waitLeft = 0f;
                if (e != null && !e.isEnemyDead && Waits.Failures(IdOf(e)) > 0)
                {
                    var (wNear, wVictim) = WaitFacts(e);
                    waitLeft = Waits.SecondsLeft(IdOf(e), Time.time, SlimeLaunch.LandingId, wNear, wVictim);
                }
                if (stare != null && scripts.Contains(stare) && DistractMenace.FoxMenaces(Flat2(e!.transform.position), Flat2(stare.transform.position))) menaces = true;
                ms.Add(new DistractMonster
                {
                    Name = e != null && e.enemyType != null ? e.enemyType.enemyName : null,
                    Alive = e != null && !e.isEnemyDead && !led.Contains(e),
                    Outside = e != null && e.isOutside,
                    Pos = e != null ? Flat2(e.transform.position) : default,
                    Y = e != null ? e.transform.position.y : 0f,
                    Chasing = e != null && IsChasing(e),
                    Speed = e != null && e.agent != null ? e.agent.speed : 0f,
                    Angry = e != null ? AngerOf(e) : null,
                    Menaces = menaces,
                    Group = hawkGroup.TryGetValue(mi, out int gid) ? gid : 0,
                    WaitSeconds = waitLeft,
                });
                mi++;
            }
            var peers = new List<DistractPeer>();
            foreach (var o in SplitPeers())
                peers.Add(new DistractPeer { Pos = Flat2(o.transform.position), Reach = o.DistractReach(), Leading = o.LedMonster != null, GuardingFired = o.GuardingTurret && o.GuardedFiredRecently() });
            var skips = new List<(int index, DistractSkip why)>();
            var here = Flat2(transform.position);
            float notice = GoodForBusinessPlugin.ModConfig.DistractionNoticeMeters.Value;
            int i = DistractRoute.PickTarget(ms, spots, Flat2(round.elevatorTransform.position), here, transform.position.y, !InFacility, notice, never, skips, DistractReach() > notice ? DistractReach() : 0f, ledGroups, IsTooBig && !InFacility ? peers : null);
            if (DistractDebug)
                foreach (var (idx, why) in skips)
                {
                    if (why == DistractSkip.Waiting && enemies[idx] != null)
                    {
                        ulong wid = IdOf(enemies[idx]);
                        int wf = Waits.Failures(wid);
                        if (!_waitLogged.TryGetValue(wid, out int last) || last != wf)
                        {
                            _waitLogged[wid] = wf;
                            ModLog.Debug(LureWaits.SkipLine(NameOf(enemies[idx]), ms[idx].WaitSeconds, wf));
                        }
                        continue;
                    }
                    if (why != DistractSkip.OtherSide && why != DistractSkip.FarFromCrew && why != DistractSkip.TooFar && why != DistractSkip.NoThreat && why != DistractSkip.Calm && why != DistractSkip.Led && why != DistractSkip.OtherSlime) continue;
                    var e = enemies[idx];
                    if (e == null || !SkipLogged.Add(e.NetworkObject != null ? e.NetworkObject.NetworkObjectId : (ulong)e.GetInstanceID())) continue;
                    string reason = why == DistractSkip.OtherSide ? "inside or outside the facility, not the slime's side" : why == DistractSkip.Calm ? "calm, not hostile to players while calm" : why == DistractSkip.NoThreat ? "no chase and not near a player" : why == DistractSkip.Led ? "another slime leads its group" : why == DistractSkip.FarFromCrew ? $"far from every player ({DistractRoute.NearestPlayer(ms[idx].Pos, spots):0} m), it only holds a player target: no super jump" : why == DistractSkip.OtherSlime ? "a nearer free slime goes" : $"beyond {notice:0} m";
                    ModLog.Debug($"Distraction Slime skips {NameOf(e)}, {DistractRoute.Dist3(here, transform.position.y, ms[idx].Pos, ms[idx].Y):0} m away: {reason}.");
                }
            if (i >= 0 && ms[i].Menaces && hawkMenace.TryGetValue(i, out var hm) && hm.victim >= 0 && _hawkLogged.Add((ulong)ms[i].Group))
                ModLog.Debug(DistractMenace.HawkGroupLine(hm.size, scripts[hm.victim].playerUsername));
            if (i >= 0 && DistractDebug && DistractRoute.Dist3(here, transform.position.y, ms[i].Pos, ms[i].Y) > notice && _farLogged.Add(IdOf(enemies[i])))
            {
                var m = enemies[i];
                var victim = m.targetPlayer != null ? m.targetPlayer : HawkVictim(scripts, hawkMenace, i) ?? FoxStare(m);
                bool jump = SuperJumpOn && !InFacility;
                ModLog.Debug(DistractStart.FarLine(SizeText(), NameOf(m), victim != null ? victim.playerUsername : "a player", DistractRoute.Dist3(here, transform.position.y, ms[i].Pos, ms[i].Y), jump, ms[i].Chasing));
            }
            return i < 0 ? null : enemies[i];
        }

        private static PlayerControllerB? HawkVictim(List<PlayerControllerB> scripts, Dictionary<int, (int victim, int size)> menace, int index)
            => menace.TryGetValue(index, out var v) && v.victim >= 0 && v.victim < scripts.Count ? scripts[v.victim] : null;

        private static readonly HashSet<ulong> _hawkLogged = new HashSet<ulong>();
        private static readonly HashSet<ulong> _farLogged = new HashSet<ulong>();

        /// <summary>Host only. Picks the next hop goal. It is never nearer a player or the ship. With no safe goal it takes the least bad hop or holds.</summary>
        private void PickDistractGoal(StartOfRound round)
        {
            bool aboard = IsAboard(round);
            Vector3 anchor = aboard && ShipExit.TryOutsideWorld(round, out var exitOut) ? exitOut : transform.position;
            var players = PlayerSpots(InFacility);
            var ship = Flat2(round.elevatorTransform.position);
            var cands = new List<(float x, float z)>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2f / 12f;
                var p = anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * DistractRoute.HopRing;
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (GoodForBusinessAPI.IsWanderBlocked(hit.position)) continue;
                if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(hit.position)) continue;
                cands.Add(Flat2(hit.position));
            }
            (float x, float z)? monster = _dTarget != null ? Flat2(_dTarget.transform.position) : ((float, float)?)null;
            var doorPos = ShipExit.TryOutsideWorld(round, out var exitPoint) ? exitPoint : round.elevatorTransform.position;
            var move = DistractRoute.ChooseMove(Flat2(anchor), monster, players, Flat2(doorPos), cands, DistractRoute.SafeMeters, IsTooBig, out var spot);
            DistractTally.Landing.Add(move);
            if (move == DistractMove.Safe || move == DistractMove.LeastBad) _plan.SetGoal(spot, false);
            else _plan.Rest(1f);
            if (DistractDebug)
            {
                var from = move == DistractMove.Safe || move == DistractMove.LeastBad ? spot : Flat2(anchor);
                float crew = DistractRoute.CrewDistance(from, players, Flat2(doorPos));
                string mon = monster.HasValue && players.Count > 0 ? $", monster {DistractRoute.CrewDistance(monster.Value, players, null):0} m from the nearest player" : "";
                ModLog.DebugEvery($"Distraction Slime hop: {move.Text()}, {crew:0} m from the crew{mon}.");
            }
        }

        /// <summary>Every peer. The call plays on the slime. The monster hears a noise, and its owner steers it when it has no player target.</summary>
        [ClientRpc]
        private void LureClientRpc(NetworkObjectReference monsterRef, Vector3 pos, bool siren, float meters, bool redirect)
        {
            try
            {
                if (DistractCall.ShouldPlay(siren, HoldingTurret, Time.time - LastCallTime))
                    PlayCall();
                try
                {
                    var round = RoundManager.Instance;
                    if (round != null) round.PlayAudibleNoise(pos, meters, 0.9f, 0, false, 41871);
                    if (!monsterRef.TryGet(out var obj)) return;
                    var monster = obj.GetComponent<EnemyAI>();
                    if (monster == null || monster.isEnemyDead || !DrawsMonster(monster)) return;
                    if (_drawMonster != monster || Time.time > _drawUntil + 1f)
                    {
                        _redirectWatch.ResetAll();
                        _lastSetDestination = default;
                    }
                    _drawMonster = monster;
                    _drawPos = pos;
                    _drawUntil = Time.time + 1.5f;
                    _drawRedirect = redirect;
                    if (!monster.IsOwner) return;
                    if (monster is MouthDogAI dog)
                    {
                        if (dog.targetPlayer == null) dog.EnrageDogOnLocalClient(pos, 0f, false, false);
                    }
                    else if (monster is ForestGiantAI giant && giant.chasingPlayer == null)
                    {
                        giant.investigating = true;
                        giant.hasBegunInvestigating = false;
                        giant.investigatePosition = pos;
                    }
                }
                catch (System.Exception e) { ModLog.WarnEvery($"Lure problem: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.LureClientRpc", faultEx, this);
            }
        }

        private AudioSource? _callAudio;

        private void PlayCall()
        {
            LastCallTime = Time.time;
            try
            {
                if (IsFloating) return;
                float volume = DistractCall.SourceVolume(GoodForBusinessPlugin.ModConfig.SirenVolume.Value);
                if (volume <= 0f)
                {
                    if (ModLog.DebugOn) ModLog.Debug("Distraction Slime: call (SirenVolume 0, not played)");
                    return;
                }
                int choices = _lastVariant < 0 ? DistractCall.Variants : DistractCall.Variants - 1;
                int variant = DistractCall.NextVariant(_lastVariant, _callRandom.Next(choices));
                var clip = _callClips[variant];
                if (clip == null)
                {
                    var data = DistractCall.Samples(variant);
                    clip = AudioClip.Create($"GfbDistractCall{variant}", data.Length, 1, DistractCall.SampleRate, false);
                    clip.SetData(data, 0);
                    _callClips[variant] = clip;
                }
                if (_callAudio == null)
                {
                    var go = new GameObject("CallSFX");
                    go.transform.SetParent(transform, false);
                    _callAudio = go.AddComponent<AudioSource>();
                    _callAudio.playOnAwake = false;
                    _callAudio.spatialBlend = 1f;
                    _callAudio.rolloffMode = AudioRolloffMode.Linear;
                    _callAudio.minDistance = DistractCall.MinDistance;
                    _callAudio.outputAudioMixerGroup = EnemySfxGroup();
                }
                bool big = IsTooBig;
                _callAudio.maxDistance = DistractCall.MaxDistanceFor(big);
                _callAudio.pitch = DistractCall.PitchFor(big);
                _callAudio.volume = volume;
                _callAudio.clip = clip;
                _callAudio.Play();
                _lastVariant = variant;
                if (ModLog.DebugOn)
                {
                    float nearest = float.MaxValue;
                    var round = StartOfRound.Instance;
                    if (round != null && round.allPlayerScripts != null)
                    {
                        foreach (var pl in round.allPlayerScripts)
                        {
                            if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                            float d = Vector3.Distance(pl.transform.position, transform.position);
                            if (d < nearest) nearest = d;
                        }
                    }
                    string who = nearest == float.MaxValue ? "no player" : $"nearest player {nearest:F0} m";
                    ModLog.Debug($"Distraction Slime: call, {who}, variant {variant}" + (big ? ", too big" : ""));
                }
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Call failed: {e.Message}");
            }
        }

        // ---- Hold: a too-big slime is carried in the mouth or hand of a monster that cannot kill it ----

        private static Transform? AttachPoint(EnemyAI monster)
        {
            if (monster is MouthDogAI dog) return dog.mouthGrip;
            if (monster is ForestGiantAI giant) return giant.holdPlayerPoint;
            return null;
        }

        /// <summary>Host only. A monster that distracts this slime grabs it. Returns true when a hold or a knock-back started.</summary>
        internal bool BeginHold(EnemyAI monster)
        {
            if (!IsServer || isEnemyDead || !IsTooBig || _holdHost || Captured || Time.time < _noGrabUntil) return false;
            WakeNap(WakeReason.Hold);
            if (Compat.LethalGorilla.IsGorilla(monster)) return false; // a gorilla grabs with its own grab
            var round = StartOfRound.Instance;
            if (round == null || monster == null || monster.NetworkObject == null) return false;
            DropRiders("base grabbed");
            string name = NameOf(monster);
            var point = AttachPoint(monster);
            if (monster == _dTarget) _lureContact = true;
            if (point == null)
            {
                KnockBack(monster);
                return true;
            }
            float secs = DistractRoute.HoldSeconds(name);
            _holdHost = true;
            _holdMonster = monster;
            _holdEnd = Time.time + secs;
            _plan.Rest(secs + 0.5f);
            if (DistractDebug) ModLog.Debug($"Too-big Distraction Slime is held by {name} for {secs:0.0} s.");
            HoldClientRpc(new NetworkObjectReference(monster.NetworkObject), secs);
            return true;
        }

        [ClientRpc]
        private void HoldClientRpc(NetworkObjectReference monsterRef, float seconds)
        {
            try
            {
                if (!monsterRef.TryGet(out var obj)) return;
                var monster = obj.GetComponent<EnemyAI>();
                var point = monster != null ? AttachPoint(monster) : null;
                if (point == null) return;
                _holdMonster = monster;
                _holdPoint = point;
                _holdEnd = Time.time + seconds;
                _hopper?.CancelForCapture();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.HoldClientRpc", faultEx, this);
            }
        }

        /// <summary>Owner of the drawn monster, each frame while the draw is live: pull it off a player and toward the slime.</summary>
        private void RedirectDrive()
        {
            var m = _drawMonster;
            if (m == null || !_drawRedirect || Time.time >= _drawUntil) return;
            if (m.isEnemyDead || !m.IsOwner) return;
            string name = NameOf(m);
            if (m.agent == null || !m.agent.enabled)
            {
                ReportCannotRedirect(name, "it has no active nav agent");
                return;
            }
            // Did its own AI replace the destination we set last frame?
            bool replaced = _lastSetDestination != default && Vector3.Distance(m.destination, _lastSetDestination) > 2f;
            _redirFrames++;
            if (replaced) _redirReplaced++;
            if (_redirectWatch.Frame(Time.time, replaced)) ReportCannotRedirect(name, "its own AI keeps replacing the destination");
            if (m.targetPlayer != null) m.targetPlayer = null;
            m.movingTowardsTargetPlayer = false;
            if (m is ForestGiantAI giant && giant.chasingPlayer != null) giant.chasingPlayer = null;
            m.SetDestinationToPosition(_drawPos);
            _lastSetDestination = m.destination;
        }

        private static void ReportCannotRedirect(string name, string why)
        {
            if (CannotRedirectLogged.Add(name))
                ModLog.Debug($"Distraction Slime cannot redirect '{name}': {why}. It may still go to the noise.");
        }

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("distraction late");
            try
            {
                OrbitDrive();
                BeamTick();
                SeatDrive();
                try { RedirectDrive(); }
                catch (System.Exception e) { ModLog.WarnEvery($"Redirect problem: {e.Message}"); }
                if (_holdPoint == null) return;
                if (Time.time >= _holdEnd || _holdMonster == null || _holdMonster.isEnemyDead) { _holdPoint = null; return; }
                transform.position = _holdPoint.position;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.LateUpdate", faultEx, this);
            }
        }

        /// <summary>Host only, from Update. Ends the hold when its time is up. Returns true while held.</summary>
        private bool HoldTick()
        {
            if (!_holdHost) return false;
            bool over = Time.time >= _holdEnd || _holdMonster == null || _holdMonster.isEnemyDead;
            if (!over) return true;
            _holdHost = false;
            var monster = _holdMonster;
            _holdMonster = null;
            var from = monster != null ? monster.transform.position : transform.position;
            DropNear(from, null, monster != null ? NameOf(monster) : null);
            return false;
        }

        /// <summary>Host only. Puts the slime on the ground a few metres from a point, away from the crew, with the hurt face.</summary>
        private void DropNear(Vector3 from, Vector3? awayFrom = null, string? who = null)
        {
            var players = PlayerSpots(InFacility);
            Vector3 dir = Vector3.zero;
            foreach (var p in players) dir += new Vector3(from.x - p.x, 0f, from.z - p.z);
            if (awayFrom.HasValue) dir = new Vector3(from.x - awayFrom.Value.x, 0f, from.z - awayFrom.Value.z);
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.y = 0f;
            dir.Normalize();
            var spot = from + dir * DistractRoute.KnockBackMeters;
            if (NavMesh.SamplePosition(spot, out var hit, 4f, NavMesh.AllAreas)) spot = hit.position;
            else if (NavMesh.SamplePosition(from, out hit, 6f, NavMesh.AllAreas)) spot = hit.position;
            _noGrabUntil = Time.time + DistractRoute.GraceSeconds;
            _sync?.SetEmotion(SlimeEmotion.Hurt, SlimeEmotions.HurtSeconds);
            if (DistractDebug) ModLog.Debug($"Distraction Slime is let go by {who ?? "a monster"} at {spot}.");
            PlaceAfterRelease(spot);
        }

        /// <summary>Host only. No attach point on this monster: the slime is knocked a few metres away instead.</summary>
        private void KnockBack(EnemyAI monster)
        {
            if (monster == _dTarget) _lureContact = true;
            if (DistractDebug) ModLog.Debug($"Too-big Distraction Slime is knocked away by {NameOf(monster)}.");
            DropNear(transform.position, monster.transform.position, NameOf(monster));
        }

        /// <summary>True when a monster that this too-big Distraction Slime distracts hit it. Such a hit does no harm.</summary>
        private bool IgnoreDistractHit(PlayerControllerB? playerWhoHit)
        {
            if (!IsTooBig || Kind != SlimeType.Distraction || playerWhoHit != null || _apiHitting) return false;
            var attacker = _pendingAttacker ?? (_explosionHitting ? null : NearestMonster(3f, true));
            if (attacker == null || attacker.enemyType == null) return false;
            return DrawsMonster(attacker);
        }
    }
}
