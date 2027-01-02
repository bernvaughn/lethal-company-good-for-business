using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Collections;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Network state of one baby slime. The host writes it. Every peer, including late joiners,
    /// reads it on spawn. Clients ask the host to feed through one ServerRpc. The host answers with one ClientRpc.
    /// </summary>
    public class SlimeNetworkSync : NetworkBehaviour
    {
        public readonly NetworkVariable<int> Kind = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Total scrap value fed. Only the host writes it.</summary>
        public readonly NetworkVariable<int> Fed = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The host's growth cost. Every screen shows the host's number.</summary>
        public readonly NetworkVariable<int> Cost = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Cooking Slime: how many ingredients it holds, how many it wants next, and whether it is cooking. For the scan text.</summary>
        public readonly NetworkVariable<int> CookHeld = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> CookTarget = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<bool> CookBusy = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Cooking Slime: true for a few seconds after it gave ingredients back with no recipe. For the scan text.</summary>
        public readonly NetworkVariable<bool> CookNoRecipe = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Sticky. Once true it stays true, even if the cost rises later.</summary>
        public readonly NetworkVariable<bool> Grown = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The face to show, as a SlimeEmotion value. Only the host writes it.</summary>
        public readonly NetworkVariable<int> Emotion = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Personal size factor, rolled once by the host at hatch. Read it through PersonalSize.</summary>
        /// <summary>True while the slime dances because the player it faces emotes. Only the host writes it.</summary>
        public readonly NetworkVariable<bool> EmoteDancing = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>True while the slime naps (eyes closed, slow breathing, a soft snore). Only the host writes it, on change. Not saved: a loaded slime starts awake.</summary>
        public readonly NetworkVariable<bool> Napping = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The look of the last wake-up (a <see cref="GoodForBusiness.Logic.WakeShow"/> as int). The host writes it just before Napping goes false. Look only.</summary>
        public readonly NetworkVariable<int> WakeShow = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>True while a Distraction Slime dances to draw a monster. Only the host writes it. Visual only.</summary>
        /// <summary>Server writes it. True while a Distraction Slime has a monster drawn. The beacon dome flashes while it is set. Visual only.</summary>
        public readonly NetworkVariable<bool> Distracting = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<bool> DistractDancing = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The monster a Distraction Slime holds (its NetworkObjectId), for the mini beam. 0 means none. Only the host writes it.</summary>
        public readonly NetworkVariable<ulong> BeamMonster = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The turrets a Distraction Slime has switched off, for the mini beam (NetworkObjectId, 0 = empty), nearest first. Only the host writes them.</summary>
        public readonly NetworkVariable<ulong> BeamTurret0 = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<ulong> BeamTurret1 = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<ulong> BeamTurret2 = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<ulong> BeamTurret3 = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<ulong> BeamTurret(int i) => i == 0 ? BeamTurret0 : i == 1 ? BeamTurret1 : i == 2 ? BeamTurret2 : BeamTurret3;

        /// <summary>Lantern Slime light factor, 0 to 1, worked out by the host from place and daylight. Every peer fades toward it.</summary>
        public readonly NetworkVariable<float> LightFactor = new NetworkVariable<float>(
            1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Lucky charm: the charmed player's client id plus one, 0 for none. The host writes it; every peer reads it.</summary>
        public readonly NetworkVariable<ulong> CharmTarget = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        /// <summary>Lucky charm: the luck level the charmed player's slimes give together (0 to 1).</summary>
        public readonly NetworkVariable<float> CharmLevel = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> SizeFactor = new NetworkVariable<float>(
            1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>
        /// The hold on this slime, one value so every peer sees kind and holder together: empty for none, else H (hostile) or F (friendly)
        /// followed by the holder id. An id of "" is the unannounced carry of a baby by a creature. Only the host writes it. Never saved.
        /// </summary>
        public readonly NetworkVariable<FixedString128Bytes> Hold = new NetworkVariable<FixedString128Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The network object a grown rider in a friendly hold sits on, and its seat in that object's space. Empty means not pinned.</summary>
        public readonly NetworkVariable<ulong> SeatHostId = new NetworkVariable<ulong>(
            0UL, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<float> SeatX = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<float> SeatY = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<float> SeatZ = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        /// <summary>1 and up for a seat in an idle slime stack (the order from the bottom). 0 is no stack seat. Sway and the join arc read it.</summary>
        public readonly NetworkVariable<int> SeatIndex = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Free metres above the top of the stack the rider sits in (99 on the surface). Limits the join arc and the top hop on every peer.</summary>
        public readonly NetworkVariable<float> SeatRoom = new NetworkVariable<float>(StackRules.OpenRoom, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Local time of the last happy hop of a rider on top of a stack, on this peer.</summary>
        internal float StackHopAt = -100f;

        /// <summary>Host only. Moves a rider's seat. The seat host stays the same.</summary>
        internal void SetSeat(Vector3 local, int index, float room = StackRules.OpenRoom)
        {
            if (!IsServer || !IsSpawned) return;
            if (SeatRoom.Value != room) SeatRoom.Value = room;
            SeatX.Value = local.x; SeatY.Value = local.y; SeatZ.Value = local.z;
            if (SeatIndex.Value != index) SeatIndex.Value = index;
        }

        /// <summary>The top rider of a stack plays one small happy hop on every peer.</summary>
        [ClientRpc]
        internal void StackHopClientRpc()
        {
            try { StackHopAt = Time.time; }
            catch (System.Exception faultEx) { ModFault.Report("SlimeNetworkSync.StackHopClientRpc", faultEx); }
        }

        /// <summary>The seat host object on this peer, or null when there is no seat or it is not spawned here. Vector3 and object references are not allowed in NetworkVariables.</summary>
        internal NetworkObject? SeatObject
        {
            get
            {
                ulong id = SeatHostId.Value;
                var nm = NetworkManager.Singleton;
                return id != 0UL && nm != null && nm.SpawnManager != null && nm.SpawnManager.SpawnedObjects.TryGetValue(id, out var no) ? no : null;
            }
        }

        /// <summary>The host's capture verdict for a free slime, as a CaptureVerdict int. Clients read it for CanCapture. Busy until the host publishes.</summary>
        public readonly NetworkVariable<int> CaptureBlock = new NetworkVariable<int>(
            (int)CaptureVerdict.Busy, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>True while the host holds slimes until the first landing. Clients read it for the feed prompt.</summary>
        public readonly NetworkVariable<bool> WaitsForLanding = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Host only. Set by a test hotkey grow so a baby still becomes a creature while the gate is closed.</summary>
        private bool _ignoreGate;

        private void PublishGate()
        {
            bool v = SessionGateHost.Closed;
            if (WaitsForLanding.Value != v) WaitsForLanding.Value = v;
        }

        /// <summary>Every spawned slime on this peer. Used by the public API.</summary>
        internal static readonly List<SlimeNetworkSync> All = new List<SlimeNetworkSync>();

        public HoldKind HoldKind { get { var v = Hold.Value; return v.Length == 0 ? HoldKind.None : HoldRules.Decode(v.ToString(), out _); } }
        public string HolderId { get { HoldRules.Decode(Hold.Value.ToString(), out var id); return id; } }

        /// <summary>Any hold, including the unannounced carry of a baby.</summary>
        public bool IsHeldAny => Hold.Value.Length > 0;

        /// <summary>An explicit hold (an API call named a holder) of either kind. The mod must not drive this slime.</summary>
        public bool IsCaptured => Hold.Value.Length > 1;

        /// <summary>
        /// Personal size factor, always 0.5 to 1.5. The wander story reads it through SlimeSize.Bravery.
        /// The too-big story reads it as well.
        /// </summary>
        public float PersonalSize => SlimeSize.Sanitize(SizeFactor.Value);

        private const float FeedRange = 4f;
        private const float EmotionTick = 0.25f;
        private readonly SlimeEmotionState _emotions = new SlimeEmotionState();
        private float _nextEmotionTick;
        private readonly HashSet<ulong> _eating = new HashSet<ulong>();
        private float _nextCheck;
        private float _nextBite;

        /// <summary>True when this slime takes no more food: a grown slime that is not hurt and is at its top size.</summary>
        public bool IsFull
        {
            get
            {
                if (!Grown.Value) return false;
                if (Goo == null) return true;
                return !Goo.IsHurt && SizeStages.IsMaxStage(Goo.SizeStage.Value, SizeConfig.Costs);
            }
        }

        private BusinessGooAI? _goo;
        /// <summary>The grown creature on this object. Null on a baby item.</summary>
        internal BusinessGooAI? Goo => _goo != null ? _goo : (_goo = GetComponent<BusinessGooAI>());

        /// <summary>How big the slime looks, 0 (baby size) to 1 (full size). A hurt creature is smaller.</summary>
        public float SizeFill => !Grown.Value ? 0f : Goo != null ? SlimeHealth.Fill(Goo.Health.Value, Goo.MaxHealth.Value) : 1f;

        /// <summary>0 for a baby, 1 for a grown slime, hurt or not.</summary>
        public float GrownFill => Grown.Value ? 1f : 0f;

        /// <summary>Raised on every peer after a bite.</summary>
        public event System.Action? BittenEvent;

        /// <summary>Raised on every peer after a feed. The argument is true when the slime grew on this feed.</summary>
        public event System.Action<bool>? FedEvent;

        public SlimeType SlimeKind => (SlimeType)Kind.Value;

        private bool _hasPending;
        private SlimeType _pendingKind;
        private int _pendingFed;
        private int _pendingLifetime;

        /// <summary>Host only. Everything this slime was fed in its life. Medic bites and drops never lower it.</summary>
        public int LifetimeFed { get; private set; }
        private bool _pendingGrown;

        private float _pendingSize = 1f;

        /// <summary>Host only. Call before Spawn().</summary>
        public void Init(SlimeType kind, float sizeFactor)
        {
            // Do not write a NetworkVariable before Spawn(): it warns, because it has no owner yet.
            // OnNetworkSpawn applies the values on the host. The cost comes from the config there.
            SetPendingSave(kind, 0, false, sizeFactor);
        }

        /// <summary>
        /// Host only. Stores the state read from a ship save. Vanilla loads item data around Spawn(),
        /// so apply it now when spawned, otherwise in OnNetworkSpawn.
        /// </summary>
        public void SetPendingSave(SlimeType kind, int fed, bool grown) => SetPendingSave(kind, fed, grown, 1f);

        public void SetPendingSave(SlimeType kind, int fed, bool grown, float sizeFactor, int lifetimeFed = 0)
        {
            _pendingLifetime = lifetimeFed;
            _pendingSize = sizeFactor;
            _hasPending = true;
            _pendingKind = kind;
            _pendingFed = fed;
            _pendingGrown = grown;
            if (IsSpawned && IsServer)
            {
                try { ApplyPending(); }
                catch (System.Exception e) { ModLog.Warn($"Could not apply saved slime data: {e.Message}"); }
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!All.Contains(this)) All.Add(this);
            Hold.OnValueChanged += OnHoldChanged;
            Emotion.OnValueChanged += OnEmotionValueChanged;
            Grown.OnValueChanged += OnGrownChanged;
            SetGrabbable(HoldRules.Grabbable(Grown.Value, HoldKind, IsCaptured));
            if (IsServer && _hasPending)
            {
                try { ApplyPending(); }
                catch (System.Exception e) { ModLog.Warn($"Could not apply saved slime data: {e.Message}"); }
            }
            if (IsServer) { PublishGate(); LateJoinResend.Hook(NetworkManager); }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (IsServer && All.Count == 0) LateJoinResend.Unhook(NetworkManager);
            Hold.OnValueChanged -= OnHoldChanged;
            Grown.OnValueChanged -= OnGrownChanged;
            Emotion.OnValueChanged -= OnEmotionValueChanged;
            base.OnNetworkDespawn();
        }

        // ---- Public API support ----

        private Transform? _holderParent;
        private bool _holderParentSeen;
        private bool _carrySeen;

        private void OnHoldChanged(FixedString128Bytes previous, FixedString128Bytes current)
        {
            var pk = HoldRules.Decode(previous.ToString(), out var pid);
            var ck = HoldRules.Decode(current.ToString(), out var cid);
            SetGrabbable(HoldRules.Grabbable(Grown.Value, ck, HoldRules.IsExplicit(ck, cid)));
            if (pk != HoldKind.None)
            {
                GoodForBusinessAPI.RaiseHoldReleased(gameObject, pid, pk);
                if (pk == HoldKind.Hostile) GoodForBusinessAPI.RaiseReleased(gameObject, pid);
            }
            if (ck != HoldKind.None)
            {
                GoodForBusinessAPI.RaiseHeld(gameObject, cid, ck);
                if (ck == HoldKind.Hostile) GoodForBusinessAPI.RaiseCaptured(gameObject, cid);
            }
        }

        /// <summary>A grown slime is never grabbable, even in the gap before it becomes a creature.</summary>
        private void OnGrownChanged(bool previous, bool current) => SetGrabbable(HoldRules.Grabbable(current, HoldKind, IsCaptured));

        private void OnEmotionValueChanged(int previous, int current) =>
            GoodForBusinessAPI.RaiseEmotionChanged(gameObject, GoodForBusinessAPI.ToApi((SlimeEmotion)current));

        /// <summary>A captured baby cannot be picked up. The captor holds it.</summary>
        private void SetGrabbable(bool grabbable)
        {
            var item = GetComponent<BabySlimeItem>();
            if (item != null) item.grabbable = grabbable;
        }

        private bool InShipBounds(Vector3 p)
        {
            var round = StartOfRound.Instance;
            return round != null && round.shipInnerRoomBounds != null && ShipClearance.InShip(p);
        }

        /// <summary>Host only. Reads the state flags the capture rule needs.</summary>
        internal CaptureFacts ReadCaptureFacts()
        {
            var goo = GetComponent<BusinessGooAI>();
            var item = GetComponent<BabySlimeItem>();
            var baby = GetComponent<BabySlime>();
            var round = StartOfRound.Instance;
            return new CaptureFacts
            {
                Dead = goo != null && goo.isEnemyDead,
                Dying = baby != null && baby.IsDying,
                HeldByPlayer = item != null && item.isHeld,
                HeldByEnemy = (item != null && item.isHeldByEnemy) || (goo != null && (goo.inSpecialAnimation || goo.HoldHost)),
                Away = goo != null && goo.IsAway,
                TooBig = goo != null && goo.IsTooBig,
                Launching = SlimeLaunch.IsLaunching(this),
                Ejecting = SlimeEjection.IsEjecting(this),
                LandingDescent = round != null && !round.shipHasLanded && !round.inShipPhase && !round.shipIsLeaving,
                ShaftCrossing = goo != null && goo.InShaftCross,
                Floating = goo != null && (goo.IsOrbiting || goo.IsOnRoof),
                OnChain = goo != null && (goo.InChain || ShipChainHost.Holds(goo)),
                Recall = ShipRecall.Active,
            };
        }

        /// <summary>The verdict for a free slime. The host works it out. A client reads the host's value.</summary>
        internal CaptureVerdict CaptureState => IsServer ? CaptureRules.StateVerdict(ReadCaptureFacts()) : (CaptureVerdict)CaptureBlock.Value;

        private void PublishCaptureBlock()
        {
            int v = (int)CaptureRules.StateVerdict(ReadCaptureFacts());
            if (CaptureBlock.Value != v) CaptureBlock.Value = v;
        }

        /// <summary>True when TryHold would succeed. A client follows the host's published verdict.</summary>
        internal bool CanHold(HoldKind kind)
        {
            bool baby = GetComponent<BusinessGooAI>() == null;
            var item = GetComponent<BabySlimeItem>();
            var facts = IsServer ? ReadCaptureFacts() : new CaptureFacts();
            bool ok = HoldRules.CanHold(IsSpawned && SlimeKind != SlimeType.None, kind, baby, facts, HoldKind, HolderId, PluginInfo.GUID);
            if (!ok || IsServer) return ok;
            var state = CaptureState;
            return state == CaptureVerdict.Ok || (baby && state == CaptureVerdict.Busy && item != null && item.isHeldByEnemy && !item.isHeld);
        }

        /// <summary>Host only. The API asks to hold this slime. Returns false when refused.</summary>
        internal bool TryHold(HoldKind kind, string holderId, GameObject? seatHost = null, Vector3 seatLocal = default)
        {
            var goo = GetComponent<BusinessGooAI>();
            var item = GetComponent<BabySlimeItem>();
            var verdict = HoldRules.CheckHold(IsServer, IsSpawned && SlimeKind != SlimeType.None, kind, goo == null, ReadCaptureFacts(), HoldKind, HolderId, holderId, PluginInfo.GUID);
            if (verdict != CaptureVerdict.Ok) return false;
            // Another holder takes a rider: it hops off its stack first.
            if (goo != null && StackHost.IsOwnHold(this) && holderId != PluginInfo.GUID)
            {
                StackHost.Leave(goo, StackLeave.Held);
                if (IsHeldAny) return false;
            }
            NetworkObject? seat = null;
            if (kind == HoldKind.Friendly && goo != null && seatHost != null)
            {
                seat = seatHost.GetComponentInParent<NetworkObject>();
                if (seat == null || !seat.IsSpawned) return false;
            }
            Goo?.WakeNap(WakeReason.Hold);
            Hold.Value = new FixedString128Bytes(HoldRules.Encode(kind, holderId));
            _holderParent = null;
            _holderParentSeen = false;
            _carrySeen = item != null && item.isHeldByEnemy;
            if (seat != null) { SeatIndex.Value = 0; SeatX.Value = seatLocal.x; SeatY.Value = seatLocal.y; SeatZ.Value = seatLocal.z; SeatHostId.Value = seat.NetworkObjectId; }
            if (kind == HoldKind.Hostile) SetEmotion(SlimeEmotion.Scared);
            else { ClearEmotion(SlimeEmotion.Scared); HoldHappy(HoldFaceSeconds); }
            if (goo != null) goo.HoldForCapture();
            GetComponent<SlimeHopper>()?.CancelForCapture();
            return true;
        }

        private const float HoldFaceSeconds = 1f;

        /// <summary>Host only. Only the holder's id releases the slime. <paramref name="hostileOnly"/> is the old Release name.</summary>
        internal bool TryRelease(string holderId, bool hostileOnly)
        {
            if (HoldRules.CheckRelease(IsServer, HoldKind, HolderId, holderId, hostileOnly) != CaptureVerdict.Ok) return false;
            ForceRelease();
            return true;
        }

        /// <summary>Host only. Gives the slime back: ends any carry, un-parents it, snaps it to the floor and clears the hold.</summary>
        internal void ForceRelease(Vector3? placeAt = null)
        {
            if (!IsServer || !IsSpawned || !IsHeldAny) return;
            var rideGoo = GetComponent<BusinessGooAI>();
            if (rideGoo != null && StackHost.IsRider(rideGoo))
            {
                // A stack rider never loses its seat silently. The leave writes its line and releases the hold.
                StackHost.Leave(rideGoo, StackLeave.HoldLost);
                if (!IsHeldAny) return;
            }
            var round = StartOfRound.Instance;
            try
            {
                var item = GetComponent<BabySlimeItem>();
                if (item != null && (item.isHeldByEnemy || item.parentObject != null)) DropHeldClientRpc(false);
                var no = NetworkObject;
                var parent = transform.parent;
                if (parent != null && (round == null || parent != round.elevatorTransform) && parent.GetComponentInParent<NetworkObject>() != null)
                    no.TryRemoveParent(true);
                else if (parent != null && (round == null || parent != round.elevatorTransform))
                    transform.SetParent(null, true);
                var goo = GetComponent<BusinessGooAI>();
                var point = placeAt ?? SnapPoint(goo != null);
                bool inShip = InShipBounds(point);
                ClearHoldValues();
                ClearEmotion(SlimeEmotion.Scared);
                if (goo != null) goo.PlaceAfterRelease(point);
                else GetComponent<BabySlimeItem>()?.PlaceAtClientRpc(
                    inShip && round != null && round.elevatorTransform != null ? round.elevatorTransform.InverseTransformPoint(point) : point, inShip);
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Release problem: {e.Message}");
                if (IsHeldAny) ClearHoldValues();
            }
        }

        private Vector3 _leapPos;
        private float _leapSpeed, _leapTime;

        /// <summary>Host only. Plays the wiggle when the holder lands from a fast move.</summary>
        private void TickLeap(Transform? holder)
        {
            if (holder == null) { _leapTime = 0f; return; }
            float now = Time.time;
            if (_leapTime > 0f && now > _leapTime)
            {
                float speed = (holder.position - _leapPos).magnitude / (now - _leapTime);
                if (HoldRules.LandedFromLeap(_leapSpeed, speed)) WiggleClientRpc();
                _leapSpeed = speed;
            }
            _leapPos = holder.position;
            _leapTime = now;
        }

        private void ClearHoldValues()
        {
            Hold.Value = default;
            if (SeatHostId.Value != 0UL) SeatHostId.Value = 0UL;
            if (SeatIndex.Value != 0) SeatIndex.Value = 0;
            if (SeatRoom.Value != StackRules.OpenRoom) SeatRoom.Value = StackRules.OpenRoom;
            _carrySeen = false;
        }

        private Vector3 SnapPoint(bool creature)
        {
            var pos = transform.position;
            if (creature)
            {
                return GooSpawner.SnapToWalkable(pos);
            }
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : ~0;
            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out var floor, 30f, mask, QueryTriggerInteraction.Ignore))
                return floor.point + Vector3.up * 0.05f;
            return pos;
        }

        /// <summary>
        /// Host only. Called at take-off. A hostile hold aboard is released and one outside is left behind.
        /// A friendly hold aboard stays. One outside is released and the recall brings it home like any slime.
        /// Babies never produce a lost notice: a baby outside is an item left outside (no notice, nothing recorded).
        /// The "left behind" notice is only for a grown slime in a hostile hold.
        /// </summary>
        internal void ResolveCaptureAtTakeoff()
        {
            if (!IsServer || !IsSpawned || !IsCaptured) return;
            var kind = SlimeKind;
            var own = GetComponent<BusinessGooAI>();
            if (own != null && StackHost.IsShipRider(own)) return; // a ship rider stays on its base, parented to the ship: its seat height is not a ship test
            var outcome = HoldRules.AtTakeoff(HoldKind, InShipBounds(transform.position), GetComponent<BusinessGooAI>() == null);
            if (outcome == HoldTakeoff.None) return;
            if (outcome != HoldTakeoff.LeaveBehind) { ForceRelease(); return; }
            if (own != null) StackHost.Leave(own, StackLeave.ShipTakeoff);
            ClearHoldValues();
            ModLog.Info($"Slime left behind: {Growth.KindName(kind)}.");
            LeftBehindClientRpc((int)kind);
            var goo = GetComponent<BusinessGooAI>();
            if (goo != null) goo.RemoveLeftBehind();
            else if (NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        /// <summary>A batch hatched. Every peer shows the first-hatch tip. The host also listed the kinds new to the crew (maybe none).</summary>
        [ClientRpc]
        internal void HatchedClientRpc(int[] newKinds)
        {
            try
            {
                FirstTips.Show(FirstTip.Hatch);
                if (newKinds != null && newKinds.Length > 0) Egg.NewKindTips.Show(newKinds);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.HatchedClientRpc", faultEx);
            }
        }

        [ClientRpc]
        private void LeftBehindClientRpc(int kind)
        {
            try
            {
                ModTips.Show("Slime left behind", Growth.LeftBehindMessage((SlimeType)kind), true);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.LeftBehindClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer after a baby grew into a creature. The new creature object raises the event.</summary>
        [ClientRpc]
        public void ReplacedClientRpc(NetworkObjectReference babyRef)
        {
            try
            {
                if (babyRef.TryGet(out var baby)) GoodForBusinessAPI.RaiseBecameCreature(baby.gameObject, gameObject);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.ReplacedClientRpc", faultEx);
            }
        }

        /// <summary>Host only. Adds growth as if scrap of that value was fed. Returns false when refused.</summary>
        internal bool FeedFromApi(int amount)
        {
            if (SessionGateHost.Closed) return false;
            if (!IsServer || !IsSpawned || amount <= 0 || IsFull || !HoldRules.FeedAllowed(HoldKind, IsCaptured) || SlimeKind == SlimeType.None) return false;
            var goo = GetComponent<BusinessGooAI>();
            if (goo != null && goo.isEnemyDead) return false;
            bool grewNow = ApplyFed(amount, " (API)", true);
            FedClientRpc(-1, default, grewNow, amount, "API", FeedTipRules.None);
            return true;
        }

        /// <summary>
        /// Host only, every frame while held. Starts and ends the unannounced carry of a baby, watches the holder,
        /// and ends the hold when a rule says so, so the slime is never lost.
        /// </summary>
        private void WatchHold()
        {
            var item = GetComponent<BabySlimeItem>();
            var goo = GetComponent<BusinessGooAI>();
            bool carried = item != null && item.isHeldByEnemy;
            if (carried) _carrySeen = true;
            var step = HoldRules.ImplicitStep(goo == null, carried, HoldKind, HolderId);
            if (step == ImplicitAction.Start) { Hold.Value = new FixedString128Bytes(HoldRules.Encode(HoldKind.Hostile, "")); _carrySeen = true; return; }
            if (step == ImplicitAction.End) { Hold.Value = default; _carrySeen = false; return; }
            if (!IsHeldAny) return;
            var parent = transform.parent;
            var round = StartOfRound.Instance;
            if (parent != null && (round == null || parent != round.elevatorTransform))
            {
                _holderParent = parent;
                _holderParentSeen = true;
            }
            bool gone = _holderParentSeen && _holderParent == null;
            if (_holderParentSeen && !gone)
            {
                var no = _holderParent!.GetComponentInParent<NetworkObject>();
                gone = no != null && !no.IsSpawned;
            }
            if (!gone && SeatHostId.Value != 0UL) { var seat = SeatObject; gone = seat == null || !seat.IsSpawned; }
            if (HoldKind == HoldKind.Friendly)
                TickLeap(item != null && item.parentObject != null ? item.parentObject : _holderParent ?? SeatObject?.transform);
            var end = HoldRules.ShouldEnd(new HoldFacts
            {
                Kind = HoldKind, Explicit = IsCaptured, IsBaby = goo == null, Grown = Grown.Value,
                SlimeDead = (goo != null && goo.isEnemyDead) || (GetComponent<BabySlime>()?.IsDying ?? false),
                RoundEnded = false, HolderGone = gone,
                HeldByPlayer = item != null && item.isHeld, CarriedByEnemy = carried, CarrySeen = _carrySeen,
            });
            if (end == HoldEnd.None) return;
            if (end == HoldEnd.PlayerPickup)
            {
                // The player's hand took it. Clear the creature's carry and the hold without moving the slime.
                DropHeldClientRpc(true);
                if (goo != null) StackHost.Leave(goo, StackLeave.Held);
                ClearHoldValues();
                return;
            }
            ForceRelease();
        }

        private void ApplyPending()
        {
            _hasPending = false;
            Kind.Value = (int)_pendingKind;
            Cost.Value = ConfiguredCost();
            SizeFactor.Value = SlimeSize.Sanitize(_pendingSize);
            Fed.Value = _pendingFed;
            LifetimeFed = DeadSlimeRules.LifetimeFromSave(_pendingLifetime, _pendingFed);
            Grown.Value = _pendingGrown || Growth.IsGrown(_pendingFed, Cost.Value);
        }

        private int ConfiguredCost()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            return cfg.GrowthCostFor(SlimeKind);
        }

        /// <summary>
        /// Host only. Show an emotion until cleared, or for the given seconds. Returns false on a client.
        /// Damage should call SetEmotion(Hurt, SlimeEmotions.HurtSeconds). Fleeing should call SetEmotion(Scared) at the start.
        /// Sad is set by its own story.
        /// </summary>
        public bool SetEmotion(SlimeEmotion emotion, float? seconds = null)
        {
            if (!IsServer || !IsSpawned) return false;
            if (emotion == SlimeEmotion.Scared) { var rider = GetComponent<BusinessGooAI>(); if (rider != null) { StackHost.OnScared(rider); } }
            _emotions.Set(emotion, Time.time, seconds);
            PublishEmotion();
            return true;
        }

        /// <summary>Host only. Stop showing an emotion. Returns false on a client. Fleeing should call ClearEmotion(Scared) at the end.</summary>
        public bool ClearEmotion(SlimeEmotion emotion)
        {
            if (!IsServer || !IsSpawned) return false;
            _emotions.Clear(emotion);
            PublishEmotion();
            return true;
        }

        private float _happyUntil;

        /// <summary>Host only. Clears every dance and face a moon left on this slime: emote dance, happy hold, Scared and Hurt.</summary>
        internal void ClearVisualStates()
        {
            if (!IsServer || !IsSpawned) return;
            _happyUntil = 0f;
            _emotions.Clear(SlimeEmotion.Scared);
            _emotions.Clear(SlimeEmotion.Hurt);
            if (EmoteDancing.Value) EmoteDancing.Value = false;
            PublishEmotion();
        }

        /// <summary>Host only. Show the happy face for this long, over Sad and Excited. Hurt and Scared still win.</summary>
        internal void HoldHappy(float seconds)
        {
            if (!IsServer || !IsSpawned) return;
            _happyUntil = Time.time + seconds;
            PublishEmotion();
        }

        private void PublishEmotion()
        {
            int now = (int)SlimeEmotions.Shown(_emotions.Current(Time.time), Time.time < _happyUntil);
            if (Emotion.Value != now) Emotion.Value = now;
        }

        private void TickEmotion()
        {
            if (Time.time < _nextEmotionTick) return;
            _nextEmotionTick = Time.time + EmotionTick;
            var round = StartOfRound.Instance;
            if (round != null && round.allPlayerScripts != null)
            {
                float rangeSq = SlimeEmotions.ExciteRange * SlimeEmotions.ExciteRange;
                foreach (var p in round.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                    if ((p.transform.position - transform.position).sqrMagnitude > rangeSq) continue;
                    if (!HeldItems.ExcitesSlime(p.currentlyHeldObjectServer)) continue;
                    _emotions.Set(SlimeEmotion.Excited, Time.time, SlimeEmotions.ExciteRefreshSeconds);
                    break;
                }
            }
            if (SlimeEjection.FiredFearActive && OnShip(round))
                _emotions.Set(SlimeEmotion.Scared, Time.time, SlimeEmotions.FiredScaredRefreshSeconds);
            TickBugFear();
            if (HoldKind == HoldKind.Friendly) { ClearEmotion(SlimeEmotion.Scared); HoldHappy(HoldFaceSeconds); }
            TickEmoteDance();
            PublishEmotion();
        }

        private string _emoteWho = "";

        /// <summary>Host only. Dance while the nearest player emotes, unless a face, trip or other rule says no.</summary>
        private void TickEmoteDance()
        {
            bool dance = false;
            PlayerControllerB? who = null;
            var round = StartOfRound.Instance;
            if (round != null && GoodForBusinessPlugin.ModConfig.DanceWithEmotes.Value)
            {
                who = PlayerEmotes.NearestPlayer(round, transform.position);
                if (who != null)
                {
                    var item = GetComponent<BabySlimeItem>();
                    dance = EmoteDance.ShouldDance(new EmoteDanceInput
                    {
                        Enabled = true,
                        WatchedPlayerEmoting = PlayerEmotes.IsEmoting(who),
                        WatchedDistance = Vector3.Distance(who.transform.position, transform.position),
                        Emotion = _emotions.Current(Time.time),
                        OnTrip = Goo != null && Goo.OnTrip,
                        Held = item != null && (item.isHeld || item.isHeldByEnemy),
                        OnFloor = item == null || item.hasHitGround,
                        RecallActive = ShipRecall.Active,
                        Floating = Goo != null && Goo.IsFloating,
                        Ejecting = SlimeEjection.IsEjecting(this),
                    });
                }
            }
            if (dance) HoldHappy(EmotionTick + 0.25f);
            if (EmoteDancing.Value == dance) return;
            EmoteDancing.Value = dance;
            if (dance) _emoteWho = who != null ? who.playerUsername : "";
            if (ModLog.DebugOn)
            {
                string via = who != null && Compat.TooManyEmotes.IsEmoting(who) ? "TooManyEmotes" : "vanilla";
                ModLog.Debug($"{SlimeKind} slime emote dance {(dance ? "starts" : "stops")} (player {_emoteWho}, {via}).");
            }
        }

        private bool _bugScared;

        /// <summary>Host only. A baby slime looks scared while a hoarding bug carries it or is near.</summary>
        private void TickBugFear()
        {
            var item = GetComponent<BabySlimeItem>();
            if (item == null) return;
            float? dist = null;
            if (!item.isHeld && !item.isHeldByEnemy && RoundManager.Instance != null)
            {
                float best = float.MaxValue;
                foreach (var e in RoundManager.Instance.SpawnedEnemies)
                {
                    if (e == null || e.isEnemyDead || !(e is HoarderBugAI)) continue;
                    float d = Vector3.Distance(e.transform.position, transform.position);
                    if (d < best) best = d;
                }
                if (best < float.MaxValue) dist = best;
            }
            bool scared = HoldKind != HoldKind.Friendly && SlimeEmotions.BugScared(item.isHeld, item.isHeldByEnemy, dist);
            if (scared) _emotions.Set(SlimeEmotion.Scared, Time.time, SlimeEmotions.BugScaredRefreshSeconds);
            if (scared != _bugScared)
            {
                _bugScared = scared;
                if (ModLog.DebugOn)
                {
                    string why = !scared ? "no longer scared of hoarding bugs"
                        : item.isHeldByEnemy ? "carried by a hoarding bug"
                        : $"hoarding bug near ({dist:F1} m)";
                    ModLog.Debug($"Baby {SlimeKind} scared: {why}".Replace("scared: no longer scared of", "no longer scared of"));
                }
            }
        }

        private bool OnShip(StartOfRound? round)
        {
            if (round == null || IsCaptured) return false;
            if (SlimeEjection.IsEjecting(this) || SlimeLaunch.IsLaunching(this)) return true;
            if (round.elevatorTransform != null && transform.IsChildOf(round.elevatorTransform)) return true;
            var item = GetComponent<GrabbableObject>();
            return item != null && (item.isInShipRoom || item.isInElevator);
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("sync");
            long costStart = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                if (!IsServer || !IsSpawned) return;
                if (IsHeldAny || GetComponent<BabySlimeItem>() != null) WatchHold();
                if (!Napping.Value)
                {
                    PublishCaptureBlock();
                    PublishGate();
                    TickEmotion();
                }
                ClingerSafe.Run(ClingerRescueHost.Tick, "rescue host");
                if (Time.time < _nextCheck) return;
                _nextCheck = Time.time + 1f;
                int cost = ConfiguredCost();
                if (Cost.Value != cost) Cost.Value = cost;
                if (!Grown.Value && Growth.IsGrown(Fed.Value, Cost.Value))
                    Grown.Value = true;
                if (IsHeldAny) WatchHold();
                TryBecomeCreature();
                if (Goo != null) Goo.TickRegrow();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.Update", faultEx);
            }
            finally { SlimeLoopCost.Add(costStart); }
        }

        /// <summary>
        /// Host check: the player's eye is within reach of the feed prompt box surface, as the prompt ray is.
        /// Falls back to the feet-to-pivot distance when the slime has no prompt box.
        /// </summary>
        private bool InReach(PlayerControllerB sender, out float distance, out float limit)
        {
            var eye = sender.gameplayCamera != null ? sender.gameplayCamera.transform.position : sender.transform.position + Vector3.up * 1.6f;
            var baby = GetComponent<BabySlime>();
            float d = baby != null ? baby.ReachDistance(eye) : -1f;
            if (d < 0f)
            {
                distance = (sender.transform.position - transform.position).magnitude;
                limit = FeedRange;
                return distance <= limit;
            }
            distance = d;
            limit = InteractReach.Limit(sender.grabDistance);
            return d <= limit;
        }

        /// <summary>Debug log for a refused feed or bite: the reason and the distance.</summary>
        private static void LogRefused(string action, string reason, float distance, float limit)
        {
            if (ModLog.DebugOn)
                ModLog.DebugEvery(InteractReach.RefusalText(action, reason, distance, limit));
        }

        /// <summary>Host only. A grown baby item becomes a creature where it is. A held one leaves the hand first.</summary>
        private void TryBecomeCreature()
        {
            var item = GetComponent<BabySlimeItem>();
            if (item == null) return;
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return;
            if (SessionGateHost.Closed && !_ignoreGate) return;
            var verdict = Growth.CheckBecome(Grown.Value, IsCaptured, SlimeEjection.IsEjecting(this), item.isHeld, item.isHeldByEnemy, item.isHeld && HandStates.HeldSeconds(item) < HandGuard.SettleSeconds);
            if (verdict == Growth.BecomeVerdict.Wait) return;
            if (!_growRetry.CanTry(Time.time)) return;
            if (verdict == Growth.BecomeVerdict.DropFirst) DropHeldClientRpc(false);
            if (GooSpawner.FromBaby(this, out var error)) { _ignoreGate = false; return; }
            _growRetry.RecordFailure(Time.time);
            string next = _growRetry.GaveUp
                ? "giving up until the save is loaded again"
                : $"next try in {GrowRetry.RetryDelaySeconds:0} s";
            ModLog.Error($"A {Growth.KindName(SlimeKind)} could not grow into a creature (failure {_growRetry.Failures} of {GrowRetry.MaxFailures}): {error}. The baby stays as it was; {next}.");
        }

        private readonly GrowRetry _growRetry = new GrowRetry();

        /// <summary>
        /// Runs on every peer. Takes a baby out of a player's hand or a creature's grip: a grown baby before it despawns,
        /// a released one before it is placed. <paramref name="playerHasIt"/> means a player took it, so only the creature's grip is cleared.
        /// </summary>
        [ClientRpc]
        private void DropHeldClientRpc(bool playerHasIt)
        {
            try
            {
                var item = GetComponent<GrabbableObject>();
                if (item == null) return;
                if (item.isHeld && !playerHasIt) HeldItems.RemoveFromHolder(item.playerHeldBy, item);
                if (item.isHeldByEnemy)
                {
                    foreach (var bug in FindObjectsOfType<HoarderBugAI>())
                    {
                        if (bug.heldItem != null && bug.heldItem.itemGrabbableObject == item) bug.heldItem = null;
                    }
                    item.isHeldByEnemy = false;
                    if (!playerHasIt)
                    {
                        item.parentObject = null;
                        item.EnablePhysics(true);
                    }
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.DropHeldClientRpc", faultEx);
            }
        }

        /// <summary>Host only. Asks every peer to play the short happy wiggle (a baby; a grown rider just keeps its pose).</summary>
        internal bool Wiggle()
        {
            if (!IsServer || !IsSpawned) return false;
            WiggleClientRpc();
            return true;
        }

        [ClientRpc]
        private void WiggleClientRpc()
        {
            try { GetComponent<BabySlime>()?.Wiggle(); }
            catch (System.Exception faultEx) { ModFault.Report("SlimeNetworkSync.WiggleClientRpc", faultEx); }
        }

        /// <summary>
        /// True when this is a grown Cooking Slime creature that takes the item as an ingredient: not an egg, body or
        /// never-eat item, a Crockpot ingredient, and the slime is not busy cooking. <paramref name="ignoreBusy"/> skips the busy check.
        /// </summary>
        public bool CookAccepts(GrabbableObject? item, bool ignoreBusy = false)
        {
            if (item == null || SlimeKind != SlimeType.Cooking || Goo == null || !Grown.Value) return false;
            if (!ignoreBusy && CookBusy.Value) return false;
            if (HeldItems.CheckFeed(item, false, SlimeKind, allowStoreTool: true) != FeedVerdict.Ok) return false;
            return FarmAndCook.IsIngredient(item);
        }

        /// <summary>Use the same lucky exception for the local prompt, interaction and host validation.</summary>
        internal FeedVerdict CheckFeed(GrabbableObject? item, out bool lucky)
        {
            lucky = HeldItems.IsLucky(item, SlimeKind, Grown.Value);
            return HeldItems.CheckFeed(item, IsFull, SlimeKind, lucky: lucky);
        }

        /// <summary>The baby Maneater verdict for the prompt, the press and the host. NotManeater for any other item.</summary>
        internal ManeaterVerdict CheckManeater(PlayerControllerB? holder, GrabbableObject? item)
        {
            if (item == null || holder == null) return ManeaterVerdict.NotManeater;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool vanilla = Compat.VanillaManeater.IsProp(item);
            int state = 0; bool transforming = false, dead = false;
            if (vanilla && Compat.VanillaManeater.TryRead(item, out var enemy, out transforming))
            {
                state = enemy.currentBehaviourStateIndex;
                dead = enemy.isEnemyDead;
            }
            else if (vanilla) { state = -1; }
            return ManeaterMeal.Check(Configuration.SessionSettings.Get(cfg.EatsBabyManeater), Compat.VanillaManeater.Available, vanilla,
                holder.currentlyHeldObjectServer == item, state, transforming, dead, Grown.Value, IsFull);
        }

        /// <summary>A player asks the slime to eat the baby Maneater in their hand. The host removes the enemy and its carry prop.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void FeedManeaterServerRpc(NetworkObjectReference enemyRef, ServerRpcParams rpcParams = default)
        {
            ulong eatingId = 0; bool added = false;
            try
            {
                var round = StartOfRound.Instance;
                const string act = "Feed Maneater";
                if (round == null) return;
                if (SessionGateHost.Closed) { LogRefused(act, SessionGate.RefusalReason, -1f, 0f); return; }
                if (!enemyRef.TryGet(out var enemyObj)) { LogRefused(act, "enemy not found", -1f, 0f); return; }
                var item = enemyObj.GetComponentInChildren<GrabbableObject>();
                if (item == null || !Compat.VanillaManeater.IsProp(item)) { LogRefused(act, "not the baby Maneater", -1f, 0f); return; }
                PlayerControllerB? sender = null;
                foreach (var p in round.allPlayerScripts)
                {
                    if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
                }
                if (sender == null || !sender.isPlayerControlled || sender.isPlayerDead) { LogRefused(act, "sender missing or dead", -1f, 0f); return; }
                if (!HoldRules.FeedAllowed(HoldKind, IsCaptured)) { LogRefused(act, "slime is captured", -1f, 0f); return; }
                { var rider = GetComponent<BusinessGooAI>(); if (rider != null) { StackHost.OnFed(rider); } }
                if (sender.currentlyHeldObjectServer != item) { LogRefused(act, "item not in hand", -1f, 0f); return; }
                { var busy = HandStates.HostBusy(sender, item); if (busy != HandBusy.None) { LogRefused(act, "hand busy " + busy, -1f, 0f); return; } }
                if (!InReach(sender, out float dist, out float limit)) { LogRefused(act, "out of reach", dist, limit); return; }
                Goo?.NoteFed();
                Goo?.WakeNap(WakeReason.Feed);
                eatingId = enemyObj.NetworkObjectId;
                if (!_eating.Add(eatingId)) { LogRefused(act, "already eating this item", dist, limit); return; }
                added = true;
                var verdict = CheckManeater(sender, item);
                if (verdict != ManeaterVerdict.Ok) { LogRefused(act, "verdict " + verdict, dist, limit); return; }
                if (!Compat.VanillaManeater.TryRead(item, out var enemy, out _)) { LogRefused(act, "enemy unreadable", dist, limit); return; }

                int food = ManeaterMeal.Food(Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.BabyManeaterFood));
                bool grownBefore = Grown.Value;
                bool grewNow = ApplyFed(food, " (Maneater)", true, " by a baby Maneater");
                ModLog.Debug(ManeaterMeal.LogLine(sender.playerUsername, SlimeKind.ToString(), food));
                AteManeaterClientRpc((int)sender.playerClientId, enemyRef, grewNow, food, FeedTipRules.Pick(grownBefore, false, false));
                // The enemy goes through the game's own removal: it leaves SpawnedEnemies and the power counts, and the prop goes with it.
                RoundManager.Instance.DespawnEnemyOnServer(enemy.NetworkObject);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.FeedManeaterServerRpc", faultEx);
            }
            finally
            {
                if (added) _eating.Remove(eatingId);
            }
        }

        /// <summary>Runs on every peer. The normal eat show on the baby Maneater, then the feeder's hand is freed with no drop.</summary>
        [ClientRpc]
        public void AteManeaterClientRpc(int playerIndex, NetworkObjectReference enemyRef, bool grewNow, int amount, int tip)
        {
            try
            {
                var round = StartOfRound.Instance;
                GrabbableObject? prop = null;
                if (round != null && enemyRef.TryGet(out var enemyObj))
                {
                    var found = enemyObj.GetComponentInChildren<GrabbableObject>();
                    if (Compat.VanillaManeater.IsProp(found)) prop = found;
                }
                try { GetComponent<BabySlime>()?.ShowEat(prop, grewNow); }
                catch (System.Exception e) { ModLog.WarnEvery($"Eat show failed: {e.Message}"); }
                bool valid = round != null && playerIndex >= 0 && playerIndex < round.allPlayerScripts.Length;
                if (prop != null && valid) HeldItems.ReleaseWithoutDespawn(round!.allPlayerScripts[playerIndex], prop);
                var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                bool feederIsLocal = valid && local != null && round!.allPlayerScripts[playerIndex] == local;
                var tipToShow = FeedTipRules.ToShow(tip, feederIsLocal);
                if (tipToShow.HasValue) FirstTips.Show(tipToShow.Value);
                FedEvent?.Invoke(grewNow);
                GoodForBusinessAPI.RaiseFed(gameObject, "Baby Maneater", amount);
                if (grewNow) GoodForBusinessAPI.RaiseGrew(gameObject, Goo != null ? 1 + Goo.SizeStage.Value : 1);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.AteManeaterClientRpc", faultEx);
            }
        }

        /// <summary>A player asks to feed the item in their hand.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void FeedServerRpc(NetworkObjectReference itemRef, ServerRpcParams rpcParams = default)
        {
            try
            {
                var round = StartOfRound.Instance;
                const string act = "Feed";
                if (round == null) return;
                if (SessionGateHost.Closed) { LogRefused(act, SessionGate.RefusalReason, -1f, 0f); return; }
                if (!itemRef.TryGet(out var itemObj)) { LogRefused(act, "item not found", -1f, 0f); return; }
                var item = itemObj.GetComponent<GrabbableObject>();
                if (item == null) { LogRefused(act, "not an item", -1f, 0f); return; }

                PlayerControllerB? sender = null;
                foreach (var p in round.allPlayerScripts)
                {
                    if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
                }
                if (sender == null || !sender.isPlayerControlled || sender.isPlayerDead) { LogRefused(act, "sender missing or dead", -1f, 0f); return; }
                if (!HoldRules.FeedAllowed(HoldKind, IsCaptured)) { LogRefused(act, "slime is captured", -1f, 0f); return; }
                { var rider = GetComponent<BusinessGooAI>(); if (rider != null) { StackHost.OnFed(rider); } }
                if (sender.currentlyHeldObjectServer != item) { LogRefused(act, "item not in hand", -1f, 0f); return; }
                { var busy = HandStates.HostBusy(sender, item); if (busy != HandBusy.None) { LogRefused(act, "hand busy " + busy, -1f, 0f); return; } }
                if (!InReach(sender, out float dist, out float limit)) { LogRefused(act, "out of reach", dist, limit); return; }
                Goo?.NoteFed();
                Goo?.WakeNap(WakeReason.Feed);
                if (!_eating.Add(itemObj.NetworkObjectId)) { LogRefused(act, "already eating this item", dist, limit); return; }

                if (CookAccepts(item, true))
                {
                    // A grown Cooking Slime cooks an ingredient instead of growing on it.
                    var pot = CookingPot.For(this);
                    string cookName = item.itemProperties != null ? item.itemProperties.itemName : "item";
                    if (pot != null && pot.Take(item))
                    {
                        FedClientRpc((int)sender.playerClientId, itemRef, false, 0, cookName, FeedTipRules.None);
                        if (itemObj.IsSpawned) itemObj.Despawn();
                        pot.AfterTake();
                    }
                    _eating.Remove(itemObj.NetworkObjectId);
                    return;
                }

                var feedVerdict = CheckFeed(item, out bool lucky);
                if (feedVerdict != FeedVerdict.Ok)
                {
                    LogRefused(act, "verdict " + feedVerdict, dist, limit);
                    _eating.Remove(itemObj.NetworkObjectId);
                    return;
                }

                bool food = FoodCheck.IsFood(item);
                int mult = Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.FoodMultiplier);
                int value = FoodRules.FedAmount(HeldItems.FeedValue(item), food, mult);
                string note = FeedRules.FedNote(value, FoodRules.BonusApplies(food, mult), mult);
                string itemLabel = item.itemProperties != null ? item.itemProperties.itemName : "item";
                string? luckyLog = null;
                if (lucky)
                {
                    // Loves a loser: the host rolls the amount. It is not changed by the food bonus.
                    int stage = Goo != null ? Goo.SizeStage.Value : 0;
                    var range = CasinoRules.RangeFor(CasinoRules.ParseRanges(GoodForBusinessPlugin.ModConfig.CasinoWorthlessFeedRangePerSizeStage.Value, CasinoRules.DefaultFeedRanges), stage);
                    value = CasinoRules.Roll(range, UnityEngine.Random.value);
                    note = " (lucky)";
                    luckyLog = $"Casino Slime lucky feed {itemLabel} -> {value} (stage {stage}, range {range.Min}-{range.Max}).";
                }
                string source = $" by {itemLabel} (slot {HeldSlots.Label(HeldSlots.Find(sender.ItemSlots, sender.ItemOnlySlot, item))})";
                int chipPart = 0;
                GameObject? chipPrefab = null;
                if (lucky)
                {
                    var cfg = GoodForBusinessPlugin.ModConfig;
                    chipPrefab = LethalCasino.Loaded ? LethalCasino.ChipPrefab() : null;
                    if (LuckyChips.Pays(cfg.LuckyFeedPaysChips.Value, chipPrefab != null, value))
                        chipPart = LuckyChips.Split(value, UnityEngine.Random.value).Chips;
                }
                int keptPart = value - chipPart;
                bool grownBefore = Grown.Value;
                bool grewNow = ApplyFed(keptPart, note, true, source);

                string itemName = item.itemProperties != null ? item.itemProperties.itemName : "item";
                FedClientRpc((int)sender.playerClientId, itemRef, grewNow, keptPart, itemName, FeedTipRules.Pick(grownBefore, lucky, false));
                if (itemObj.IsSpawned) itemObj.Despawn();
                if (luckyLog != null && chipPart == 0 && !(chipPrefab != null && LuckyChips.Pays(GoodForBusinessPlugin.ModConfig.LuckyFeedPaysChips.Value, true, value)))
                    ModLog.Debug(luckyLog);
                if (lucky && chipPrefab != null && Goo != null && LuckyChips.Pays(GoodForBusinessPlugin.ModConfig.LuckyFeedPaysChips.Value, true, value))
                {
                    var pay = CasinoChips.PayLucky(Goo, chipPrefab, sender, chipPart);
                    if (chipPart > 0 && !pay.Placed)
                    {
                        // No safe spot: keep the chips as growth. The feeder moves, so we do not retry.
                        grewNow = ApplyFed(chipPart, " (lucky, no chip spot)", true, source);
                        keptPart = value;
                        chipPart = 0;
                    }
                    ModLog.Debug(LuckyChips.LogLine(itemLabel, value, chipPart, keptPart, pay.BagValue, pay.Placed ? (pay.Pos.x, pay.Pos.y, pay.Pos.z) : ((float, float, float)?)null, pay.Merged, Fed.Value, Cost.Value));
                }
                _eating.Remove(itemObj.NetworkObjectId);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.FeedServerRpc", faultEx);
            }
        }

        /// <summary>A player asks the slime to eat a Tulip Snake or Snare Flea that clings to them. The host checks reach and picks one creature.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void FeedClingerServerRpc(bool flea, ServerRpcParams rpcParams = default)
        {
            try
            {
                var round = StartOfRound.Instance;
                const string act = "Feed clinger";
                if (round == null) return;
                if (SessionGateHost.Closed) { LogRefused(act, SessionGate.RefusalReason, -1f, 0f); return; }
                PlayerControllerB? sender = null;
                foreach (var p in round.allPlayerScripts)
                {
                    if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
                }
                if (sender == null || !sender.isPlayerControlled || sender.isPlayerDead) { LogRefused(act, "sender missing or dead", -1f, 0f); return; }
                if (!ClingerReach(sender, flea, out float dist, out float limit)) { LogRefused(act, "out of reach", dist, limit); return; }
                if (!ClingerMeal.SizeOk(Grown.Value)) { LogRefused(act, "too small (baby)", dist, limit); return; }
                if (!ClingerFeed.TryEat(this, sender, flea ? Clinger.SnareFlea : Clinger.TulipSnake, "prompt")) LogRefused(act, "nothing to eat or slime busy", dist, limit);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.FeedClingerServerRpc", faultEx);
            }
        }

        /// <summary>Host check. A snake uses the normal feed reach. A flea uses SnareFleaReachMeters from the prompt box to the eye.</summary>
        internal bool ClingerReach(PlayerControllerB player, bool flea, out float distance, out float limit)
        {
            if (!flea) return InReach(player, out distance, out limit);
            var eye = player.gameplayCamera != null ? player.gameplayCamera.transform.position : player.transform.position + Vector3.up * 1.6f;
            var baby = GetComponent<BabySlime>();
            float d = baby != null ? baby.ReachDistance(eye) : -1f;
            if (d < 0f) d = (player.transform.position - transform.position).magnitude;
            distance = d;
            limit = Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.SnareFleaReachMeters);
            return d <= limit;
        }

        /// <summary>Host only. The creature is gone: feed the slime, log, and tell every peer.</summary>
        internal void FinishClingerMeal(int food, Clinger kind, string note, string logLine)
        {
            bool grewNow = ApplyFed(food, note, true, " by a clinging " + ClingerMeal.Label(kind));
            ModLog.Debug(logLine);
            FedClingerClientRpc(grewNow, food, ClingerMeal.Label(kind));
        }

        /// <summary>Runs on every peer. The fed event, without a second eat show: the creature was pulled in already.</summary>
        [ClientRpc]
        private void FedClingerClientRpc(bool grewNow, int amount, string creature)
        {
            try
            {
                try { GetComponent<BabySlime>()?.NoteClingerFed(grewNow); }
                catch (System.Exception e) { ModLog.WarnEvery($"Clinger meal show failed: {e.Message}"); }
                FedEvent?.Invoke(grewNow);
                GoodForBusinessAPI.RaiseFed(gameObject, creature, amount);
                if (grewNow) GoodForBusinessAPI.RaiseGrew(gameObject, Goo != null ? 1 + Goo.SizeStage.Value : 1);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.FedClingerClientRpc", faultEx);
            }
        }

        /// <summary>A client that looks closely at a napping slime asks it to wake. The host checks that the sender stands near.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void NapWakeServerRpc(ServerRpcParams rpcParams = default)
        {
            try
            {
                var goo = Goo;
                if (goo == null || !goo.IsNapping) return;
                var round = StartOfRound.Instance;
                if (round == null) return;
                foreach (var p in round.allPlayerScripts)
                {
                    if (p == null || p.actualClientId != rpcParams.Receive.SenderClientId) continue;
                    if (!p.isPlayerControlled || p.isPlayerDead) return;
                    if (Vector3.Distance(p.transform.position, transform.position) > NapRules.LookWakeMeters + goo.BodyRadiusPublic) return;
                    if (!NapRules.LookWakesNapper(true, goo.NapOnShip(round)))
                    {
                        ModLog.DebugRepeat("nap|look|ship", "Nap look ignored (on the ship).", 30);
                        return;
                    }
                    goo.WakeNap(WakeReason.Look);
                    return;
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.NapWakeServerRpc", faultEx);
            }
        }

        /// <summary>A player asks to eat a bite. The host checks it, shrinks the slime and tells every peer to heal.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void BiteServerRpc(ServerRpcParams rpcParams = default)
        {
            try
            {
                var round = StartOfRound.Instance;
                const string act = "Bite";
                if (round == null) return;
                if (SessionGateHost.Closed) { LogRefused(act, SessionGate.RefusalReason, -1f, 0f); return; }
                if (!HoldRules.FeedAllowed(HoldKind, IsCaptured)) { LogRefused(act, "slime is captured", -1f, 0f); return; }
                { var rider = GetComponent<BusinessGooAI>(); if (rider != null) { StackHost.OnFed(rider); } }
                if (Time.time < _nextBite) { LogRefused(act, "bite cooldown", -1f, 0f); return; }
                PlayerControllerB? sender = null;
                foreach (var p in round.allPlayerScripts)
                {
                    if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
                }
                if (sender == null || !sender.isPlayerControlled) { LogRefused(act, "sender missing", -1f, 0f); return; }
                if (!InReach(sender, out float dist, out float limit)) { LogRefused(act, "out of reach", dist, limit); return; }
                Goo?.NoteFed();
                Goo?.WakeNap(WakeReason.Feed);
                var cfg = GoodForBusinessPlugin.ModConfig;
                var goo = Goo;
                int hpBefore = goo != null ? goo.enemyHP : 0;
                int step = MedicBites.HealthStep(SlimeHealth.ForStage(SlimeHealth.Parse(Configuration.SessionSettings.Get(cfg.GrownSlimeHealthPerSizeStage)), 0), Configuration.SessionSettings.Get(cfg.MedicBiteSteps));
                var verdict = MedicBites.Check(SlimeKind, Grown.Value && goo != null, hpBefore, step, sender.health, MedicBites.MaxPlayerHealth, sender.isPlayerDead);
                if (verdict != BiteVerdict.Ok) { LogRefused(act, "verdict " + verdict, dist, limit); return; }

                _nextBite = Time.time + 0.5f;
                goo!.SetHealth(hpBefore - step);
                int heal = cfg.MedicBiteHeal.Value;
                if (ModLog.DebugOn)
                    ModLog.Debug($"Medic bite heals {heal}, slime health {hpBefore} -> {goo.enemyHP} / {goo.FullHealthNow}.");
                int healthBefore = sender.health;
                BitClientRpc((int)sender.playerClientId, heal);
                goo.NotePlayerTripBite(sender, healthBefore, MedicBites.HealedHealth(healthBefore, heal));
                Goo?.Celebrate(DanceReason.MedicBite);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.BiteServerRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. Heals the player and plays the bite sound.</summary>
        [ClientRpc]
        public void BitClientRpc(int playerIndex, int heal)
        {
            try
            {
                var round = StartOfRound.Instance;
                if (round != null && playerIndex >= 0 && playerIndex < round.allPlayerScripts.Length)
                {
                    var player = round.allPlayerScripts[playerIndex];
                    if (player != null)
                    {
                        player.health = MedicBites.HealedHealth(player.health, heal);
                        var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                        if (player == local)
                        {
                            if (player.health >= 20 && player.criticallyInjured)
                            {
                                player.MakeCriticallyInjured(false);
                                player.bleedingHeavily = false;
                            }
                            if (HUDManager.Instance != null) HUDManager.Instance.UpdateHealthUI(player.health, false);
                        }
                    }
                }
                BittenEvent?.Invoke();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.BitClientRpc", faultEx);
            }
        }

        /// <summary>
        /// Host only. Feeds scrap value. A hurt grown slime heals first when <paramref name="heals"/> is set,
        /// and only the rest counts toward growth. Returns true when the slime grew on this feed.
        /// </summary>
        internal bool ApplyFed(int value, string note, bool heals, string source = "")
        {
            int rest = value, healed = 0;
            if (heals && Goo != null && Grown.Value)
            {
                (healed, rest) = SlimeHealth.FeedSplit(Goo.enemyHP, Goo.FullHealthNow, value);
                if (healed > 0) Goo.SetHealth(Goo.enemyHP + healed);
            }
            Fed.Value = Growth.AddFed(Fed.Value, rest);
            LifetimeFed = DeadSlimeRules.Add(LifetimeFed, value);
            bool grewNow = !Grown.Value && Growth.IsGrown(Fed.Value, Cost.Value);
            if (grewNow) Grown.Value = true;
            int gained = Goo != null ? Goo.SetStageFromFed() : 0;
            ModLog.Debug($"Slime fed {value}{source}{note}{(healed > 0 ? $", healed {healed}" : "")}, now {Fed.Value} / {Cost.Value}{(grewNow ? " (grown)" : "")}{(gained > 0 ? $" (size stage {Goo!.SizeStage.Value})" : "")}.");
            return grewNow || gained > 0 || healed > 0;
        }

        /// <summary>Why the test hotkey would skip this slime. None means it can grow.</summary>
        public TestHotkeys.GrowSkip GrowSkipReason()
            => !IsServer || !IsSpawned
                ? TestHotkeys.GrowSkip.NotSpawned
                : Goo != null && Grown.Value && SlimeKind != SlimeType.None && !SizeStages.IsMaxStage(Goo.SizeStage.Value, SizeConfig.Costs)
                    ? TestHotkeys.GrowSkip.None
                    : TestHotkeys.SkipReason(true, SlimeKind, Grown.Value);

        /// <summary>Host only. Test hotkey. Feeds exactly the cost left. Returns false when the slime does not grow.</summary>
        public bool GrowOneStage()
        {
            if (GrowSkipReason() != TestHotkeys.GrowSkip.None) return false;
            int need = Goo != null && Grown.Value
                ? (int)System.Math.Min(int.MaxValue, SizeStages.NextThreshold(Goo.SizeStage.Value, Cost.Value, SizeConfig.CostsFor(SlimeKind)) - Fed.Value)
                : TestHotkeys.FeedToGrow(Fed.Value, Cost.Value);
            _ignoreGate = true;
            bool grewNow = ApplyFed(System.Math.Max(1, need), "", false);
            FedClientRpc(-1, default, grewNow, 0, "test", FeedTipRules.None);
            return true;
        }

        /// <summary>Runs on every peer. Starts the eat show, removes the item from the holder's slot and plays the sounds.</summary>
        [ClientRpc]
        public void FedClientRpc(int playerIndex, NetworkObjectReference itemRef, bool grewNow, int amount, string itemName, int tip)
        {
            try
            {
                var round = StartOfRound.Instance;
                GrabbableObject? item = null;
                if (round != null && itemRef.TryGet(out var itemObj) && playerIndex >= 0 && playerIndex < round.allPlayerScripts.Length)
                    item = itemObj.GetComponent<GrabbableObject>();
                // The show copies the item while it is still in the hand. It never changes feed state.
                try { GetComponent<BabySlime>()?.ShowEat(item, grewNow); }
                catch (System.Exception e) { ModLog.WarnEvery($"Eat show failed: {e.Message}"); }
                if (item != null) HeldItems.RemoveFromHolder(round!.allPlayerScripts[playerIndex], item);
                var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                bool feederIsLocal = round != null && local != null && playerIndex >= 0 && playerIndex < round.allPlayerScripts.Length && round.allPlayerScripts[playerIndex] == local;
                var tipToShow = FeedTipRules.ToShow(tip, feederIsLocal);
                if (tipToShow.HasValue) FirstTips.Show(tipToShow.Value);
                FedEvent?.Invoke(grewNow);
                GoodForBusinessAPI.RaiseFed(gameObject, itemName, amount);
                if (grewNow) GoodForBusinessAPI.RaiseGrew(gameObject, Goo != null ? 1 + Goo.SizeStage.Value : 1);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.FedClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. A slime eats from a giant Medic: the eat show and sound, and a goo blob when it bites from range.</summary>
        [ClientRpc]
        public void MedicMealClientRpc(NetworkObjectReference medic, bool ranged)
        {
            try
            {
                try { GetComponent<BabySlime>()?.ShowEat(null, false); }
                catch (System.Exception e) { ModLog.WarnEvery($"Medic meal show failed: {e.Message}"); }
                if (ranged && medic.TryGet(out var obj)) MedicGooStrand.Show(obj.transform, transform);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.MedicMealClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. Tosses a spat-out item from the slime to its landing spot, with the given scrap value.</summary>
        /// <summary>Runs on every peer. A lucky feed added chips to a recent bag: show the new value and play the spit sound.</summary>
        [ClientRpc]
        public void LuckyChipsAddedClientRpc(NetworkObjectReference bag, int newValue)
        {
            try
            {
                try
                {
                    if (bag.TryGet(out var obj))
                    {
                        var grab = obj.GetComponent<GrabbableObject>();
                        if (grab != null) { if (!IsServer) { grab.SetScrapValue(newValue); EnsureChipScan(grab, newValue); } }
                    }
                    PlaySpitSound();
                }
                catch (System.Exception e) { ModLog.WarnEvery($"Lucky chips update failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.LuckyChipsAddedClientRpc", faultEx);
            }
        }

        [ClientRpc]
        public void SpitItemClientRpc(NetworkObjectReference itemRef, Vector3 startLocal, Vector3 landingLocal, bool aboard, int scrapValue, bool happy, float peak, bool credit)
        {
            try
            {
                if (!itemRef.TryGet(out var obj)) return;
                var item = obj.GetComponent<GrabbableObject>();
                if (item == null) return;
                // A spawned item keeps isInFactory at its default (true). Set it by place, so scanners and the sell logic see an outside item as outside.
                item.isInFactory = !aboard && (GetComponent<BusinessGooAI>()?.InFacility ?? false);
                if (happy) PlaySpitSound();
                // An item spat onto the ship floor counts as scrap in the ship, as a Porter's cargo does.
                if (credit) { item.SetScrapValue(scrapValue); PorterShipCredit.Credit(item); }
                StartCoroutine(TossItem(item, startLocal, landingLocal, aboard, scrapValue, happy ? GetComponent<BabySlime>() : null, peak));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.SpitItemClientRpc", faultEx);
            }
        }

        /// <summary>
        /// Runs on every peer. A too-big slime spits a carried item into the ship. The item leaves the hold, the ship counts it
        /// (before the toss starts, as the toss sets the ship flags), and it arcs from the mouth to a spot on the ship floor.
        /// </summary>
        [ClientRpc]
        public void SpitCargoClientRpc(NetworkObjectReference itemRef, Vector3 startLocal, Vector3 landingLocal, float peak)
        {
            try
            {
                try
                {
                    if (!itemRef.TryGet(out var obj)) return;
                    var item = obj.GetComponent<GrabbableObject>();
                    if (item == null) return;
                    if (Goo != null) Goo.Unpack(item);
                    item.parentObject = null;
                    try { item.DiscardItemFromEnemy(); } catch (System.Exception) { /* a Scavenger hold never called GrabItemFromEnemy */ }
                    item.isHeldByEnemy = false;
                    item.EnablePhysics(true);
                    PlaySpitSound();
                    PorterShipCredit.Credit(item);
                    StartCoroutine(TossItem(item, startLocal, landingLocal, true, item.scrapValue, null, peak));
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Spit cargo failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.SpitCargoClientRpc", faultEx);
            }
        }

        /// <summary>
        /// Runs on every peer. The throw: the slime squashes for <paramref name="windUp"/> seconds, then the thing leaves it on a short arc
        /// and lands on a spot on the ship floor. The same spit sound, ship credit and item flags as any delivery.
        /// </summary>
        [ClientRpc]
        public void ThrowCargoClientRpc(NetworkObjectReference itemRef, Vector3 startLocal, Vector3 landingLocal, float peak, float windUp)
        {
            try
            {
                try
                {
                    if (!itemRef.TryGet(out var obj)) return;
                    var item = obj.GetComponent<GrabbableObject>();
                    if (item == null) return;
                    var squash = GetComponent<BabySlime>();
                    if (squash != null) squash.StartBounce(1f);
                    StartCoroutine(ThrowAfterWindUp(item, startLocal, landingLocal, peak, windUp));
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Throw cargo failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.ThrowCargoClientRpc", faultEx);
            }
        }

        private System.Collections.IEnumerator ThrowAfterWindUp(GrabbableObject item, Vector3 startLocal, Vector3 landingLocal, float peak, float windUp)
        {
            if (windUp > 0f) yield return new WaitForSeconds(windUp);
            if (item == null) yield break;
            try
            {
                if (Goo != null) Goo.Unpack(item);
                item.parentObject = null;
                try { item.DiscardItemFromEnemy(); } catch (System.Exception) { /* a Scavenger hold never called GrabItemFromEnemy */ }
                item.isHeldByEnemy = false;
                item.EnablePhysics(true);
                PlaySpitSound();
                PorterShipCredit.Credit(item);
                StartCoroutine(TossItem(item, startLocal, landingLocal, true, item.scrapValue, null, peak));
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Throw cargo failed: {e.Message}");
            }
        }

        /// <summary>Runs on every peer. A too-big slime spits a crewmate body into the ship. The body gets no arc.</summary>
        [ClientRpc]
        public void SpitBodyClientRpc(int playerId, Vector3 landingLocal)
        {
            try
            {
                try
                {
                    PlaySpitSound();
                    SlimeCarry.DropBody(playerId, landingLocal, true);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Spit body failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.SpitBodyClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. A Scavenger Slime takes or puts down an item. A take may first pull the item to a point.</summary>
        [ClientRpc]
        public void CarryItemClientRpc(NetworkObjectReference itemRef, bool take, Vector3 spot, bool aboardOrPull, ClientRpcParams rpcParams = default)
        {
            try
            {
                _ = rpcParams; // read by the generated RPC code: targets one client
                try
                {
                    if (!itemRef.TryGet(out var obj)) return;
                    var item = obj.GetComponent<GrabbableObject>();
                    if (item == null) return;
                    if (take) SlimeCarry.TakeItem(transform, item, aboardOrPull, spot);
                    else
                    {
                        SlimeCarry.DropItem(item, spot, aboardOrPull);
                        var goo = GetComponent<BusinessGooAI>();
                        if (goo != null && !aboardOrPull) item.isInFactory = goo.InFacility;
                    }
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Carry item failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.CarryItemClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. A Scavenger Slime takes or puts down a player body.</summary>
        [ClientRpc]
        public void CarryBodyClientRpc(int playerId, bool take, Vector3 spot, bool aboardOrPull, ClientRpcParams rpcParams = default)
        {
            try
            {
                _ = rpcParams; // read by the generated RPC code: targets one client
                try
                {
                    if (take) SlimeCarry.TakeBody(transform, playerId, aboardOrPull, spot);
                    else SlimeCarry.DropBody(playerId, spot, aboardOrPull);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Carry body failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.CarryBodyClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. Shows or pulls back the Scavenger tendril toward a point.</summary>
        [ClientRpc]
        public void TendrilClientRpc(Vector3 worldTarget, bool on)
        {
            try
            {
                try { ScavengerTendril.Show(transform, worldTarget, on); }
                catch (System.Exception e) { ModLog.WarnEvery($"Tendril failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.TendrilClientRpc", faultEx);
            }
        }

        /// <summary>Runs on one late joiner. A door a Scout unlocked shows unlocked and open. Vanilla does not resend lock state.</summary>
        [ClientRpc]
        public void ScoutDoorClientRpc(NetworkBehaviourReference doorRef, ClientRpcParams rpcParams = default)
        {
            try
            {
                _ = rpcParams; // read by the generated RPC code: targets one client
                if (IsServer) return;
                if (!doorRef.TryGet(out var b) || !(b is DoorLock door)) return;
                if (door.isLocked) door.UnlockDoor();
                door.SetDoorAsOpen(true);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.ScoutDoorClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. Makes a casino chip bag vanish at value 0, as one bought at the ATM does. Makes sure a scan shows it.</summary>
        [ClientRpc]
        public void CasinoChipClientRpc(NetworkObjectReference itemRef, int value, ClientRpcParams rpcParams = default)
        {
            try
            {
                _ = rpcParams; // read by the generated RPC code: targets one client
                if (IsServer && !IsHost) return;
                if (!itemRef.TryGet(out var obj)) return;
                var grab = obj.GetComponent<GrabbableObject>();
                Compat.LethalCasino.MarkChip(grab);
                if (!IsServer) EnsureChipScan(grab, value);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.CasinoChipClientRpc", faultEx);
            }
        }

        /// <summary>Gives the chip bag a scan node when its prefab has none (scrap type, shows the value). Logged once.</summary>
        private static bool _scanLogged;
        internal static void EnsureChipScan(GrabbableObject? grab, int value)
        {
            if (grab == null) return;
            bool had = grab.GetComponentInChildren<ScanNodeProperties>(true) != null;
            if (!had)
            {
                var go = new GameObject("ScanNode");
                go.transform.SetParent(grab.transform, false);
                int layer = LayerMask.NameToLayer("ScanNode");
                go.layer = layer >= 0 ? layer : 22;
                var col = go.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = Vector3.one * 0.5f;
                var scan = go.AddComponent<ScanNodeProperties>();
                scan.headerText = "Casino Chips";
                scan.subText = "";
                scan.nodeType = 2; // scrap: the game shows "Value: $N"
                scan.creatureScanID = -1;
                scan.minRange = 1;
                scan.maxRange = 12;
                scan.scrapValue = value;
            }
            if (!_scanLogged) { _scanLogged = true; ModLog.Debug($"Casino Slime: the chips bag {(had ? "already has" : "had no; added")} a scan node."); }
        }

        /// <summary>Runs on every peer. Tells the crew where the Casino Slime left the chips bag.</summary>
        [ClientRpc]
        public void CasinoChipTipClientRpc(int rule)
        {
            try
            {
                if (IsServer && !IsHost) return;
                ModTips.Show("Casino chips", CasinoChipSpot.TipText((ChipSpotRule)rule));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.CasinoChipTipClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. Puts an item at a world point and lets it rest there (the host moved a chips bag found under the surface).</summary>
        [ClientRpc]
        public void PlaceItemClientRpc(NetworkObjectReference itemRef, Vector3 pos)
        {
            try
            {
                if (!itemRef.TryGet(out var obj)) return;
                var item = obj.GetComponent<GrabbableObject>();
                if (item == null || item.isHeld || item.isHeldByEnemy) return;
                item.transform.position = pos;
                item.targetFloorPosition = item.transform.localPosition;
                item.startFallingPosition = item.transform.localPosition;
                item.fallTime = 1f;
                item.reachedFloorTarget = true;
                item.hasHitGround = true;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.PlaceItemClientRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. A spider is pulled into the slime and shrinks. The host kills it when the show ends.</summary>
        [ClientRpc]
        public void EatSpiderClientRpc(NetworkObjectReference enemyRef)
        {
            try
            {
                if (!enemyRef.TryGet(out var obj)) return;
                PlaySpitSound();
                try { GetComponent<BabySlime>()?.ShowMonsterEat(obj.gameObject); }
                catch (System.Exception e) { ModLog.WarnEvery($"Monster eat show failed: {e.Message}"); }
                StartCoroutine(PullIn(obj.gameObject));
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.EatSpiderClientRpc", faultEx);
            }
        }

        private System.Collections.IEnumerator PullIn(GameObject victim)
        {
            if (victim == null) yield break;
            var ai = victim.GetComponent<EnemyAI>();
            if (ai != null) ai.enabled = false;
            var agent = victim.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            foreach (var nt in victim.GetComponents<Unity.Netcode.Components.NetworkTransform>()) nt.enabled = false;
            var from = victim.transform.position;
            var startScale = victim.transform.localScale;
            var mouth = GetComponent<BabySlime>();
            float seconds = RescueRules.EatShowSeconds;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (victim == null) yield break;
                float k = t / seconds;
                var centre = mouth != null ? mouth.MouthWorld : transform.position + Vector3.up * 0.4f;
                victim.transform.position = Vector3.Lerp(from, centre, k * k);
                victim.transform.localScale = startScale * Mathf.Max(0f, 1f - k);
                yield return null;
            }
            if (victim != null) victim.transform.localScale = Vector3.zero;
        }

        private static AudioClip? _bloop;
        private AudioSource? _spitAudio;

        /// <summary>Every peer: a short bloop plus the Hygrodere jiggle, in 3D from the slime.</summary>
        private float _lastSpitSound = float.NegativeInfinity;

        /// <summary>The host's current emotion for this slime.</summary>
        internal SlimeEmotion HostEmotion => _emotions.Current(Time.time);

        /// <summary>The slime sound for a happy dance. At most once every 10 seconds per slime.</summary>
        internal void PlayCelebrateSound()
        {
            if (Celebration.SoundDue(Time.time, _lastSpitSound)) PlaySpitSound();
        }

        private static AudioClip? _noRecipe;

        /// <summary>Runs on every peer. The short "no" sound of a Cooking Slime that found no recipe.</summary>
        [ClientRpc]
        public void CookRefusedClientRpc()
        {
            try
            {
                PlayNoSound();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.CookRefusedClientRpc", faultEx);
            }
        }

        private float _nextRefuse;

        /// <summary>A player pressed the prompt on a refused item. The host checks it and tells every peer to shake the head. No state changes.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void RefuseServerRpc(NetworkObjectReference itemRef, ServerRpcParams rpcParams = default)
        {
            try
            {
                var round = StartOfRound.Instance;
                bool dbg = ModLog.DebugOn;
                void Skip(string why) { if (dbg) ModLog.Debug($"Refuse rejected on host: {why}"); }
                if (round == null) { Skip("no round"); return; }
                if (IsCaptured) { Skip("captured"); return; }
                if (Time.time < _nextRefuse) { Skip("cooldown"); return; }
                if (!itemRef.TryGet(out var itemObj)) { Skip("no item"); return; }
                var item = itemObj.GetComponent<GrabbableObject>();
                if (item == null) { Skip("not an item"); return; }
                PlayerControllerB? sender = null;
                foreach (var p in round.allPlayerScripts)
                    if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
                if (sender == null || !sender.isPlayerControlled || sender.isPlayerDead) { Skip("no sender"); return; }
                if (sender.currentlyHeldObjectServer != item) { Skip("item not held"); return; }
                if (HandStates.HostBusy(sender, item) != HandBusy.None) { Skip("hand busy"); return; }
                if (!InReach(sender, out float dist, out float limit)) { LogRefused("Refuse", "out of reach", dist, limit); return; }
                var verdict = CheckFeed(item, out _);
                bool cook = CookAccepts(item, true);
                if (cook) verdict = CookBusy.Value ? FeedVerdict.AlreadyGrown : FeedVerdict.Ok;
                bool babyInHand = item is BabySlimeItem;
                var reason = RefusePress.Decide(true, false, verdict, babyInHand, false, false);
                var slime = GetComponent<BabySlime>();
                string name = item.itemProperties != null ? item.itemProperties.itemName : item.name;
                if (reason != RefuseIgnore.None)
                {
                    if (dbg) ModLog.Debug("Refuse rejected on host: " + RefusePress.IgnoredLine(SlimeKind.ToString(), slime != null ? slime.Form : SlimeForm.Grown, name, reason));
                    return;
                }
                if (dbg) ModLog.Debug(RefusePress.ShownLine(SlimeKind.ToString(), slime != null ? slime.Form : SlimeForm.Grown, name, verdict));
                _nextRefuse = Time.time + 1f;
                RefusedClientRpc();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.RefuseServerRpc", faultEx);
            }
        }

        /// <summary>Runs on every peer. The slime shakes its head once. The item stays in the hand.</summary>
        [ClientRpc]
        public void RefusedClientRpc()
        {
            try
            {
                try { GetComponent<BabySlime>()?.ShowRefuse(); }
                catch (System.Exception e) { ModLog.WarnEvery($"Refuse show failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.RefusedClientRpc", faultEx);
            }
        }

        /// <summary>The short two-note "no" clip, in 3D from the slime. A local sound only.</summary>
        internal void PlayNoSound()
        {
            try
            {
                EnsureSpitAudio();
                if (_spitAudio == null) return;
                if (_noRecipe == null)
                {
                    var data = NoRecipeSound.Samples();
                    _noRecipe = AudioClip.Create("GfbNoRecipe", data.Length, 1, NoRecipeSound.SampleRate, false);
                    _noRecipe.SetData(data, 0);
                }
                _spitAudio.PlayOneShot(_noRecipe, NoRecipeSound.Volume);
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"No-recipe sound failed: {e.Message}");
            }
        }

        // ---- Casino reactions (host decides, every peer shows) ----

        private static readonly AudioClip?[] CasinoChimes = new AudioClip?[4];

        /// <summary>
        /// Host only. A casino game event reaches this slime. The face is set here and goes out with the NetworkVariable. The dance, the lean
        /// and the chime go out by one RPC, so every player sees the same reaction. Delay is the small random wait of this slime.
        /// </summary>
        internal void HostCasinoReact(CasinoReact react, Vector3 point, float delay, int step = 0)
        {
            if (!IsServer || !IsSpawned || react == CasinoReact.None) return;
            if (delay > 0.01f) StartCoroutine(CasinoLater(react, point, delay, step));
            else ApplyCasino(react, point, step);
        }

        private System.Collections.IEnumerator CasinoLater(CasinoReact react, Vector3 point, float delay, int step)
        {
            yield return new WaitForSeconds(delay);
            if (this != null && IsSpawned) ApplyCasino(react, point, step);
        }

        private float _lastWatchLog = -100f;

        /// <summary>Host. Until this time a win dance or loss flinch plays, and the slime stays on its spot.</summary>
        internal float CasinoReactUntil;

        private void ApplyCasino(CasinoReact react, Vector3 point, int step)
        {
            float seconds = CasinoReaction.Seconds(react);
            if (CasinoReaction.IsWin(react) || CasinoReaction.IsLoss(react)) CasinoReactUntil = Time.time + seconds;
            if (react == CasinoReact.Watch) seconds = 1.2f; // refreshed while the game runs
            if (CasinoReaction.IsWin(react))
            {
                _emotions.Clear(SlimeEmotion.Watching);
                HoldHappy(seconds);
            }
            else if (CasinoReaction.IsLoss(react))
            {
                _emotions.Clear(SlimeEmotion.Watching);
                _emotions.Set(SlimeEmotion.Scared, Time.time, seconds);
            }
            else _emotions.Set(SlimeEmotion.Watching, Time.time, seconds);
            PublishEmotion();
            // A grown slime tells the API about its jackpot dance. It goes first: its dance RPC would overwrite the casino dance style.
            if (react == CasinoReact.Jackpot) Goo?.Celebrate(DanceReason.CasinoJackpot, CasinoReaction.JackpotSeconds);
            if (react == CasinoReact.Watch)
            {
                if (Time.time - _lastWatchLog > 5f && ModLog.DebugOn) ModLog.Debug($"Casino Slime starts to watch a game at {point}.");
                _lastWatchLog = Time.time;
            }
            CasinoReactClientRpc((int)react, seconds, point, step);
        }

        /// <summary>Host only. Face a point for a while, with no reaction. A visiting slime faces its game.</summary>
        internal void HostCasinoFace(Vector3 point, float seconds)
        {
            if (!IsServer || !IsSpawned) return;
            CasinoReactClientRpc((int)CasinoReact.None, seconds, point, 0);
        }

        /// <summary>Runs on every peer. The dance or lean, the chime and the facing of one casino reaction.</summary>
        [ClientRpc]
        internal void CasinoReactClientRpc(int react, float seconds, Vector3 point, int step)
        {
            try
            {
                try
                {
                    var r = (CasinoReact)react;
                    GetComponent<BabySlime>()?.ShowCasino(r, seconds, point, step);
                    int level = CasinoReaction.ChimeLevel(r);
                    if (level > 0) PlayCasinoChime(level);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery($"Casino reaction show failed: {e.Message}");
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.CasinoReactClientRpc", faultEx);
            }
        }

        private void PlayCasinoChime(int level)
        {
            EnsureSpitAudio();
            if (_spitAudio == null) return;
            level = Mathf.Clamp(level, 1, 3);
            var clip = CasinoChimes[level];
            if (clip == null)
            {
                var data = CasinoChime.Samples(level);
                clip = AudioClip.Create("GfbCasinoChime" + level, data.Length, 1, CasinoChime.SampleRate, false);
                clip.SetData(data, 0);
                CasinoChimes[level] = clip;
            }
            _spitAudio.PlayOneShot(clip, CasinoChime.Volume);
        }

        private void EnsureSpitAudio()
        {
            if (_spitAudio != null) return;
            var go = new GameObject("SpitSFX");
            go.transform.SetParent(transform, false);
            _spitAudio = go.AddComponent<AudioSource>();
            _spitAudio.playOnAwake = false;
            _spitAudio.spatialBlend = 1f;
            _spitAudio.rolloffMode = AudioRolloffMode.Linear;
            _spitAudio.minDistance = 2f;
            _spitAudio.maxDistance = 18f;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null)
                _spitAudio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
        }

        /// <summary>Host only. The slime calls as it sets off for a Snare Flea and again as it arrives, so a blinded player hears help come.</summary>
        internal void FleaCall()
        {
            if (!IsServer || !IsSpawned) return;
            HoldHappy(1.5f);
            FleaCallClientRpc();
        }

        [ClientRpc]
        private void FleaCallClientRpc()
        {
            try
            {
                try { PlaySpitSound(); }
                catch (System.Exception e) { ModLog.WarnEvery($"Flea call sound failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeNetworkSync.FleaCallClientRpc", faultEx);
            }
        }

        private void PlaySpitSound()
        {
            _lastSpitSound = Time.time;
            try
            {
                EnsureSpitAudio();
                if (_spitAudio == null) return;
                if (_bloop == null)
                {
                    var data = SpitBloop.Samples();
                    _bloop = AudioClip.Create("GfbSpitBloop", data.Length, 1, SpitBloop.SampleRate, false);
                    _bloop.SetData(data, 0);
                }
                _spitAudio.PlayOneShot(_bloop, SpitBloop.Volume);
                var jiggle = FindJiggleClip();
                if (jiggle != null) _spitAudio.PlayOneShot(jiggle, 0.6f);
                if (ModLog.DebugOn)
                    ModLog.Debug($"Equipment Slime spit sound at {transform.position}.");
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Spit sound failed: {e.Message}");
            }
        }

        private static AudioClip? _jiggle;

        private static AudioClip? FindJiggleClip()
        {
            if (_jiggle != null) return _jiggle;
            var round = StartOfRound.Instance;
            if (round?.levels == null) return null;
            foreach (var level in round.levels)
            {
                if (level?.Enemies == null) continue;
                foreach (var e in level.Enemies)
                {
                    var blob = e?.enemyType?.enemyPrefab != null ? e.enemyType.enemyPrefab.GetComponent<BlobAI>() : null;
                    if (blob == null) continue;
                    _jiggle = blob.jiggleSFX != null ? blob.jiggleSFX : blob.hitSlimeSFX;
                    if (_jiggle != null) return _jiggle;
                }
            }
            return null;
        }

        /// <summary>Runs on every peer. A Porter drops an item it carried: it arcs from where it is to the landing spot.</summary>
        internal void TossCarried(GrabbableObject item, Vector3 landingLocal, bool aboard)
        {
            var round = StartOfRound.Instance;
            Transform? parent = aboard
                ? (round != null ? round.elevatorTransform : null)
                : (RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null);
            var start = item.transform.position;
            var startLocal = parent != null ? parent.InverseTransformPoint(start) : start;
            StartCoroutine(TossItem(item, startLocal, landingLocal, aboard, item.scrapValue, null));
        }

        /// <summary>
        /// A spat item whose target hangs over air falls to the floor below with the game's own fall (the same floor on every peer).
        /// True when the fall started; false when the target is already on the floor.
        /// </summary>
        private static bool TrySettleToGround(GrabbableObject item, Transform? parent, Vector3 targetLocal)
        {
            try
            {
                var world = parent != null ? parent.TransformPoint(targetLocal) : targetLocal;
                var floor = item.GetItemFloorPosition(world);
                var floorLocal = parent != null ? parent.InverseTransformPoint(floor) : floor;
                if (targetLocal.y - floorLocal.y <= 0.4f) return false;
                item.transform.localPosition = targetLocal;
                item.startFallingPosition = targetLocal;
                item.targetFloorPosition = floorLocal;
                item.fallTime = 0f;
                item.reachedFloorTarget = false;
                item.hasHitGround = false;
                return true;
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Spit fall to the ground failed: {e.Message}");
                return false;
            }
        }

        private static System.Collections.IEnumerator TossItem(GrabbableObject item, Vector3 startLocal, Vector3 landingLocal, bool aboard, int scrapValue, BabySlime? dancer, float peakOverride = 0f)
        {
            // Wait a frame so GrabbableObject.Start has run on this peer and cannot override the toss.
            yield return null;
            if (item == null) yield break;
            var round = StartOfRound.Instance;
            Transform? parent = aboard
                ? (round != null ? round.elevatorTransform : null)
                : (RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null);
            if (parent != null) item.transform.SetParent(parent, false);
            item.transform.localPosition = startLocal;
            item.isInElevator = aboard;
            item.isInShipRoom = aboard;
            item.startFallingPosition = startLocal;
            float offset = item.itemProperties != null ? item.itemProperties.verticalOffset : 0f;
            var target = landingLocal + Vector3.up * offset;
            item.SetScrapValue(scrapValue);

            float dist = Vector3.Distance(startLocal, landingLocal);
            float dur = SpitArc.Duration(dist);
            float peak = peakOverride > 0f ? peakOverride : SpitArc.Peak(dist, 1f);
            float t = 0f;
            bool grabbed = false;
            while (t < dur)
            {
                if (item == null) yield break;
                if (item.isHeld || item.isHeldByEnemy) { grabbed = true; break; }
                float u = t / dur;
                var pos = Vector3.Lerp(startLocal, target, u) + Vector3.up * HopArc.Height(u, peak);
                // Hold off the vanilla fall so its Update cannot snap the item.
                item.fallTime = 1f;
                item.reachedFloorTarget = true;
                item.hasHitGround = true;
                item.targetFloorPosition = pos;
                item.transform.localPosition = pos;
                t += Time.deltaTime;
                yield return null;
            }
            if (item == null || grabbed) yield break;
            if (!aboard && TrySettleToGround(item, parent, target)) yield break; // over air: the game's own fall brings it down
            item.targetFloorPosition = target;
            item.startFallingPosition = target;
            item.transform.localPosition = target;
            item.fallTime = 1f;
            item.reachedFloorTarget = true;
            item.hasHitGround = true;
            try
            {
                item.PlayDropSFX();
                item.OnHitGround();
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Spit drop sound failed: {e.Message}");
            }
            if (dancer != null)
            {
                dancer.StartDance(SlimeDance.Seconds);
                GoodForBusinessAPI.RaiseHappyDance(dancer.gameObject, GoodForBusinessAPI.ToApi(dancer.GetComponent<SlimeNetworkSync>().SlimeKind), GoodForBusinessAPI.DanceReason.ItemMade);
            }
        }
    }
}
