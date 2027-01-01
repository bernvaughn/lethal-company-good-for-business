using System;
using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Which checks a hop keeps. The default is today's rules. A leg of the ship walk map relaxes some.</summary>
    internal struct HopRules
    {
        public bool KeepInBox;
        public bool KeepFromDoor;
        /// <summary>The biggest floor step the hop may make. 0 keeps the usual limit.</summary>
        public float MaxRise;
        /// <summary>Use the open-ground body check, as outside the ship.</summary>
        public bool Outside;
        public bool Facility;
        /// <summary>The goal is the next point of a path. The progress check is skipped: the path is recomputed after each hop.</summary>
        public bool Leg;
        /// <summary>Refuse a target inside the ship room. A too-big slime roams outside and never enters it.</summary>
        public bool KeepOutOfRoom;
        /// <summary>A too-big slime outside: the landing body also keeps this margin (metres) from buildings. 0 keeps the plain body test.</summary>
        public float BuildingClearance;
        /// <summary>Keep the strict path check: no squeeze through a narrow opening.</summary>
        public bool NoSqueeze;
        /// <summary>A too-big slime never squeezes through the ship's exit door by hopping (the door shot does that).</summary>
        public bool NoExitDoorSqueeze;
        /// <summary>The slime carries a load home. Within the last hops it passes the door keep-out and idle slimes (see RightOfWay).</summary>
        public bool Carrier;
        /// <summary>Inside the casino: the floor height. A landing must be on this floor, inside the casino. Null is off.</summary>
        public float? CasinoFloorY;
        /// <summary>Indoors: the NetworkObjectId of a slime this hop passes through (its disc and reserved spot are skipped). 0 is none.</summary>
        public ulong PassThrough;

        public static HopRules Default(bool outside) => new HopRules { KeepInBox = !outside, KeepFromDoor = !outside, Outside = outside };
    }

    /// <summary>
    /// Makes a slime hop around the ship. One component serves baby and grown slimes.
    /// The host runs the idle and hop loop, picks each target with physics checks and sends it in one ClientRpc.
    /// Every peer then plays the same arc. The arc player only needs an apply hook, so the grown creature story
    /// can drive an EnemyAI transform with it later.
    /// </summary>
    public class SlimeHopper : NetworkBehaviour
    {
        internal static readonly List<SlimeHopper> All = new List<SlimeHopper>();
        private const float MinHop = HopLength.MinHop;
        internal const float PlayerRadius = 0.4f;
        private const float DoorKeepOut = 1.5f;
        private const float FloorTolerance = 0.1f;

        private GrabbableObject? _item;
        private SlimeNetworkSync? _sync;
        private readonly HopSchedule _schedule = new HopSchedule();
        private readonly System.Random _rng = new System.Random();

        private bool _arcRunning;
        private float _arcT;
        private float _takeOffT = 1f;
        private float _arcDuration;
        private float _arcPeak;
        private Vector3 _from;
        private Vector3 _to;
        private bool _hasReserved;
        private bool _squeezing;
        private float _takeOffSeconds = SlimeSquash.TakeOffSeconds;
        private float _landedAt = -10f;

        /// <summary>Raised with the elevator-local point each frame of a hop. The default hook moves the item.</summary>
        public Action<Vector3>? ApplyLocal;

        /// <summary>Extra gate for a host that has no item, such as a grown slime. Must return true for a hop to start.</summary>
        public Func<bool>? ExtraCanHop;

        /// <summary>Raised on every peer when a hop ends.</summary>
        public Action? Landed;

        /// <summary>Set by a grown slime. Its AI decides when and where to hop, so the idle schedule stays off.</summary>
        public bool Driven;

        /// <summary>The host knows whether another hop is due, even during a long pause.</summary>
        public readonly NetworkVariable<bool> OnTrip = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        internal void SetOnTrip(bool onTrip)
        {
            if (IsServer && IsSpawned && OnTrip.Value != onTrip) OnTrip.Value = onTrip;
        }

        /// <summary>Host written. Above 0 while the slime rests in an opening with no free spot: it holds the squeeze pose so a player can pass. The value is the opening width (m).</summary>
        public readonly NetworkVariable<float> OpeningHoldWidth = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Body scale (lateral, height, depth) while the slime holds the pass-size pose. Every peer.</summary>
        internal (float lateral, float height, float depth) OpeningHoldScale
        {
            get
            {
                float w = OpeningHoldWidth.Value;
                if (w <= 0f) return (1f, 1f, 1f);
                return DoorSqueeze.DrawnScale(2f * Radius, w, DoorSqueeze.Margin, GoodForBusinessPlugin.ModConfig.SqueezeMinDrawnWidth.Value, GoodForBusinessPlugin.ModConfig.SqueezeMaxDrawnHeight.Value);
            }
        }

        public bool IsHopping => _arcRunning || _doorMode != DoorMode.None;

        private enum DoorMode { None, Squeeze, Fade, Shot }
        private DoorMode _doorMode;
        private float _doorT;
        private (float lateral, float height, float depth) _doorScale = (1f, 1f, 1f);
        private bool _fadeMoved;
        private P3[] _shotPts = new P3[0];
        private float[] _shotCum = new float[0];
        private int _shotDoorIndex;
        private float _shotPeak, _shotFirstPeak;
        private float _shotStrain = 1f;
        private Vector3 _shotDir;

        /// <summary>True while the slime swells, is shot out of the door and wobbles.</summary>
        internal bool DoorShotting => _doorMode == DoorMode.Shot;

        /// <summary>Flat world direction the shot slime faces. Zero when none.</summary>
        internal Vector3 DoorShotDirection
        {
            get
            {
                var parent = transform.parent;
                if (parent == null || _doorMode != DoorMode.Shot) return Vector3.zero;
                var d = parent.TransformVector(_shotDir);
                d.y = 0f;
                return d;
            }
        }

        /// <summary>Body scale (lateral, height, depth) during the shot: swell, then squash at the door, then wobble.</summary>
        internal (float lateral, float height, float depth) DoorShotScale =>
            _doorMode == DoorMode.Shot && _shotPts.Length > 0
                ? DoorShot.Look(_doorT, _shotCum[_shotCum.Length - 1], _shotCum[_shotDoorIndex], _doorScale, _shotStrain)
                : (1f, 1f, 1f);

        /// <summary>True while the slime squeezes through the ship door.</summary>
        internal bool DoorSqueezing => _doorMode == DoorMode.Squeeze;
        /// <summary>True while the slime fades out and in at the door.</summary>
        internal bool DoorFading => _doorMode == DoorMode.Fade;

        /// <summary>Body scale (lateral, height, depth) during the door squeeze.</summary>
        internal (float lateral, float height, float depth) DoorSqueezeScale =>
            _doorMode == DoorMode.Squeeze ? DoorSqueeze.Blend(_doorScale, DoorSqueeze.Pose(_doorT).weight) : (1f, 1f, 1f);

        /// <summary>Size factor of the door fade. 1 when not fading.</summary>
        internal float DoorFadeFactor => _doorMode == DoorMode.Fade ? DoorSqueeze.Fade(_doorT).factor : 1f;
        public HopPhase Phase => !_arcRunning ? HopPhase.None : _takeOffT < 1f ? (_squeezing ? HopPhase.Squeeze : HopPhase.TakeOff) : HopPhase.Air;
        /// <summary>0..1 within the current phase (take-off or arc).</summary>
        public float PhaseProgress => _takeOffT < 1f ? _takeOffT : Mathf.Clamp01(_arcT);
        public float SecondsSinceLanding => Time.time - _landedAt;

        /// <summary>Flat world direction of the current or last hop. Zero before the first hop.</summary>
        public Vector3 HopDirection
        {
            get
            {
                var parent = transform.parent;
                if (parent == null) return Vector3.zero;
                var d = parent.TransformVector(_to - _from);
                d.y = 0f;
                return d;
            }
        }

        private float Scale => _sync != null && _sync.Grown.Value ? SizeConfig.DrawScale(_sync.Goo != null ? _sync.Goo.SizeStage.Value : 0, _sync.PersonalSize) : SlimeBody.BabyBoost * (_sync != null ? _sync.PersonalSize : 1f);
        private BabySlime? _look;

        /// <summary>The drawn scale of the body: stage, personal size, fill and the door clamp.</summary>
        internal float BodyScale
        {
            get
            {
                if (_look == null) _look = GetComponent<BabySlime>();
                return _look != null ? Mathf.Max(0.1f, _look.BodyScale) : Scale;
            }
        }

        internal float Radius => SlimeBody.Radius(BodyScale);
        internal float ProbeHeight => SlimeBody.ProbeHeight(BodyScale);

        /// <summary>Why the last target search refused, and the collider that blocked the body. Host only.</summary>
        internal HopRefusal LastRefusal { get; private set; }
        internal string LastBlocker { get; private set; } = "";
        /// <summary>The NetworkObjectId of the slime that refused the last hop (OtherSlime), 0 when none.</summary>
        internal ulong LastSlimeBlocker { get; private set; }
        /// <summary>True while this slime is hidden in a shaft crossing. Other slimes' hops ignore it.</summary>
        internal bool InShaft => _ai != null && _ai.InShaftCross;
        private BusinessGooAI? _ai;
        private readonly RefusalTally _tally = new RefusalTally();

        /// <summary>Flat discs of every other slime and its reserved landing spot. The excluded root is left out.</summary>
        internal static List<(float x, float z, float r)> CollectDiscs(Transform? exclude, float? floor = null, Func<SlimeHopper, bool>? skip = null) =>
            CollectDiscs(exclude, floor, skip, null);

        /// <summary>As above, and <paramref name="owners"/> gets the NetworkObjectId of each disc's slime, in step with the list.</summary>
        internal static List<(float x, float z, float r)> CollectDiscs(Transform? exclude, float? floor, Func<SlimeHopper, bool>? skip, List<ulong>? owners)
        {
            var list = new List<(float x, float z, float r)>();
            var elevator = StartOfRound.Instance != null ? StartOfRound.Instance.elevatorTransform : null;
            foreach (var h in All)
            {
                if (h == null || (exclude != null && h.transform == exclude)) continue;
                if (skip != null && skip(h)) continue;
                var pos = h.transform.position;
                float r = h.Radius;
                ulong id = h._ai != null ? h._ai.NetworkObjectId : 0UL;
                if (!floor.HasValue || !FloorJump.OtherFloor(floor.Value, pos.y)) { list.Add((pos.x, pos.z, r)); owners?.Add(id); }
                if (h._hasReserved && elevator != null)
                {
                    var dest = elevator.TransformPoint(h._to);
                    if (!floor.HasValue || !FloorJump.OtherFloor(floor.Value, dest.y)) { list.Add((dest.x, dest.z, r)); owners?.Add(id); }
                }
            }
            return list;
        }

        /// <summary>Counts the disc owner nearest to the refused spot. The slime named most often in a search is the blocker.</summary>
        private readonly Dictionary<ulong, int> _blockerVotes = new Dictionary<ulong, int>();

        private void NoteSlimeBlocker((float x, float z) c, float radius, List<(float x, float z, float r)> discs, List<ulong> owners)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < discs.Count && i < owners.Count; i++)
            {
                float dx = c.x - discs[i].x, dz = c.z - discs[i].z, d = dx * dx + dz * dz, reach = radius + discs[i].r;
                if (d < reach * reach && d < bestD) { bestD = d; best = i; }
            }
            if (best < 0 || owners[best] == 0UL) return;
            _blockerVotes.TryGetValue(owners[best], out int n);
            _blockerVotes[owners[best]] = n + 1;
            int top = 0;
            foreach (var kv in _blockerVotes)
                if (kv.Value > top) { top = kv.Value; LastSlimeBlocker = kv.Key; }
        }

        /// <summary>This slime is idle and not hopping, so it gives way to a slime that carries a load home.</summary>
        private bool YieldsToCarrier()
        {
            var goo = GetComponent<BusinessGooAI>();
            return goo == null || RightOfWay.Yields(goo.BusyNow, goo.CarryingHome, IsHopping);
        }

        private void Awake()
        {
            _item = GetComponent<GrabbableObject>();
            _sync = GetComponent<SlimeNetworkSync>();
            _ai = GetComponent<BusinessGooAI>();
            ApplyLocal = DefaultApply;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() { All.Remove(this); if (_detailLow) { _detailLow = false; DetailLowNow--; } }

        private void DefaultApply(Vector3 local)
        {
            transform.localPosition = local;
            if (_item != null) _item.targetFloorPosition = local;
        }

        private bool IsHeld => _item != null && (_item.isHeld || _item.isHeldByEnemy);

        private static bool ShipIsStill(StartOfRound round) =>
            HopTargets.ShipIsStill(round.inShipPhase, round.shipHasLanded, round.shipIsLeaving);

        private bool CanHop(StartOfRound round)
        {
            if (!IsSpawned || !GoodForBusinessPlugin.ModConfig.SlimesHop.Value || SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync) || BusinessGooAI.SyncIsFloating(_sync)) return false;
            bool still = ShipIsStill(round) || (Driven && round.shipIsLeaving && GoodForBusiness.Patches.ShipRecall.Walking);
            if (!still || IsHeld || IsCaptured) return false;
            if (ExtraCanHop != null && !ExtraCanHop()) return false;
            if (_item != null && (!_item.hasHitGround || _item.fallTime < 1f || !_item.isInShipRoom)) return false;
            return round.elevatorTransform != null && transform.parent == round.elevatorTransform;
        }

        private HopSettings Settings()
        {
            var c = GoodForBusinessPlugin.ModConfig;
            return new HopSettings
            {
                IdleMin = c.IdleMinSeconds.Value,
                IdleMax = c.IdleMaxSeconds.Value,
                HopsMin = c.HopsMin.Value,
                HopsMax = c.HopsMax.Value,
                Enabled = c.SlimesHop.Value,
            };
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("hop arc");
            long costStart = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                if (!IsServer || !IsSpawned || Driven) return;
                var round = StartOfRound.Instance;
                if (round == null) return;
                bool can = CanHop(round);
                if (_arcRunning) return; // arc in flight; LateUpdate lands or cancels it on every peer
                var ev = _schedule.Tick(Time.deltaTime, can, Settings(), _rng);
                if (ev == HopEvent.StartHop)
                {
                    if (TryFindTarget(round, (float)(_rng.NextDouble() * Math.PI * 2.0), null, HopRules.Default(false), out var from, out var to, out float k))
                        StartHop(round, from, to, k);
                    else
                        _schedule.NoTarget();
                }
                SetOnTrip(_schedule.IsHopping);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeHopper.Update", faultEx);
            }
            finally { SlimeLoopCost.Add(costStart); }
        }

        [ClientRpc]
        private void HopClientRpc(Vector3 from, Vector3 to, float duration, float peak)
        {
            try
            {
                _from = from;
                _to = to;
                _arcDuration = Mathf.Max(0.05f, duration);
                _arcPeak = peak;
                _arcT = 0f;
                _takeOffT = 0f;
                _takeOffSeconds = SlimeSquash.TakeOffSeconds;
                _squeezing = false;
                _arcRunning = true;
                _hasReserved = true;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeHopper.HopClientRpc", faultEx);
            }
        }

        /// <summary>
        /// Runs on every peer from a grown slime's own ClientRpc. Plays one fixed arc between two ship-local points.
        /// With squeeze it first crouches deep, as when it passes through the ship door.
        /// </summary>
        internal void PlayScripted(Vector3 fromLocal, Vector3 toLocal, bool squeeze, float peak = 0.9f, float duration = 0f)
        {
            _from = fromLocal;
            _to = toLocal;
            _arcDuration = duration > 0f ? duration : squeeze ? 0.9f : 0.7f;
            _arcPeak = peak;
            _arcT = 0f;
            _takeOffT = 0f;
            _takeOffSeconds = squeeze ? SlimeSquash.SqueezeSeconds : SlimeSquash.TakeOffSeconds;
            _squeezing = squeeze;
            _arcRunning = true;
            _hasReserved = true;
        }

        /// <summary>
        /// Runs on every peer from a grown slime's own ClientRpc. The slime narrows, slides from one ship-local point to the
        /// other and pops back to full size. <paramref name="fullScale"/> is the squeezed (lateral, height, depth) scale.
        /// </summary>
        internal void PlayDoorSqueeze(Vector3 fromLocal, Vector3 toLocal, Vector3 fullScale)
        {
            _arcRunning = false;
            _from = fromLocal;
            _to = toLocal;
            _doorScale = (fullScale.x, fullScale.y, fullScale.z);
            _doorT = 0f;
            _doorMode = DoorMode.Squeeze;
            _hasReserved = true;
        }

        /// <summary>
        /// Runs on every peer. The slime swells in place, then is shot along the ship-local path (the last leg is an arc of height
        /// <paramref name="peak"/>), squashed at the door, and wobbles where it stops.
        /// </summary>
        internal void PlayDoorShot(Vector3[] points, int count, int doorIndex, Vector3 squeezedScale, float peak, float strain, float firstPeak)
        {
            _arcRunning = false;
            _shotFirstPeak = firstPeak;
            _shotPts = new P3[count];
            for (int i = 0; i < count; i++) _shotPts[i] = new P3(points[i].x, points[i].y, points[i].z);
            _shotCum = DoorShot.Cumulative(_shotPts, count);
            _shotDoorIndex = Mathf.Clamp(doorIndex, 0, count - 1);
            _shotPeak = peak;
            _shotStrain = strain;
            _doorScale = (squeezedScale.x, squeezedScale.y, squeezedScale.z);
            _from = points[0];
            _to = points[count - 1];
            _shotDir = count > 1 ? points[1] - points[0] : Vector3.zero;
            _doorT = 0f;
            _doorMode = DoorMode.Shot;
            _hasReserved = true;
        }

        /// <summary>Runs on every peer. The slime shrinks away where it stands, moves to the door and grows back.</summary>
        internal void PlayDoorFade(Vector3 fromLocal, Vector3 toLocal)
        {
            _arcRunning = false;
            _from = fromLocal;
            _to = toLocal;
            _doorT = 0f;
            _fadeMoved = false;
            _doorMode = DoorMode.Fade;
            _hasReserved = true;
        }

        private void SetShotDirection(float along)
        {
            int i = 1;
            while (i < _shotCum.Length - 1 && _shotCum[i] < along) i++;
            var a = _shotPts[i - 1];
            var b = _shotPts[i];
            var d = new Vector3(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
            if (d.sqrMagnitude > 1e-4f) _shotDir = d;
        }

        /// <summary>
        /// Each peer pushes only its own player, sideways and square to the path, while the shot slime flies past. Never damage.
        /// Items are not touched.
        /// </summary>
        private void PushLocalPlayer()
        {
            var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (player == null || player.isPlayerDead || !player.isPlayerControlled) return;
            var dir = DoorShotDirection;
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();
            var rel = player.transform.position - transform.position;
            float ahead = Vector3.Dot(rel, dir);
            var flat = new Vector3(rel.x, 0f, rel.z);
            if (flat.magnitude > Radius + 0.7f || Mathf.Abs(rel.y) > 2.5f || ahead < -Radius || ahead > 3f) return;
            var side = Vector3.Cross(Vector3.up, dir);
            float sign = Vector3.Dot(rel, side) >= 0f ? 1f : -1f;
            var push = player.externalForces + side * sign * 40f * Time.deltaTime;
            player.externalForces = Vector3.ClampMagnitude(push, 10f);
        }

        private void DoorPlayTick()
        {
            _doorT += Time.deltaTime;
            if (_doorMode == DoorMode.Shot)
            {
                float length = _shotCum[_shotCum.Length - 1];
                var frame = DoorShot.Pose(_doorT, length);
                var p = DoorShot.Position(_shotPts, _shotCum, _shotPts.Length, frame.Along, _shotPeak, _shotFirstPeak);
                ApplyLocal?.Invoke(new Vector3(p.X, p.Y, p.Z));
                if (frame.Phase == ShotPhase.Fly)
                {
                    SetShotDirection(frame.Along);
                    PushLocalPlayer();
                }
                if (frame.Phase != ShotPhase.Done) return;
                ApplyLocal?.Invoke(_to);
            }
            else if (_doorMode == DoorMode.Squeeze)
            {
                float progress = DoorSqueeze.Pose(_doorT).progress;
                ApplyLocal?.Invoke(Vector3.Lerp(_from, _to, progress));
                if (_doorT < DoorSqueeze.TotalSeconds) return;
            }
            else
            {
                var fade = DoorSqueeze.Fade(_doorT);
                if (fade.atDoor && !_fadeMoved) { _fadeMoved = true; ApplyLocal?.Invoke(_to); }
                if (_doorT < DoorSqueeze.FadeTotalSeconds) return;
                ApplyLocal?.Invoke(_to);
            }
            _doorMode = DoorMode.None;
            _hasReserved = false;
            _landedAt = Time.time;
            if (_item != null)
            {
                _item.targetFloorPosition = _to;
                _item.startFallingPosition = _to;
            }
            if (IsServer) _schedule.Landed();
            Landed?.Invoke();
        }

        /// <summary>
        /// Host only. A driven slime starts one hop toward a world point. "outside" allows terrain steps and
        /// skips the ship box. Returns false when no clear spot was found.
        /// </summary>
        internal bool TryHopToward(Vector3 worldGoal, bool outside) => TryHopToward(worldGoal, HopRules.Default(outside));

        internal bool TryHopToward(Vector3 worldGoal, HopRules rules)
        {
            var round = StartOfRound.Instance;
            LastRefusal = HopRefusal.None;
            LastBlocker = "";
            _blockerVotes.Clear();
            LastSlimeBlocker = 0UL;
            if (!IsServer || !IsSpawned || _arcRunning || round == null || !CanHop(round)) return false;
            var d = worldGoal - transform.position;
            float heading = Mathf.Atan2(d.x, d.z);
            if (!TryFindTarget(round, heading, worldGoal, rules, out var from, out var to, out float k)) return false;
            StartHop(round, from, to, k);
            return true;
        }

        /// <summary>Counted work of parade follower steps: floor probes and slime or player disc tests. Read by the frame line and the tests.</summary>
        internal static int StepProbes, StepDiscTests;

        /// <summary>
        /// Host only. A parade follower hops to a point on the leader's trail. It runs no target search and no route plan:
        /// two floor probes (under the slime and under the target) and one disc test against other slimes and players.
        /// The leader's own hop test cleared this ground for a body at least as large. False when it does not fit now; the caller waits.
        /// </summary>
        internal bool StepTo(Vector3 worldTo)
        {
            var round = StartOfRound.Instance;
            if (!IsServer || !IsSpawned || _arcRunning || round == null || !CanHop(round)) return false;
            var elevator = round.elevatorTransform;
            if (elevator == null) return false;
            var from = transform.position;
            float scale = Scale, radius = Radius;
            StepProbes++;
            if (!FloorY(from + Vector3.up * HopFloor.StartLift, from.y, HopFloor.StartSpan, out float startFloor, out _)) return false;
            float lift = from.y - startFloor;
            float step = HopLanding.OutsideStepLimit(scale);
            var top = new Vector3(worldTo.x, HopLanding.ProbeTop(startFloor, startFloor, step), worldTo.z);
            StepProbes++;
            if (!FloorY(top, startFloor, HopLanding.ProbeSpan(startFloor, startFloor, step), out float toFloor, out bool onShip)) return false;
            if (onShip || Mathf.Abs(toFloor - startFloor) > step) return false;
            StepDiscTests++;
            var c = (worldTo.x, worldTo.z);
            if (!HopTargets.IsClear(c, radius, CollectDiscs(transform))) return false;
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                {
                    if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                    float px = pl.transform.position.x - c.Item1, pz = pl.transform.position.z - c.Item2, pr = radius + PlayerRadius;
                    if (px * px + pz * pz < pr * pr) return false;
                }
            float flat = Mathf.Sqrt((worldTo.x - from.x) * (worldTo.x - from.x) + (worldTo.z - from.z) * (worldTo.z - from.z));
            float k = HopLength.Factor(flat, scale, GoodForBusinessPlugin.ModConfig.HopLengthMultiplier.Value);
            _foundSqueeze = false;
            var toLocal = elevator.InverseTransformPoint(new Vector3(worldTo.x, toFloor + lift, worldTo.z));
            StartHop(round, transform.localPosition, toLocal, k);
            return true;
        }

        /// <summary>The longest hop of this slime in metres. The host clamps a follower step to it.</summary>
        internal float MaxHopMeters => HopLength.Range(Scale, GoodForBusinessPlugin.ModConfig.HopLengthMultiplier.Value).max;

        // ---- Detail level (every peer) ----

        /// <summary>0 draws the hop flat (no arc, squash or face work), 1 is full detail. Blends in 0.1 s. Local to this peer, never networked.</summary>
        internal float DetailWeight { get; private set; } = 1f;
        private bool _detailLow;
        private float _detailPrevAt = -1f;

        /// <summary>Counted work of the client detail: checks run and low-detail slimes. Read by the frame line.</summary>
        internal static int DetailChecks, DetailLowNow;

        private void DetailTick(float now, float dt)
        {
            SlimeDetail.Refresh();
            float prev = _detailPrevAt < 0f ? now - dt : _detailPrevAt;
            _detailPrevAt = now;
            bool keepFull = IsHeld || IsCaptured || (_sync != null && _sync.Napping.Value) || SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync)
                || BusinessGooAI.SyncIsFloating(_sync) || _doorMode != DoorMode.None;
            if (SlimeDetail.Jumped || DetailRules.Due(_sync != null ? _sync.NetworkObjectId : (ulong)GetInstanceID(), prev, now))
            {
                DetailChecks++;
                var round = StartOfRound.Instance;
                bool aboard = round != null && round.elevatorTransform != null && transform.parent == round.elevatorTransform;
                bool was = _detailLow;
                _detailLow = SlimeDetail.Known && DetailRules.WantLow(_detailLow, SlimeDetail.DistanceTo(transform.position), aboard, SlimeDetail.ViewAboard);
                if (was != _detailLow) DetailLowNow += _detailLow ? 1 : -1;
            }
            float target = _detailLow && !keepFull ? 0f : 1f;
            if (DetailWeight != target) DetailWeight = DetailRules.Weight(DetailWeight, target == 0f, dt);
        }

        private bool _foundSqueeze;
        private float _foundOpening;
        private Vector3 _foundBlockPoint;
        private Vector3 _blockPoint;
        private bool _squeezePass;

        /// <summary>The opening and body width (m) of the last hop that squeezed. Host only.</summary>
        internal (float opening, float body) LastSqueeze { get; private set; }
        /// <summary>The narrowest opening (m) that blocked even a squeezed body in the last search. 0 when none.</summary>
        internal float LastNarrowOpening { get; private set; }
        private float _narrowest;

        /// <summary>True when the last hop started was a squeeze. Host only. For the doorway crossing log.</summary>
        internal bool LastHopSqueezed { get; private set; }

        private void StartHop(StartOfRound round, Vector3 from, Vector3 to, float k)
        {
            LastHopSqueezed = _foundSqueeze;
            GetComponent<BusinessGooAI>()?.DropRiders(ParadeRules.HopReasonFor(GetComponent<BusinessGooAI>()?.HopCause ?? "?"));
            if (_foundSqueeze)
            {
                float body = 2f * Radius;
                LastSqueeze = (_foundOpening, body);
                OpeningClaims.Shared.TryClaim(GetInstanceID(), _foundBlockPoint.x, _foundBlockPoint.z, Time.time, DoorSqueeze.TotalSeconds + 0.2f);
                var sc = DoorSqueeze.DrawnScale(body, _foundOpening, DoorSqueeze.Margin, GoodForBusinessPlugin.ModConfig.SqueezeMinDrawnWidth.Value, GoodForBusinessPlugin.ModConfig.SqueezeMaxDrawnHeight.Value);
                if (ModLog.DebugOn)
                    ModLog.Debug($"Slime squeezes through ({(_sync != null ? _sync.SlimeKind.ToString() : "slime")}): opening {_foundOpening:0.00} m, body {body:0.00} m.");
                SqueezeHopClientRpc(from, to, new Vector3(sc.lateral, sc.height, sc.depth));
                return;
            }
            var arc = ArcFor(round, from, to, k);
            HopClientRpc(from, to, arc.duration, arc.peak);
        }

        /// <summary>Every peer plays the same squeeze as the ship's exit door: narrow, slide, pop back.</summary>
        [ClientRpc]
        private void SqueezeHopClientRpc(Vector3 fromLocal, Vector3 toLocal, Vector3 squeezedScale)
        {
            try
            {
                PlayDoorSqueeze(fromLocal, toLocal, squeezedScale);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeHopper.SqueezeHopClientRpc", faultEx);
            }
        }

        private SlimeNetworkSync? _captureSync;

        private bool IsCaptured
        {
            get
            {
                if (_captureSync == null) _captureSync = GetComponent<SlimeNetworkSync>();
                return _captureSync != null && _captureSync.IsCaptured;
            }
        }

        /// <summary>Host only. Stops a hop in flight when the API captures the slime.</summary>
        internal void CancelForCapture() => Cancel();

        private void Cancel()
        {
            _arcRunning = false;
            _doorMode = DoorMode.None;
            _hasReserved = false;
            _squeezing = false;
            _takeOffT = 1f;
            if (IsServer) _schedule.Reset();
        }

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("hop late");
            long costStart = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                DetailTick(Time.time, Time.deltaTime);
                if (!_arcRunning && _doorMode == DoorMode.None) return;
                if (IsHeld || IsCaptured || transform.parent == null || SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync) || BusinessGooAI.SyncIsFloating(_sync))
                {
                    Cancel();
                    return;
                }
                if (_doorMode != DoorMode.None)
                {
                    DoorPlayTick();
                    return;
                }
                if (_takeOffT < 1f)
                {
                    // Local crouch before the arc. Every peer runs it, so it needs no network traffic.
                    _takeOffT += Time.deltaTime / _takeOffSeconds;
                    return;
                }
                _arcT += Time.deltaTime / _arcDuration;
                float t = Mathf.Clamp01(_arcT);
                // A far slime draws a flat slide: the same start, end and duration, so the landing never moves, only the height is scaled.
                var p = Vector3.Lerp(_from, _to, t) + (DetailWeight > 0f ? Vector3.up * (HopArc.Height(t, _arcPeak) * DetailWeight) : Vector3.zero);
                ApplyLocal?.Invoke(p);
                if (t < 1f) return;
                _arcRunning = false;
                _squeezing = false;
                _hasReserved = false;
                _landedAt = Time.time;
                if (_item != null)
                {
                    _item.targetFloorPosition = _to;
                    _item.startFallingPosition = _to;
                }
                if (IsServer) _schedule.Landed();
                Landed?.Invoke();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeHopper.LateUpdate", faultEx);
            }
            finally { SlimeLoopCost.Add(costStart); }
        }

        // ---- Host only: target choice ----

        /// <summary>
        /// The arc of a hop with length factor k. Aboard the ship the peak keeps the body under the ceiling,
        /// but never drops below the plain arc.
        /// </summary>
        private (float duration, float peak) ArcFor(StartOfRound round, Vector3 fromLocal, Vector3 toLocal, float k)
        {
            float scale = Scale;
            var arc = HopLength.Arc(scale, k);
            float peak = arc.peak, plain = HopLength.Peak * scale;
            var elevator = round.elevatorTransform;
            if (elevator != null && peak > plain && transform.parent == elevator)
            {
                var mid = elevator.TransformPoint((fromLocal + toLocal) * 0.5f) + Vector3.up * 0.1f;
                float reach = ProbeHeight + peak + 0.5f;
                foreach (var h in Physics.RaycastAll(mid, Vector3.up, reach, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                {
                    if (IsMine(h.collider)) continue;
                    peak = Mathf.Max(plain, Mathf.Min(peak, h.distance - ProbeHeight - 0.2f));
                }
            }
            return (arc.duration, peak);
        }

        private bool TryFindTarget(StartOfRound round, float heading, Vector3? goal, HopRules rules, out Vector3 fromLocal, out Vector3 toLocal, out float k)
        {
            toLocal = default;
            k = 1f;
            var elevator = round.elevatorTransform;
            fromLocal = transform.localPosition;
            if (elevator == null) return false;
            var worldFrom = transform.position;
            float scale = Scale, radius = Radius, probe = ProbeHeight;
            _tally.Reset();
            _blockers.Clear();
            LastBlocker = "";
            _blockerVotes.Clear();
            LastSlimeBlocker = 0UL;
            _foundSqueeze = false;
            _narrowest = 0f;
            _squeezePass = false;
            bool found = SearchTarget(round, heading, goal, rules, scale, radius, probe, worldFrom, ref fromLocal, ref toLocal, out k);
            float factor = Squeeze.ClampFactor(GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value);
            if (!found && !DriveDeadline.Expired && !rules.NoSqueeze && factor < 1f)
            {
                // Second pass: a hop through a narrow opening is allowed when the far side has room for the whole body.
                _tally.Reset();
                _blockers.Clear();
                _squeezePass = true;
                found = SearchTarget(round, heading, goal, rules, scale, radius, probe, worldFrom, ref fromLocal, ref toLocal, out k);
                _squeezePass = false;
            }
            LastNarrowOpening = _narrowest;
            if (!found && DriveDeadline.Expired) return false;
            LastRefusal = found ? HopRefusal.None : _tally.Top;
            // The blocker belongs to the refusal that is named, not to whichever candidate failed first.
            LastBlocker = !found && _blockers.TryGetValue(LastRefusal, out var named) ? named : "";
            return found;
        }

        private bool SearchTarget(StartOfRound round, float heading, Vector3? goal, HopRules rules, float scale, float radius, float probe,
            Vector3 worldFrom, ref Vector3 fromLocal, ref Vector3 toLocal, out float k)
        {
            k = 1f;
            var elevator = round.elevatorTransform;
            if (elevator is null || !elevator) return false; // no ship, so no ship-local hop target
            bool outside = rules.Outside || rules.Facility;
            float floorY;
            if (rules.Facility)
            {
                var start = FacilitySurfaces(worldFrom + Vector3.up * HopFloor.StartLift, HopFloor.StartSpan, worldFrom.y, FacilityFloor.SearchRadius);
                if (start.Count == 0) { _tally.Add(HopRefusal.NoFloor); return false; }
                floorY = start[0].y;
            }
            else if (!FloorY(worldFrom + Vector3.up * HopFloor.StartLift, worldFrom.y, HopFloor.StartSpan, out floorY, out _)) { _tally.Add(HopRefusal.NoFloor); return false; }
            float lift = worldFrom.y - floorY;

            var bounds = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : new Bounds(worldFrom, Vector3.one * 100f);
            bool hasDoor = ShipExit.TryThresholdWorld(round, out var doorPos);

            // A carrier in its last hops has the right of way: idle slimes in its path are not obstacles (they are asked to move aside).
            bool carrierNear = rules.Carrier && hasDoor && RightOfWay.InLastHops(Mathf.Sqrt((doorPos.x - worldFrom.x) * (doorPos.x - worldFrom.x) + (doorPos.z - worldFrom.z) * (doorPos.z - worldFrom.z)));
            // In the facility only slimes on this level count. A slime hidden in the shaft, or a slime this hop passes through, is no obstacle.
            ulong passId = rules.PassThrough;
            Func<SlimeHopper, bool>? slimeSkip = carrierNear ? (Func<SlimeHopper, bool>)(h => h.YieldsToCarrier()) : null;
            if (rules.Facility) slimeSkip = h => h.InShaft || (passId != 0UL && h._ai != null && h._ai.NetworkObjectId == passId);
            var discOwners = new List<ulong>();
            var slimeDiscs = CollectDiscs(transform, rules.Facility ? worldFrom.y : (float?)null, slimeSkip, discOwners);
            LastSlimeBlocker = 0UL;
            var playerDiscs = new List<(float x, float z, float r)>();
            if (round.allPlayerScripts != null)
                foreach (var pl in round.allPlayerScripts)
                {
                    if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                    playerDiscs.Add((pl.transform.position.x, pl.transform.position.z, PlayerRadius));
                }

            float tolerance = Mathf.Max(rules.MaxRise, outside ? HopLanding.OutsideStepLimit(scale) : FloorTolerance);
            bool mapGate = ShipWalkMap.Ready; // the elevator is not null here
            float goalDist = goal.HasValue ? Mathf.Sqrt((goal.Value.x - worldFrom.x) * (goal.Value.x - worldFrom.x) + (goal.Value.z - worldFrom.z) * (goal.Value.z - worldFrom.z)) : 0f;
            float multiplier = GoodForBusinessPlugin.ModConfig.HopLengthMultiplier.Value;
            // Hops of every size are longer by the multiplier. With a goal, a hop never reaches past it, so it does not bounce around the goal.
            var range = HopLength.CandidateRange(HopLength.Range(scale, multiplier).min, HopLength.Range(scale, multiplier).max, goal.HasValue ? goalDist : (float?)null);
            int mask = ShipClearance.BodyMask(StartOfRound.Instance);
            Vector3 resFrom = fromLocal, resTo = toLocal;
            bool resSqueeze = false;
            float resOpening = 0f;
            var resBlock = Vector3.zero;
            float factor = Squeeze.ClampFactor(GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value);
            bool squeezed = false;
            float openHalf = 0f;
            // Candidates run at full length first. A hop with no room is shortened (tiers in HopLength) before it is refused.
            bool Try((float x, float z) c)
            {
                if (DriveDeadline.Expired) return false;
                squeezed = false;
                if (goal.HasValue && !rules.Leg) // a map leg may turn or climb away from its point, so progress is the path's job
                {
                    float gx = goal.Value.x - c.x, gz = goal.Value.z - c.z;
                    if (!HopTargets.MakesProgress(goalDist, Mathf.Sqrt(gx * gx + gz * gz), MinHop * scale)) { _tally.Add(HopRefusal.NotCloser); return false; } // every hop must get closer
                }
                if (rules.KeepInBox && !HopTargets.InBox(c, (bounds.min.x, bounds.min.z), (bounds.max.x, bounds.max.z), radius)) { _tally.Add(HopRefusal.OutsideShipBox); return false; }
                if (rules.KeepFromDoor && !carrierNear && hasDoor && DoorKeepOutRule.Refuses(DoorKeepOutRule.Active(round.inShipPhase, round.shipIsLeaving), (worldFrom.x, worldFrom.z), c, (doorPos.x, doorPos.z), DoorKeepOut * Mathf.Max(1f, scale * 0.5f))) { _tally.Add(HopRefusal.DoorKeepOut); return false; }
                if (ShipDoorGate.Blocks(round, worldFrom, new Vector3(c.x, worldFrom.y, c.z), _squeezePass ? DoorCross.Squeeze : DoorCross.Hop, false)) { _tally.Add(HopRefusal.DoorShut); return false; }
                if (rules.KeepOutOfRoom && !bounds.Contains(worldFrom) && bounds.Contains(new Vector3(c.x, bounds.center.y, c.z))) { _tally.Add(HopRefusal.OutsideShipBox); return false; }
                if (!HopTargets.IsClearOrSeparating((worldFrom.x, worldFrom.z), c, radius, slimeDiscs)) { _tally.Add(HopRefusal.OtherSlime); NoteSlimeBlocker(c, radius, slimeDiscs, discOwners); return false; } // a slime in a pile may hop away
                if (!HopTargets.IsClear(c, radius, playerDiscs)) { _tally.Add(HopRefusal.Player); return false; }
                // The floor this candidate should have: the start floor. A map leg limits the step to one map edge (see MaxRise),
                // so a stair is walked one step at a time and the far next point does not bend the expected height.
                float expected = floorY;
                // A map leg's step limit grows with the hop length: a long hop crosses several stair steps in one hop.
                float flatHop = Mathf.Sqrt((c.x - worldFrom.x) * (c.x - worldFrom.x) + (c.z - worldFrom.z) * (c.z - worldFrom.z));
                float stepLimit = rules.Leg && rules.MaxRise > 0f ? Mathf.Max(tolerance, HopLanding.LegStepLimit(flatHop)) : tolerance;
                var top = new Vector3(c.x, HopLanding.ProbeTop(floorY, expected, stepLimit), c.z);
                float span = HopLanding.ProbeSpan(floorY, expected, stepLimit);
                using var roomTimer = FrameWatch.Time("hop room test");
                var surfaces = rules.Facility ? FacilitySurfaces(top, span, expected, stepLimit) : FloorSurfaces(top, span);
                var cc = c;
                _casinoHop = rules.CasinoFloorY.HasValue;
                var landing = HopLanding.Decide(floorY, expected,
                    new LandingRules { StepLimit = stepLimit, MapGate = mapGate, MapGateInside = rules.Leg, SkipSweepOnMapStep = rules.Leg },
                    surfaces,
                    y => ShipWalkMap.FloorAt(new Vector3(cc.x, y, cc.z), y, 0.3f, out _),
                    y =>
                    {
                        if (DriveDeadline.Expired) return true;
                        using var sweep = FrameWatch.Time("hop path sweep");
                        var lo = worldFrom + Vector3.up * 0.3f * scale;
                        var hi = new Vector3(cc.x, y + 0.3f * scale, cc.z);
                        if (rules.MaxRise > 0f) lo.y = hi.y = Mathf.Max(lo.y, hi.y); // level sweep, so a stair riser does not block it
                        if (!BlockedPath(lo, hi, radius, scale, mask, 1f)) return false;
                        if (!_squeezePass) return true;
                        var blockAt = _blockPoint;
                        if (BlockedPath(lo, hi, radius, scale, mask, factor))
                        {
                            // Even a squeezed body does not fit. Find how wide the opening is, for the log.
                            float lw = 0f, hw = factor;
                            for (int i = 0; i < 3; i++)
                            {
                                if (DriveDeadline.Expired) return true;
                                float mw = (lw + hw) * 0.5f;
                                if (BlockedPath(lo, hi, radius, scale, mask, Mathf.Max(0.05f, mw))) hw = mw; else lw = mw;
                            }
                            float w = Squeeze.OpeningWidth(Squeeze.BoxShare * radius * lw);
                            if (_narrowest <= 0f || w > _narrowest) _narrowest = w;
                            return true;
                        }
                        float loF = factor, hiF = 1f;
                        for (int i = 0; i < 4; i++)
                        {
                            if (DriveDeadline.Expired) return true;
                            float mid = (loF + hiF) * 0.5f;
                            if (BlockedPath(lo, hi, radius, scale, mask, mid)) hiF = mid; else loF = mid;
                        }
                        openHalf = Squeeze.BoxShare * radius * loF;
                        squeezed = true;
                        _blockPoint = blockAt;
                        return false;
                    },
                    (y, factor) =>
                    {
                        if (DriveDeadline.Expired) return true;
                        using var overlap = FrameWatch.Time("hop overlap");
                        Collider? blocker;
                        if (outside)
                        {
                            var center = new Vector3(cc.x, y + HopLanding.OutsideBodyLift(radius), cc.z);
                            if (!SphereHitsOther(center, radius, mask, out blocker, float.NegativeInfinity))
                            {
                                if (rules.BuildingClearance <= 0f) return false;
                                if (!BuildingProbe.Blocked(new Vector3(cc.x, y, cc.z), BuildingClearance.TestRadius(radius, rules.BuildingClearance), transform, out blocker)) return false;
                            }
                        }
                        else if (ShipClearance.IsBodyClear(new Vector3(cc.x, y, cc.z), y, radius * factor, probe, transform, out blocker)) return false;
                        if (blocker != null) _blockers[HopRefusal.BodyBlocked] = $"{blocker.name} (layer {LayerMask.LayerToName(blocker.gameObject.layer)})";
                        return true;
                    },
                    out float cFloor, rules.Leg && ShipExit.Side(round, new Vector3(c.x, floorY, c.z)) > 0f);
                if (DriveDeadline.Expired) return false;
                if (landing != Landing.Ok)
                {
                    Refuse(ToRefusal(landing), c, expected, cFloor, rules);
                    return false;
                }
                if (rules.CasinoFloorY.HasValue
                    && !CasinoFloor.Accept(rules.CasinoFloorY.Value, cFloor, CasinoWatch.Inside(new Vector3(c.x, cFloor, c.z))))
                {
                    _tally.Add(HopRefusal.OffCasinoFloor);
                    return false;
                }
                resSqueeze = false;
                if (mapGate && !outside)
                {
                    // The far side must hold the whole body, clear of every doorway and narrow opening. The exit door keeps its own rule.
                    var landAt = new Vector3(c.x, cFloor, c.z);
                    bool farFree = !(ShipWalkMap.OverlapsOpening(landAt, radius) && !(rules.Leg && ShipClearance.DoorZone(landAt, radius)));
                    if (Squeeze.Decide(true, !squeezed, squeezed, false, false, false, farFree) == SqueezeVerdict.FarSideBlocked) { _tally.Add(HopRefusal.InOpening); return false; }
                }
                if (squeezed)
                {
                    var a = (worldFrom.x, worldFrom.z);
                    var bb = (c.x, c.z);
                    if (!Squeeze.SegmentClear(a, bb, 0.2f, slimeDiscs)) { _tally.Add(HopRefusal.OtherSlime); return false; }
                    if (!Squeeze.SegmentClear(a, bb, 0.2f, playerDiscs)) { _tally.Add(HopRefusal.Player); return false; }
                    if (OpeningClaims.Shared.IsBusy(GetInstanceID(), _blockPoint.x, _blockPoint.z, Time.time)) { _tally.Add(HopRefusal.OpeningBusy); return false; }
                    if (rules.NoExitDoorSqueeze && hasDoor && CrossesExitDoor(round, a, bb)) { _tally.Add(HopRefusal.ExitDoor); return false; }
                    resSqueeze = true;
                    resOpening = Squeeze.OpeningWidth(openHalf);
                    resBlock = _blockPoint;
                }
                resTo = elevator.InverseTransformPoint(new Vector3(c.x, cFloor + lift, c.z));
                resFrom = transform.localPosition;
                return true;
            }
            (float x, float z) spot = default;
            if (!HopLength.Pick((worldFrom.x, worldFrom.z), heading, range, multiplier, _rng, Try, out spot, out _)) return false;
            k = HopLength.Factor(Mathf.Sqrt((spot.x - worldFrom.x) * (spot.x - worldFrom.x) + (spot.z - worldFrom.z) * (spot.z - worldFrom.z)), scale, multiplier);
            fromLocal = resFrom;
            toLocal = resTo;
            _foundSqueeze = resSqueeze;
            _foundOpening = resOpening;
            _foundBlockPoint = resBlock;
            return true;
        }

        /// <summary>True when the flat path crosses the ship's exit door plane.</summary>
        private bool CrossesExitDoor(StartOfRound round, (float x, float z) a, (float x, float z) b)
        {
            var ship = round.elevatorTransform;
            var exitNow = ShipExit.Get(round);
            if (exitNow == null || ship == null) return false;
            var way = exitNow.Doorway;
            var centre = ship.TransformPoint(new Vector3(way.Centre.X, way.Centre.Y, way.Centre.Z));
            var normal = ship.TransformDirection(new Vector3(way.NormalX, 0f, way.NormalZ));
            var side = new Vector3(-normal.z, 0f, normal.x).normalized * way.HalfWidth;
            return Squeeze.CrossesLine(a, b, (centre.x - side.x, centre.z - side.z), (centre.x + side.x, centre.z + side.z), 0.3f);
        }

        private static HopRefusal ToRefusal(Landing l)
        {
            switch (l)
            {
                case Landing.NoFloor: return HopRefusal.NoFloor;
                case Landing.FloorStep: return HopRefusal.FloorStep;
                case Landing.OffMap: return HopRefusal.OffMap;
                case Landing.PathBlocked: return HopRefusal.PathBlocked;
                default: return HopRefusal.BodyBlocked;
            }
        }

        /// <summary>Every surface a ray down from the point crosses within span, except this slime's own colliders.</summary>
        private List<(float y, bool ship)> FloorSurfaces(Vector3 from, float span) =>
            HopFloorProbe.Surfaces(StartOfRound.Instance, from, span, transform, Scale);

        private readonly Dictionary<HopRefusal, string> _blockers = new Dictionary<HopRefusal, string>();
        private int _candidateLogs;
        private bool _casinoHop;

        /// <summary>Counts a refusal. With DebugLogging on, the first few refusals of a map leg are logged with the numbers that decided them.</summary>
        private void Refuse(HopRefusal why, (float x, float z) c, float expected, float floor, HopRules rules)
        {
            _tally.Add(why);
            if (!rules.Leg || _candidateLogs >= 12 || !ModLog.DebugOn) return;
            _candidateLogs++;
            var p = transform.position;
            _blockers.TryGetValue(why, out var by);
            ModLog.Debug($"Hop candidate refused ({why}): from ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) to ({c.x:0.00}, {c.z:0.00}), expected floor {expected:0.00}, floor found {floor:0.00}, step limit {Mathf.Max(rules.MaxRise, FloorTolerance):0.00}{(by != null ? ", blocker " + by : "")}.");
        }

        private bool IsMine(Collider col) => col.transform.IsChildOf(transform);

        private List<(float y, bool ship)> FacilitySurfaces(Vector3 from, float span, float expected, float tolerance)
        {
            var surfaces = new List<(float y, bool ship)>();
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, span, FloorMask.Facility, QueryTriggerInteraction.Ignore))
            {
                if (IsMine(hit.collider) || hit.normal.y < 0.6f || hit.collider.attachedRigidbody != null) continue;
                surfaces.Add((hit.point.y, false));
            }
            float? floor = FacilityFloor.Pick(surfaces, expected, tolerance);
            var point = new Vector3(from.x, expected, from.z);
            if (!floor.HasValue && UnityEngine.AI.NavMesh.SamplePosition(point, out var nav, FacilityFloor.SearchRadius, UnityEngine.AI.NavMesh.AllAreas))
            {
                var delta = nav.position - point;
                delta.y = 0f;
                floor = FacilityFloor.Pick(surfaces, expected, tolerance, nav.position.y, delta.magnitude);
            }
            surfaces.Clear();
            if (floor.HasValue) surfaces.Add((floor.Value, false));
            return surfaces;
        }

        /// <summary>
        /// The floor under a point: the hit nearest expectedY on a ray of the given length. A rail or a ceiling in the way
        /// does not win just by being first. onShip is true when the hit is part of the ship.
        /// </summary>
        private bool FloorY(Vector3 from, float expectedY, float span, out float y, out bool onShip)
        {
            y = 0f;
            onShip = false;
            var round = StartOfRound.Instance;
            var hits = Physics.RaycastAll(from, Vector3.down, span, FloorMask.Of(round), QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (IsMine(h.collider)) continue;
                float d = Mathf.Abs(h.point.y - expectedY);
                if (d >= best) continue;
                best = d;
                y = h.point.y;
                onShip = round.elevatorTransform != null && h.collider.transform.IsChildOf(round.elevatorTransform);
            }
            if (best >= float.MaxValue) return false;
            y = WaterSurface.SupportY(from, y, Scale);
            return true;
        }

        /// <summary>A box as wide as the body swept from start to end. Unity ignores what the box starts inside.</summary>
        private bool BlockedPath(Vector3 a, Vector3 b, float radius, float scale, int mask, float halfFactor = 1f)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return false;
            var half = new Vector3(radius * 0.9f * halfFactor, 0.08f * scale, 0.01f);
            foreach (var h in Physics.BoxCastAll(a, half, d / len, Quaternion.LookRotation(d / len), len, mask, QueryTriggerInteraction.Ignore))
            {
                if (IsMine(h.collider)) continue;
                var bounds = h.collider.bounds;
                if (_casinoHop && CasinoLevel.FlatFloorPiece(bounds.size.y, bounds.max.y, transform.position.y)) continue;
                if (_casinoHop && CasinoLevel.HopClearsRail(h.collider.name, h.collider.bounds.max.y, Mathf.Min(a.y, b.y))) continue; // a low casino railing: the hop clears it
                _blockPoint = h.distance > 0f ? h.point : (a + b) * 0.5f;
                if (!_blockers.ContainsKey(HopRefusal.PathBlocked)) _blockers[HopRefusal.PathBlocked] = $"{h.collider.name} (layer {LayerMask.LayerToName(h.collider.gameObject.layer)}, y {bounds.min.y:0.00}..{bounds.max.y:0.00})";
                return true;
            }
            return false;
        }

        private bool SphereHitsOther(Vector3 center, float radius, int mask, out Collider? blocker, float ignoreBelowTop = float.NegativeInfinity)
        {
            foreach (var col in Physics.OverlapSphere(center, radius, mask, QueryTriggerInteraction.Ignore))
                if (!IsMine(col) && col.bounds.max.y > ignoreBelowTop) { blocker = col; return true; }
            blocker = null;
            return false;
        }
    }
}
