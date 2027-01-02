using GameNetcodeStuff;
using GoodForBusiness.Bees;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Cosmetic part of the baby slime. Runs on every peer. It builds the look under a child pivot,
    /// turns the pivot to the nearest player and bobs it while the slime rests. It never moves the item root,
    /// because vanilla owns the item position. A held slime sits still in the hand.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class BabySlime : MonoBehaviour
    {
        private SlimeNetworkSync? _sync;
        private SlimeHopper? _hopper;
        private Vector3 _bodyScaleBase = Vector3.one;
        private BabySlimeItem? _item;
        private Transform? _pivot;
        private Transform? _body;
        private BoxCollider? _grab;
        private BoxCollider? _hitBox;
        private Collider? _feedCol;

        /// <summary>Metres from a world point to the surface of the feed prompt box. -1 when there is no box. Used by the host to judge reach.</summary>
        internal float ReachDistance(Vector3 worldPoint)
        {
            var box = _feedCol as BoxCollider;
            if (box == null || _trigger == null) return -1f;
            var t = _trigger.transform;
            var ls = t.lossyScale;
            var local = t.InverseTransformPoint(worldPoint) - box.center;
            return InteractReach.BoxDistance(local.x * ls.x, local.y * ls.y, local.z * ls.z,
                box.size.x * 0.5f * Mathf.Abs(ls.x), box.size.y * 0.5f * Mathf.Abs(ls.y), box.size.z * 0.5f * Mathf.Abs(ls.z));
        }
        private Renderer? _bodyRenderer;
        internal Renderer? BodyRenderer => _bodyRenderer;
        private int _shownEmotion;
        private Vector3 _bodyBase;
        private Quaternion _bodyRotBase = Quaternion.identity;
        private Quaternion _bodyRotPose = Quaternion.identity; // the body rotation the shake and dance want, before the orbit tumble
        private float _tumbleWeight;
        private bool _tumbleApplied, _tumbleWanted;
        private ulong _tumbleId = ulong.MaxValue;
        private TumbleSpec _tumbleSpec;
        private bool _built;
        private float _phase;
        private InteractTrigger? _trigger;
        private ScanNodeProperties? _scan;
        private BeeLoverAbility? _bee;
        private AudioSource? _audio;
        private static Sprite? _sharedIcon, _sharedDisabledIcon;
        private static float _sharedIconAt = -100f;
        private bool _iconTried;
        private int? _loggedFeedItem;
        private float _scale = 1f;
        private bool _dying;
        /// <summary>True from the first frame of the death pose.</summary>
        internal bool IsDying => _dying;
        private float _deathStart;
        private float _deathSeconds = 1f;
        private static AudioClip? _eatClip;

        private int CreatureStage => _item == null && _sync != null && _sync.Goo != null ? _sync.Goo.SizeStage.Value : 0;

        /// <summary>The collider scale now. A hop or spawn check uses it as the body size.</summary>
        internal float BodyScale => _physicsScale > 0f ? _physicsScale : _scale;

        private float TargetScale()
        {
            if (_item != null) return BabySizeRules.ItemScale(_sync!.PersonalSize, Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.BabySize), SlimeBody.BabyBoost);
            return SlimeBody.Scale(SizeConfig.StageScale(CreatureStage), _sync!.PersonalSize, _sync.SizeFill);
        }

        private void Start()
        {
            _sync = GetComponent<SlimeNetworkSync>();
            _item = GetComponent<BabySlimeItem>();
            _hopper = GetComponent<SlimeHopper>();
            _grab = GetComponent<BoxCollider>();
            if (_item == null)
            {
                var hit = transform.Find(GooRegistration.HitBoxName);
                _hitBox = hit != null ? hit.GetComponent<BoxCollider>() : null;
            }
            _phase = Random.value * 6.28f;
            _trigger = GetComponentInChildren<InteractTrigger>(true);
            _feedCol = _trigger != null ? _trigger.GetComponent<Collider>() : null;
            _scan = GetComponentInChildren<ScanNodeProperties>(true);
            _bee = GetComponent<BeeLoverAbility>();
            _audio = GetComponent<AudioSource>();
            if (_trigger != null) _trigger.onInteract.AddListener(OnInteract);
            _sync.FedEvent += OnFed;
            _sync.BittenEvent += OnBitten;
        }

        // ---- Napping (every peer) ----
        private bool _napSeen;
        private float _napStart = -100f, _napWake = -100f, _nextNapWakeRpc;
        private NapRules.LookHold _lookHold;
        private WakeShow _wakeShow = WakeShow.None;
        private float _wakeDelay;
        internal bool Napping => _napSeen;
        /// <summary>The pivot of the base this slime rides, or null when it does not ride a stack.</summary>
        private Transform? SeatPivot()
        {
            if (_sync == null || _sync.HoldKind != HoldKind.Friendly || _sync.SeatIndex.Value <= 0) return null;
            var host = _sync.SeatObject;
            return host != null ? host.GetComponent<BabySlime>()?._pivot : null;
        }

        internal SlimeType NapKind => _sync != null ? _sync.SlimeKind : SlimeType.None;
        /// <summary>Top centre of the body, where the Zzz starts.</summary>
        internal Vector3 NapHeadTop { get { if (_bodyRenderer == null) return transform.position + Vector3.up * 0.5f; var b = _bodyRenderer.bounds; return new Vector3(b.center.x, b.max.y, b.center.z); } }
        internal float NapBodyScale => _bodyRenderer != null ? Mathf.Max(0.5f, _bodyRenderer.bounds.size.y) : 1f;
        internal ulong SlimeId => _sync != null ? _sync.NetworkObjectId + 1UL : 0UL;

        /// <summary>Polls the network bool and keeps a local edge. Registers the slime with the sound host while it naps.</summary>
        private void NapEdge()
        {
            bool on = _sync != null && _sync.Napping.Value;
            if (on == _napSeen) return;
            _napSeen = on;
            if (on) { _napStart = Time.time; NapSoundHost.Register(this); }
            else
            {
                _lookHold.Reset();
                _napWake = Time.time;
                NapSoundHost.Unregister(this);
                StartWakeShow();
            }
        }

        /// <summary>The falling edge: read the synced wake kind. A slime that is not drawn or is far from the camera plays none, so it does no face, pose or sound work.</summary>
        private void StartWakeShow()
        {
            _wakeShow = (WakeShow)(_sync != null ? _sync.WakeShow.Value : 0);
            var round = StartOfRound.Instance;
            var cam = round != null && round.activeCamera != null ? round.activeCamera.transform : null;
            float d = cam != null && _bodyRenderer != null ? Vector3.Distance(cam.position, transform.position) : float.MaxValue;
            if (_bodyRenderer == null || !NapWake.Shows(_bodyRenderer.isVisible, d)) _wakeShow = WakeShow.None;
            _wakeDelay = NapWake.DelaySeconds(SlimeId, _wakeShow, false);
            if (_wakeShow == WakeShow.Full && _wakeDelay >= 0f) NapSoundHost.Yawn(this, _wakeDelay);
        }

        /// <summary>Seconds into the show, the delay removed. Negative during the delay.</summary>
        private float WakeAge => Time.time - _napWake - _wakeDelay;

        /// <summary>True while the wake show runs. A scared or hurt face ends a yawn at once; the small stretch goes on under it.</summary>
        private bool WakeShowing()
        {
            if (_wakeShow == WakeShow.None) return false;
            if (_sync != null && NapWake.Cancels((SlimeEmotion)_sync.Emotion.Value) && _wakeShow == WakeShow.Full) _wakeShow = WakeShow.None;
            if (_wakeShow != WakeShow.None && NapWake.Done(_wakeShow, WakeAge)) _wakeShow = WakeShow.None;
            return _wakeShow != WakeShow.None;
        }

        /// <summary>The nap look: Asleep face and pose. Only a face that is already built is used, so a nap never builds a texture.</summary>
        private void NapShowFace()
        {
            if (_sync == null || _bodyRenderer == null) return;
            var face = _napSeen ? WakeFace.Asleep : WakeShowing() ? NapWake.Face(_wakeShow, WakeAge) : WakeFace.Own;
            if (!_napSeen && face != WakeFace.Own && NapWake.Cancels((SlimeEmotion)_sync.Emotion.Value)) face = WakeFace.Own; // the scared face shows at once
            var faceEmotion = face == WakeFace.Yawn ? SlimeEmotion.Yawn : SlimeEmotion.Asleep;
            if (face == WakeFace.Yawn && !SlimeVisualFactory.FaceReady(_sync.SlimeKind, SlimeEmotion.Yawn)) { face = WakeFace.Asleep; faceEmotion = SlimeEmotion.Asleep; }
            bool asleep = face != WakeFace.Own;
            bool ready = asleep && SlimeVisualFactory.FaceReady(_sync.SlimeKind, faceEmotion);
            if (asleep && !ready)
            {
                // The face key can change after Build (eye style, brightness, look). Queue the Asleep face again: it only queues.
                SlimeVisualFactory.PrewarmAsleep(_sync.SlimeKind, BabySlimeRegistration.DonorMaterial);
                if (ModLog.DebugOn && Time.time - _napStart > 2f) ModLog.DebugRepeat("nap|face", "Nap face not ready for " + _sync.SlimeKind, 10);
            }
            int want = ready ? (int)faceEmotion : _sync.Emotion.Value;
            if (want == _shownEmotion && !_shownOpen) return;
            _shownEmotion = want;
            _shownOpen = false;
            SlimeVisualFactory.SetFace(_bodyRenderer, _sync.SlimeKind, (SlimeEmotion)want, false, BabySlimeRegistration.DonorMaterial);
        }

        /// <summary>The short nap update: pose, face and the close look. Skips feed state, facing and the other poses.</summary>
        private void NapUpdate()
        {
            NapShowFace();
            if (_body != null)
            {
                float h = NapPose.Height(Time.time - _napStart, Time.time, NapPose.Phase(SlimeId));
                var floating = _sync != null && _sync.Goo != null && _sync.Goo.IsFloating;
                if (!GoodForBusinessPlugin.ModConfig.SlimeSquish.Value || floating) h = floating ? 1f + (h - 1f) * 0.2f : 1f;
                ApplyPose(BodyPose.Resolve(BodyEffect.Nap, true, h, NoDoor));
            }
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            bool hovering = _trigger != null && local != null && local.hoveringOverTrigger == _trigger;
            if (_lookHold.Step(hovering, Time.deltaTime) && Time.time >= _nextNapWakeRpc)
            {
                _nextNapWakeRpc = Time.time + 1f;
                var round = StartOfRound.Instance;
                var goo = _sync!.Goo;
                if (goo != null && round != null && !NapRules.LookWakesNapper(true, goo.NapOnShip(round))) return;
                _sync.NapWakeServerRpc();
            }
        }

        private void OnDestroy()
        {
            NapSoundHost.Unregister(this);
            if (_dying && _burstMode && !_popped) Pop(); // the slime left before the pop: pop at once
            if (_sync != null) { _sync.FedEvent -= OnFed; _sync.BittenEvent -= OnBitten; }
            DropProxy();
            if (_trigger != null) _trigger.onInteract.RemoveListener(OnInteract);
        }

        /// <summary>The local player pressed the interact key on the slime. Ask the host to feed.</summary>
        private void OnInteract(PlayerControllerB player)
        {
            if (_sync == null || !_sync.IsSpawned) return;
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (player != local || local == null) return;
            if (ClingerLocal.Find(local, out bool flea) && ClingerFeed.SlimeFreeLocal(_sync) && ClingerMeal.SizeOk(_sync.Grown.Value))
            {
                _sync.FeedClingerServerRpc(flea);
                return;
            }
            var held = local.currentlyHeldObjectServer;
            if (HoldingItem(held) && HandStates.LocalBusy(local, held) != HandBusy.None) return;
            if (HoldingItem(held))
            {
                if (_sync.CheckManeater(local, held) == ManeaterVerdict.Ok) { _sync.FeedManeaterServerRpc(held!.NetworkObject); return; }
                if (_sync.CookAccepts(held) || _sync.CheckFeed(held, out _) == FeedVerdict.Ok) _sync.FeedServerRpc(held.NetworkObject);
                return;
            }
            if (BiteVerdictFor(local) == BiteVerdict.Ok) _sync.BiteServerRpc();
        }

        private static bool HoldingItem(GrabbableObject? held)
            => held != null && !(held is BabySlimeItem);

        private BiteVerdict BiteVerdictFor(PlayerControllerB? local)
        {
            if (_sync == null || local == null) return BiteVerdict.Dead;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var goo = _sync.Goo;
            int step = MedicBites.HealthStep(SlimeHealth.ForStage(SlimeHealth.Parse(Configuration.SessionSettings.Get(cfg.GrownSlimeHealthPerSizeStage)), 0), Configuration.SessionSettings.Get(cfg.MedicBiteSteps));
            int hp = goo != null ? (int)Mathf.Floor(goo.Health.Value + 0.001f) : 0;
            return MedicBites.Check(_sync.SlimeKind, _sync.Grown.Value && goo != null, hp, step, local.health, MedicBites.MaxPlayerHealth, local.isPlayerDead);
        }

        // ---- Eat show. A view only: it never touches feed state. ----
        private readonly EatShowState _eat = new EatShowState();
        private EatPose _pose = new EatPose { ItemT = -1f, ItemScale = 1f, Squash = 1f };
        private bool _eatHandled, _eatWasActive, _growSound, _shownOpen;
        private float _eatPrev = float.NegativeInfinity;
        private GameObject? _proxy;
        private Vector3 _proxyFrom, _proxyScale = Vector3.one;
        private Transform? _monster;
        private AudioSource? _eatAudio;
        private AudioSource? _refuseAudio;
        private static AudioClip? _refuseClip;
        private float _nextRefuse;
        private FeedVerdict _lastVerdict = FeedVerdict.NothingHeld;
        private bool _lastBabyInHand, _lastOtherPrompt;
        private static AudioClip? _crunch;

        /// <summary>World point of the mouth. The Rescue eat pulls the monster here.</summary>
        /// <summary>The draw scale of the body (1 for a small slime, more when grown).</summary>
        internal float DrawScale => _scale;

        /// <summary>Live height of the top of the body dome above the slime's feet, in metres. Follows the nap squash, breathing and growth.</summary>
        internal float SeatTopAbove() => _body != null ? _body.TransformPoint(0f, 1f, 0f).y - transform.position.y : StackRules.SeatTop(_scale, 1f);

        internal Vector3 MouthWorld => _body != null ? _body.TransformPoint(SlimeVisualFactory.MouthLocal) : transform.position + Vector3.up * 0.4f;

        private static bool EatingOn => GoodForBusinessPlugin.ModConfig.EatingAnimation.Value;

        /// <summary>Runs on every peer when a slime is fed, before the item leaves the hand. With the animation off, the old sound plays.</summary>
        internal void ShowEat(GrabbableObject? item, bool grewNow)
        {
            if (!EatingOn) return;
            _eatHandled = true;
            if (!_built || _pivot == null || _body == null) { PlayEat(grewNow); return; }
            _eat.Begin(EatKind.Food, Time.time); // a second feed restarts the show; the host already counted both
            _eatPrev = float.NegativeInfinity;
            _growSound |= grewNow;
            _monster = null;
            DropProxy();
            if (item != null)
            {
                _proxy = EatProxy.Snapshot(item);
                if (_proxy != null) { _proxyFrom = _proxy.transform.position; _proxyScale = _proxy.transform.localScale; }
            }
        }

        /// <summary>Runs on every peer when a too-big Rescue Slime starts to eat a monster.</summary>
        internal void ShowMonsterEat(GameObject monster)
        {
            if (!EatingOn || !_built || _pivot == null) return;
            _eat.Begin(EatKind.Monster, Time.time);
            _eatPrev = float.NegativeInfinity;
            _growSound = false;
            _monster = monster != null ? monster.transform : null;
            DropProxy();
        }

        /// <summary>Runs on every peer when a clinging creature was eaten. The pull-in was the show, so the fed event adds none.</summary>
        internal void NoteClingerFed(bool grewNow)
        {
            _eatHandled = EatingOn;
            _growSound |= grewNow && EatingOn;
        }

        /// <summary>Runs on every peer when a slime refuses an item: mouth closed, one head shake.</summary>
        internal void ShowRefuse()
        {
            if (!EatingOn || !_built || _pivot == null || !_eat.TryBeginRefuse(Time.time))
            {
                RefuseLog($"Refuse show skipped: eatingOn={EatingOn} built={_built} pivot={_pivot != null} active={_eat.IsActive(Time.time)}");
                return;
            }
            _eatPrev = float.NegativeInfinity;
        }

        internal SlimeForm Form => _item != null || _sync == null || !_sync.Grown.Value ? SlimeForm.Baby
            : _sync.Goo != null && _sync.Goo.IsTooBig ? SlimeForm.TooBig : SlimeForm.Grown;

        private static void RefuseLog(string line)
        {
            if (ModLog.DebugOn) ModLog.Debug(line);
        }

        /// <summary>The local player pressed interact while looking at this slime. Ask the host to show the refusal.</summary>
        internal void OnRefusePress(PlayerControllerB player)
        {
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            string kind = _sync != null ? _sync.SlimeKind.ToString() : "?";
            var held = local != null ? local.currentlyHeldObjectServer : null;
            string name = held != null && held.itemProperties != null ? held.itemProperties.itemName : "none";
            RefuseIgnore reason;
            if (player != local || local == null) reason = RefuseIgnore.NotLocal;
            else if (_sync == null || !_sync.IsSpawned) reason = RefuseIgnore.NotSpawned;
            else
            {
                bool interactable = _trigger != null && _trigger.interactable;
                reason = RefusePress.Decide(EatingOn, interactable, _lastVerdict, _lastBabyInHand, _lastOtherPrompt,
                    Time.time < _nextRefuse, held != null);
            }
            if (reason != RefuseIgnore.None)
            {
                RefuseLog(RefusePress.IgnoredLine(kind, Form, name, reason));
                return;
            }
            RefuseLog("Refuse requested: " + RefusePress.ShownLine(kind, Form, name, _lastVerdict));
            _nextRefuse = Time.time + 1f;
            _sync!.RefuseServerRpc(held!.NetworkObject);
        }

        private void DropProxy()
        {
            if (_proxy != null) Destroy(_proxy);
            _proxy = null;
        }

        private void TickEat()
        {
            float now = Time.time;
            _pose = _eat.Sample(now);
            foreach (var cue in _eat.Cues(_eatPrev, now)) PlayCue(cue);
            _eatPrev = now;
            if (_eatWasActive && !_pose.Active) EndEat();
            _eatWasActive = _pose.Active;
            UpdateProxy();
        }

        private void EndEat()
        {
            DropProxy();
            _monster = null;
            if (_growSound)
            {
                _growSound = false;
                var clip = HUDManager.Instance?.levelIncreaseSFX;
                var src = EatAudio();
                if (clip != null && src != null) src.PlayOneShot(clip);
            }
        }

        private void UpdateProxy()
        {
            if (_proxy == null) return;
            if (!_pose.Active || _pose.ItemT < 0f || _body == null) { DropProxy(); return; }
            var to = _body.TransformPoint(SlimeVisualFactory.MouthLocal);
            float t = _pose.ItemT;
            var mid = (_proxyFrom + to) * 0.5f + Vector3.up * 0.4f;
            var pos = Vector3.Lerp(Vector3.Lerp(_proxyFrom, mid, t), Vector3.Lerp(mid, to, t), t);
            _proxy.transform.position = pos;
            _proxy.transform.localScale = _proxyScale * Mathf.Max(0.05f, _pose.ItemScale);
        }

        private AudioSource? EatAudio()
        {
            if (_eatAudio != null) return _eatAudio;
            var go = new GameObject("EatSFX");
            go.transform.SetParent(transform, false);
            _eatAudio = go.AddComponent<AudioSource>();
            _eatAudio.playOnAwake = false;
            _eatAudio.spatialBlend = 1f;
            _eatAudio.minDistance = 3f;
            _eatAudio.maxDistance = 30f;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null)
                _eatAudio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
            return _eatAudio;
        }

        private AudioSource? RefuseAudio()
        {
            if (_refuseAudio != null) return _refuseAudio;
            var go = new GameObject("RefuseSFX");
            go.transform.SetParent(transform, false);
            _refuseAudio = go.AddComponent<AudioSource>();
            _refuseAudio.playOnAwake = false;
            _refuseAudio.spatialBlend = 1f;
            _refuseAudio.rolloffMode = AudioRolloffMode.Linear;
            _refuseAudio.minDistance = RefuseNote.MinDistance;
            _refuseAudio.maxDistance = RefuseNote.MaxDistance;
            _refuseAudio.pitch = 1f;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null)
                _refuseAudio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
            return _refuseAudio;
        }

        private void PlayRefuseNote()
        {
            float volume = GoodForBusinessPlugin.ModConfig.RefuseSoundVolume.Value;
            if (volume <= 0f) return;
            var src = RefuseAudio();
            if (src == null) return;
            if (_refuseClip == null)
            {
                var data = RefuseNote.Samples();
                _refuseClip = AudioClip.Create("GfbRefuseNote", data.Length, 1, RefuseNote.SampleRate, false);
                _refuseClip.SetData(data, 0);
            }
            src.PlayOneShot(_refuseClip, Mathf.Clamp01(volume));
        }

        private void PlayCue(EatCue cue)
        {
            try
            {
                if (cue == EatCue.No) { PlayRefuseNote(); return; }
                var src = EatAudio();
                if (src == null) return;
                if (_crunch == null)
                {
                    var data = CrunchSound.Samples();
                    _crunch = AudioClip.Create("GfbCrunch", data.Length, 1, CrunchSound.SampleRate, false);
                    _crunch.SetData(data, 0);
                }
                // A monster chew is louder and lower. A separate source, so the pitch does not change other sounds.
                src.pitch = cue == EatCue.BigChew ? 0.75f : 1f;
                src.PlayOneShot(_crunch, cue == EatCue.BigChew ? 1f : CrunchSound.Volume);
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Eat sound failed: {e.Message}");
            }
        }

        private void OnBitten()
        {
            PlayEat(false);
        }

        private void OnFed(bool grewNow)
        {
            if (_eatHandled) { _eatHandled = false; return; }
            PlayEat(grewNow);
        }

        private void PlayEat(bool grewNow)
        {
            if (_audio == null) return;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null)
                _audio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
            var clip = grewNow ? HUDManager.Instance?.levelIncreaseSFX : FindEatClip();
            if (clip != null) _audio.PlayOneShot(clip);
        }

        /// <summary>A short alarm when a hoarding bug takes the slime. A local sound only, so it draws no monsters.</summary>
        internal void PlayAlarm()
        {
            if (_audio == null) return;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null)
                _audio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
            var clip = FindAlarmClip();
            if (clip == null) return;
            _audio.pitch = Logic.BugLoot.AlarmPitch;
            _audio.PlayOneShot(clip, Logic.BugLoot.AlarmVolume);
        }

        private static AudioClip? _alarmClip;

        private static AudioClip? FindAlarmClip()
        {
            if (_alarmClip != null) return _alarmClip;
            var round = StartOfRound.Instance;
            if (round?.allItemsList?.itemsList != null)
            {
                foreach (var item in round.allItemsList.itemsList)
                {
                    if (item == null || item.itemName != "Rubber Ducky" || item.spawnPrefab == null) continue;
                    var noise = item.spawnPrefab.GetComponent<NoisemakerProp>();
                    if (noise != null && noise.noiseSFX != null && noise.noiseSFX.Length > 0 && noise.noiseSFX[0] != null)
                        return _alarmClip = noise.noiseSFX[0];
                }
            }
            return HUDManager.Instance?.levelDecreaseSFX;
        }

        internal static AudioClip? FindEatClip()
        {
            if (_eatClip != null) return _eatClip;
            var round = StartOfRound.Instance;
            if (round?.levels != null)
            {
                foreach (var level in round.levels)
                {
                    if (level?.Enemies == null) continue;
                    foreach (var e in level.Enemies)
                    {
                        var blob = e?.enemyType?.enemyPrefab != null ? e.enemyType.enemyPrefab.GetComponent<BlobAI>() : null;
                        if (blob != null && blob.hitSlimeSFX != null) return _eatClip = blob.hitSlimeSFX;
                    }
                }
            }
            return HUDManager.Instance?.addToScrapTotalSFX;
        }

        private bool _burstMode, _popped, _burstExplosive, _shrinkLogged;
        private Vector3 _burstDir;
        private BurstPlan _burstPlan;

        /// <summary>Runs on every peer when the slime dies. With a burst it swells, then pops into goo. Without, it shrinks away.</summary>
        internal void BeginDeath(float seconds, bool burst = false, bool explosive = false, Vector3 blastDir = default)
        {
            _dying = true;
            _eat.Cancel();
            DropProxy();
            _deathStart = Time.time;
            _burstMode = burst;
            _burstExplosive = explosive;
            _burstDir = blastDir;
            if (burst)
            {
                _burstPlan = DeathBurst.Plan(explosive, _scale, GooBurst.LiveBlobs, DeathBurst.MaxLive);
                _deathSeconds = Mathf.Max(0.05f, _burstPlan.SwellSeconds);
            }
            else
            {
                _deathSeconds = Mathf.Max(0.1f, seconds);
                if (ModLog.DebugOn)
                    ModLog.Debug($"Slime shrink starts ({_deathSeconds:0.0} s), pivot scale {(_pivot != null ? _pivot.localScale.x : -1f):0.00}.");
            }
            if (_feedCol != null) _feedCol.enabled = false;
            if (_scan != null) foreach (var c in _scan.GetComponents<Collider>()) c.enabled = false;
        }

        /// <summary>The death scale factor now: the swell and wobble, or the visible shrink curve.</summary>
        private float DeathFactor()
        {
            float t = Time.time - _deathStart;
            if (_burstMode)
            {
                if (_popped) return 0f;
                float u = Mathf.Clamp01(t / _deathSeconds);
                float swell = 1f + (_burstPlan.SwellScale - 1f) * u;
                return swell * (1f + 0.06f * Mathf.Sin(t * 60f) * u);
            }
            return DeathBurst.ShrinkFactor(t, _deathSeconds);
        }

        /// <summary>Runs last each frame while dying: the one place that sets the death pose, and the pop.</summary>
        private void DeathTick()
        {
            if (!_dying || _pivot == null) return;
            float t = Time.time - _deathStart;
            if (_burstMode && !_popped && t >= _deathSeconds) Pop();
            _pivot.localScale = Vector3.one * (_scale * RootScaleFix() * DeathFactor());
            if (!_burstMode && !_shrinkLogged && t >= _deathSeconds)
            {
                _shrinkLogged = true;
                if (ModLog.DebugOn)
                    ModLog.Debug($"Slime shrink ends, pivot scale {_pivot.localScale.x:0.00}.");
            }
        }

        private void Pop()
        {
            if (_popped) return;
            _popped = true;
            try
            {
                var origin = (_pivot != null ? _pivot.position : transform.position) + Vector3.up * (0.5f * _scale);
                var plan = DeathBurst.Plan(_burstExplosive, _scale, GooBurst.LiveBlobs, DeathBurst.MaxLive);
                if (_pivot != null) foreach (var r in _pivot.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
                if (_sync != null)
                    GooBurst.Spawn(origin, _sync.SlimeKind, plan, _burstExplosive, _burstDir, ShipClearance.InShip(transform.position), BabySlimeRegistration.DonorMaterial);
            }
            catch (System.Exception e) { ModLog.WarnEvery("Slime pop failed: " + e.Message); }
        }

        private void UpdateFeedState()
        {
            if (_sync == null) return;
            if (_dying)
            {
                // No feeding or scanning a dying slime. Keep the colliders off, then shrink.
                if (_feedCol != null) _feedCol.enabled = false;
                if (_scan != null) foreach (var c in _scan.GetComponents<Collider>()) if (c.enabled) c.enabled = false;
                _scale = Mathf.MoveTowards(_scale, TargetScale(), 100f * Time.deltaTime);
                ApplyScale(_scale, true);
                return;
            }
            bool grown = _sync.Grown.Value;
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            var heldNow = local != null ? local.currentlyHeldObjectServer : null;
            // No feed prompt while the hand is busy (grab animation, throw, chat, terminal): the item may be half picked up.
            if (heldNow != null && HandStates.LocalBusy(local, heldNow) != HandBusy.None) heldNow = null;
            var verdict = _sync.CheckFeed(heldNow, out bool lucky);
            // A grown Cooking Slime takes an ingredient even at its top size, and refuses it while it cooks.
            bool cookOffer = _sync.CookAccepts(heldNow, true);
            bool cookBusy = cookOffer && _sync.CookBusy.Value;
            if (cookOffer) verdict = cookBusy ? FeedVerdict.AlreadyGrown : FeedVerdict.Ok;
            bool isHeld = HeldPosed;
            // Feed and grab share the interact key. The feed trigger is on only while the local player holds scrap,
            // so otherwise the ray hits the grab collider and shows "Grab".
            bool holdingItem = HoldingItem(heldNow);
            // A grown Medic is a creature with no grab collider, so its trigger stays on and offers a bite to empty hands.
            bool medicCreature = _item == null && _sync.SlimeKind == SlimeType.Medic && grown;
            bool biting = medicCreature && !holdingItem;
            var bite = biting ? BiteVerdictFor(local) : BiteVerdict.NotMedic;
            bool creature = _item == null;
            var clingerPrompt = ClingerMeal.PromptFor(ClingerLocal.Find(local, out bool clingFlea), !isHeld && ClingerFeed.SlimeFreeLocal(_sync) && !(_bee != null && _bee.Away), grown, holdingItem);
            bool clinger = clingerPrompt == ClingerMeal.ClingerPrompt.Feed;
            bool tooSmall = clingerPrompt == ClingerMeal.ClingerPrompt.TooSmall;
            // Before the first landing the host refuses every feed. Show why, with no head shake. A baby in hand keeps the empty tip.
            bool waits = _sync.WaitsForLanding.Value && !(heldNow is BabySlimeItem);
            var maneater = waits ? ManeaterVerdict.NotManeater : _sync.CheckManeater(local, heldNow);
            _lastOtherPrompt = biting || clinger || tooSmall;
            _lastBabyInHand = false;
            _lastVerdict = FeedVerdict.NothingHeld;
            if (_feedCol != null) _feedCol.enabled = FeedRules.TriggerOn(creature, holdingItem, isHeld, !HoldRules.FeedAllowed(_sync.HoldKind, _sync.IsCaptured), _bee != null && _bee.Away, clinger || tooSmall);
            if (_trigger != null)
            {
                if (waits)
                {
                    _trigger.holdInteraction = false;
                    _trigger.interactable = false;
                    _trigger.hoverTip = _trigger.disabledHoverTip = SessionGate.Tip;
                    _lastOtherPrompt = true;
                }
                else if (clinger)
                {
                    var kind = clingFlea ? Clinger.SnareFlea : Clinger.TulipSnake;
                    _trigger.holdInteraction = false;
                    _trigger.interactable = true;
                    _trigger.hoverTip = _trigger.disabledHoverTip = ClingerMeal.Tip(kind);
                }
                else if (maneater != ManeaterVerdict.NotManeater && maneater != ManeaterVerdict.Off)
                {
                    bool ok = maneater == ManeaterVerdict.Ok;
                    bool tooBigNext = false;
                    if (ok)
                    {
                        var goo = _sync.Goo;
                        bool heals = goo != null && goo.IsHurt;
                        int food = ManeaterMeal.Food(Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.BabyManeaterFood));
                        int growValue = heals ? SlimeHealth.FeedSplit((int)Mathf.Floor(goo!.Health.Value + 0.001f), goo.MaxHealth.Value, food).rest : food;
                        tooBigNext = SizeStages.BecomesTooBig(CreatureStage, grown, _sync.Fed.Value,
                            growValue, _sync.Cost.Value, SizeConfig.CostsFor(_sync.SlimeKind), SizeConfig.DoorLimit);
                    }
                    _trigger.interactable = ok;
                    _trigger.hoverTip = FeedRules.WithHold(ManeaterMeal.TipFor(maneater, tooBigNext), ok);
                    _trigger.disabledHoverTip = ManeaterMeal.TipFor(maneater);
                    _trigger.holdInteraction = ok;
                    if (ok) _trigger.timeToHold = 0.8f;
                    _lastVerdict = maneater == ManeaterVerdict.TooSmall ? FeedVerdict.TooSmall
                        : maneater == ManeaterVerdict.Full ? FeedVerdict.AlreadyGrown : FeedVerdict.NothingHeld;
                }
                else if (tooSmall)
                {
                    _trigger.holdInteraction = false;
                    _trigger.interactable = false;
                    _trigger.hoverTip = _trigger.disabledHoverTip = FeedRules.TooSmallText;
                }
                else if (biting)
                {
                    _trigger.holdInteraction = false;
                    _trigger.interactable = bite == BiteVerdict.Ok;
                    _trigger.hoverTip = MedicBites.TipFor(BiteVerdict.Ok);
                    _trigger.disabledHoverTip = MedicBites.TipFor(bite);
                }
                else
                {
                    // A held baby slime is not food. Show no prompt, so it does not look like it can be eaten.
                    bool babyInHand = heldNow is BabySlimeItem;
                    if (babyInHand) verdict = FeedVerdict.NothingHeld;
                    _trigger.interactable = verdict == FeedVerdict.Ok;
                    _lastVerdict = verdict;
                    _lastBabyInHand = babyInHand;
                    int feedValue = HeldItems.FeedValue(heldNow);
                    int mult = Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.FoodMultiplier);
                    bool food = FoodCheck.IsFood(heldNow);
                    int fedValue = FoodRules.FedAmount(feedValue, food, mult);
                    var goo = _sync.Goo;
                    bool heals = grown && goo != null && goo.IsHurt;
                    int growValue = heals ? SlimeHealth.FeedSplit((int)Mathf.Floor(goo!.Health.Value + 0.001f), goo.MaxHealth.Value, fedValue).rest : fedValue;
                    bool tooBigNext = SizeStages.BecomesTooBig(CreatureStage, grown, _sync.Fed.Value,
                        growValue, _sync.Cost.Value, SizeConfig.CostsFor(_sync.SlimeKind), SizeConfig.DoorLimit);
                    _trigger.hoverTip = FeedRules.TipFor(verdict, feedValue, food, mult, tooBigNext, heals, lucky);
                    _trigger.disabledHoverTip = FeedRules.TipFor(verdict, feedValue, food, mult, false, heals, lucky);
                    if (cookOffer) { _trigger.hoverTip = CookingRules.CookTip; _trigger.disabledHoverTip = CookingRules.BusyTip; }
                    if (babyInHand) _trigger.hoverTip = _trigger.disabledHoverTip = "";
                    // A tap meant for Grab must not eat a worthless item, so it needs a short hold. The tip says so.
                    bool worthless = FeedRules.NeedsHold(holdingItem, verdict, feedValue);
                    if (!babyInHand) _trigger.hoverTip = FeedRules.WithHold(_trigger.hoverTip, worthless);
                    _trigger.holdInteraction = worthless;
                    if (worthless) _trigger.timeToHold = 0.8f;
                }
                if (GoodForBusinessPlugin.ModConfig.EnableTestHotkeys.Value && local != null && local.hoveringOverTrigger == _trigger)
                    LogLuckyLook(heldNow);
                else
                    _loggedFeedItem = null;
                if (!_iconTried && _trigger.hoverIcon == null)
                {
                    _iconTried = true;
                    // One scene lookup for the whole herd, never one per slime (it was a 398 ms call on a mineshaft level).
                    if (_sharedIcon == null && Time.time - _sharedIconAt > 5f)
                    {
                        _sharedIconAt = Time.time;
                        using var iconScan = FrameWatch.Time("baby icon scan");
                        foreach (var t in FindObjectsOfType<InteractTrigger>())
                        {
                            if (t != _trigger && t.hoverIcon != null)
                            {
                                _sharedIcon = t.hoverIcon;
                                _sharedDisabledIcon = t.disabledHoverIcon;
                                break;
                            }
                        }
                    }
                    if (_sharedIcon != null) { _trigger.hoverIcon = _sharedIcon; _trigger.disabledHoverIcon = _sharedDisabledIcon; }
                }
            }
            if (_scan != null)
            {
                if (grown && _sync.SlimeKind == SlimeType.Scout) _scan.maxRange = (int)Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.ScoutScanRange);
                _scan.headerText = (grown ? "" : "Baby ") + Growth.KindName(_sync.SlimeKind);
                _scan.creatureScanID = SlimeBestiary.FileId(_sync.SlimeKind);
                var cfg = GoodForBusinessPlugin.ModConfig;
                bool casino = _sync.SlimeKind == SlimeType.Casino;
                (int Min, int Max) chipRange = !casino ? (0, 0) : CasinoRules.RangeFor(CasinoRules.ParseRanges(cfg.CasinoChipValueRangePerSizeStage.Value, CasinoRules.DefaultChipRanges), CreatureStage);
                string cookLine = _item == null && grown && _sync.SlimeKind == SlimeType.Cooking
                    ? CookingRules.ScanLine(_sync.CookHeld.Value, _sync.CookTarget.Value, _sync.CookBusy.Value, _sync.CookNoRecipe.Value)
                    : "";
                _scan.subText = ScanLines.Build(_sync.SlimeKind, _item != null, grown, CreatureStage, _sync.Fed.Value, _sync.Cost.Value,
                    SizeConfig.CostsFor(_sync.SlimeKind), SizeConfig.DoorLimit,
                    casino && Configuration.SessionSettings.Get(cfg.LuckyFeedPaysChips), casino && Configuration.SessionSettings.Get(cfg.CasinoEatsKeys),
                    chipRange.Max > 0, cookLine);
                if (_item == null && grown && _sync.SlimeKind == SlimeType.Scout && _sync.Goo != null)
                {
                    var keyLine = ScoutKeyRules.TagLine(_sync.Goo.ScoutKeys.Value);
                    if (keyLine.Length > 0) _scan.subText += "\n" + keyLine;
                }
            }
            float factor = _sync.PersonalSize;
            float target = TargetScale();
            _scale = Mathf.MoveTowards(_scale, target, Mathf.Max(1f, target - 1f) * factor * Time.deltaTime);
            ApplyScale(target, grown);
        }

        private void LogLuckyLook(GrabbableObject? item)
        {
            int id = item != null ? item.GetInstanceID() : 0;
            if (_loggedFeedItem == id || _sync == null || _trigger == null) return;
            _loggedFeedItem = id;
            var props = item != null ? item.itemProperties : null;
            bool shown = _trigger.interactable && _trigger.hoverTip == CasinoRules.LuckyTip;
            string reason = _lastOtherPrompt ? "hidden (other interaction)" : _lastBabyInHand ? "hidden (holding baby)"
                : CasinoRules.LuckyReason(_sync.SlimeKind, _sync.Grown.Value, _lastVerdict, shown);
            ModLog.DebugEvery($"Lucky tip check: kind={_sync.SlimeKind} grown={_sync.Grown.Value} full={_sync.IsFull} " +
                $"item={props?.itemName ?? "none"} scrap={props != null && props.isScrap} value={HeldItems.FeedValue(item)} key={item is KeyItem} -> {reason}");
        }

        private float _appliedScale = float.NaN;

        private float _physicsScale, _lastStepAt;
        private int _physicsStage = -1;
        private bool _wasGrown;

        // The pivot contains the mesh. The grab, hit, feed and scan objects sit on or under the prefab root.
        private void ApplyScale(float target, bool grown)
        {
            float fix = RootScaleFix();
            float drawn = BodyPose.PivotScale(_scale, fix, _dying, _dying ? DeathFactor() : 1f);
            if (_pivot != null && drawn != _appliedScale) _pivot.localScale = Vector3.one * drawn;
            _appliedScale = drawn;

            bool changed = CreatureStage != _physicsStage || grown != _wasGrown;
            if (!_dying && _item == null && !SizeStep.ShouldApply(_physicsScale, target, _lastStepAt, Time.time, changed)) return;
            float k = _dying || _item != null ? drawn : target * fix;
            if (!changed && (_dying ? k == _boxScale : SizeStep.SameBox(_boxScale, k))) return;
            using var timer = FrameWatch.Time("scale apply");
            _boxScale = k;
            _physicsScale = _dying || _item != null ? _scale : target;
            _lastStepAt = Time.time;
            _physicsStage = CreatureStage;
            _wasGrown = grown;
            if (_grab != null)
            {
                _grab.size = BabySlimeRegistration.GrabSize * k;
                _grab.center = BabySlimeRegistration.GrabCenter * k;
            }
            if (_hitBox != null)
            {
                var (hx, hy, hz) = Logic.FeedBox.HitBoxSize(k);
                var (cx, cy, cz) = Logic.FeedBox.HitBoxCenter(k);
                _hitBox.size = new Vector3(hx, hy, hz);
                _hitBox.center = new Vector3(cx, cy, cz);
            }
            if (_trigger != null) _trigger.transform.localScale = Vector3.one * k;
            if (_scan != null) _scan.transform.localScale = Vector3.one * k;
            if (!_dying)
            {
                LogSizeChange(_physicsScale);
                LogFeedBox();
            }
        }

        private float _boxScale = float.NaN;

        private void LogSizeChange(float target)
        {
            if (!ModLog.DebugOn) return;
            bool baby = _item != null || !_sync!.Grown.Value;
            float setting = baby ? Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.BabySize) : SizeConfig.StageScale(CreatureStage);
            var goo = _sync!.Goo;
            float health = goo != null ? goo.Health.Value : 0f;
            string details = goo == null ? "" : $", health {health:F4}, max health {goo.MaxHealth.Value}, carry {health - Mathf.Floor(health):F4}";
            ModLog.Debug(SlimeBody.SizeLine(_sync!.SlimeKind + (baby ? " baby" : ""), CreatureStage, setting, _sync.PersonalSize, SlimeBody.Radius(target)) + details);
        }


        /// <summary>Debug log: the prompt box in world units, once per settled size.</summary>
        private void LogFeedBox()
        {
            if (_trigger == null || !ModLog.DebugOn) return;
            var box = _feedCol as BoxCollider;
            if (box == null) return;
            var t = box.transform;
            var ls = t.lossyScale;
            var size = Vector3.Scale(box.size, ls);
            var centre = t.TransformPoint(box.center);
            ModLog.Debug("Feed box " + (_sync != null ? _sync.SlimeKind.ToString() : "baby") + " " + Form
                + " stage " + CreatureStage + " scale " + _physicsScale.ToString("0.00") + ": size " + size.ToString("F2")
                + " centre " + centre.ToString("F2") + " body radius " + FeedBox.BodyRadius(_physicsScale * RootScaleFix() * (_item != null ? transform.lossyScale.x : 1f)).ToString("F2") + " m");
        }

        /// <summary>World radius of the drawn body in metres.</summary>
        internal float WorldBodyRadius() => FeedBox.BodyRadius(_physicsScale * RootScaleFix() * (_item != null ? transform.lossyScale.x : 1f));

        /// <summary>1 divided by the world scale of the item root. Only items need it.</summary>
        private float RootScaleFix()
        {
            if (_item == null) return 1f;
            float w = transform.lossyScale.x;
            return w > 0.001f ? 1f / w : 1f;
        }

        private float _nextDebugLog;

        private void DebugLog(StartOfRound round)
        {
            if (_item == null || !ModLog.DebugOn || Time.time < _nextDebugLog) return;
            _nextDebugLog = Time.time + 10f;
            var bounds = round.shipInnerRoomBounds;
            string inside = bounds != null ? bounds.bounds.Contains(transform.position).ToString() : "n/a";
            ModLog.Debug(
                $"Baby {_sync!.SlimeKind} world {transform.position} local {transform.localPosition} parent '{(transform.parent != null ? transform.parent.name : "none")}' " +
                $"rootScale {transform.lossyScale} pivotScale {(_pivot != null ? _pivot.lossyScale.ToString() : "n/a")} bodyScale {(_body != null ? _body.lossyScale.ToString() : "n/a")} " +
                $"inShipRoom {_item.isInShipRoom} insideShipBounds {inside} held {_item.isHeld} server {_sync.IsServer}");
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("baby");
            try
            {
                if (_sync == null || !_sync.IsSpawned) return;
                var round = StartOfRound.Instance;
                if (round == null) return;

                if (!_built)
                {
                    if (_sync.SlimeKind == SlimeType.None) return;
                    using (FrameWatch.Time("baby build")) Build();
                }

                NapEdge();
                if (_napSeen && !_dying && !HeldPosed && _pivot != null)
                {
                    NapUpdate();
                    return;
                }
                using (FrameWatch.Time("baby feed state")) UpdateFeedState();
                using (FrameWatch.Time("baby flea prompt")) FleaPrompt.Tick();
                using (FrameWatch.Time("baby eat")) TickEat();
                bool plain = PlainNow();
                if (!plain) using (FrameWatch.Time("baby face")) UpdateEmotion();
                if (_wakeShow != WakeShow.None) NapShowFace();
                DebugLog(round);

                if (_pivot == null) return;
                bool held = HeldPosed;
                if (held)
                {
                    // Sit still in the hand: no bob. LateUpdate poses the pivot after vanilla moves the item.
                    if (_body != null)
                    {
                        _body.localPosition = _bodyBase;
                        _body.localScale = _bodyScaleBase;
                        // A held baby that watches a game nods too, only smaller.
                        bool heldWatching = Time.time < _casinoLeanUntil && _sync != null && _sync.Emotion.Value == (int)SlimeEmotion.Watching;
                        float hw = TickNod(heldWatching);
                        if (hw > 0f && GoodForBusinessPlugin.ModConfig.SlimeSquish.Value)
                        {
                            float depth = CasinoAnticipation.Depth(CasinoAnticipation.NodHz(_casinoStep, Time.time - _casinoWatchStart));
                            float sy = CasinoAnticipation.HeightScale(CasinoAnticipation.Nod(_nodPhase) * hw * CasinoAnticipation.BabyScale, depth);
                            float sxz = 1f / Mathf.Sqrt(Mathf.Max(0.1f, sy));
                            _body.localScale = new Vector3(_bodyScaleBase.x * sxz, _bodyScaleBase.y * sy, _bodyScaleBase.z * sxz);
                        }
                    }
                    return;
                }
                _pivot.localPosition = Vector3.zero;
                if (!_dying) EnableScanCollider();

                if (SlimeEjection.IsEjecting(_sync)) return; // the tumble owns the pose
                bool hopping = _hopper != null && _hopper.IsHopping;
                bool lungeAtMonster = _pose.Active && _eat.Kind == EatKind.Monster && _monster != null;
                var facing = SlimeFacing.Choose(hopping, _hopper != null && _hopper.OnTrip.Value,
                    _hopper != null ? _hopper.SecondsSinceLanding : SlimeFacing.SettleSeconds,
                    lungeAtMonster, Time.time < _casinoFaceUntil, SeatPivot() != null);
                if (lungeAtMonster) hopping = false;
                var pos = transform.position;
                // Far from the view camera the body only turns to its hop, and snaps to it: no player search, no slerp.
                if (facing == FaceTarget.Seat)
                {
                    var basePivot = SeatPivot();
                    if (basePivot != null) _pivot.rotation = basePivot.rotation;
                }
                else if (!plain || facing == FaceTarget.Hop)
                {
                    var flat = facing switch
                    {
                        FaceTarget.Monster => _monster!.position - pos,
                        FaceTarget.Hop => _hopper!.HopDirection,
                        FaceTarget.Casino => _casinoPoint - pos,
                        _ => (PlayerEmotes.NearestPlayer(round, pos)?.transform.position ?? pos) - pos,
                    };
                    flat.y = 0f;
                    if (flat.sqrMagnitude > 0.01f)
                    {
                        var want = Quaternion.LookRotation(flat, Vector3.up);
                        _pivot.rotation = plain ? want : Quaternion.Slerp(_pivot.rotation, want, 4f * Time.deltaTime);
                    }
                }

                if (_pose.Lunge > 0f)
                    _pivot.position += _pivot.forward * (_pose.Lunge * 0.5f * SlimeVisualFactory.Diameter * _scale);
                if (Time.time < _casinoLeanUntil)
                    _pivot.position += _pivot.forward * (CasinoAnticipation.LeanMeters * _scale);

                bool resting = (_item == null || _item.hasHitGround) && !hopping;
                if (plain)
                {
                    // Plain pose once; no squash, no shake.
                    if (!_plainPosed && _body != null) { ApplyPose(BodyPoseResult.Neutral); _plainPosed = true; }
                    ApplyDoorPlay();
                    return;
                }
                _plainPosed = false;
                if (_body != null) ApplySquash(hopping, resting);
                ApplyDoorPlay();
                ApplyShake();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlime.Update", faultEx);
            }
        }

        private bool _shaking;
        private BodyPoseResult _lastPose = BodyPoseResult.Neutral;
        private static readonly (float, float, float) NoDoor = (1f, 1f, 1f);

        /// <summary>Set the body from its built scale and offset. Nothing else is read, so a pose never sticks.</summary>
        private void ApplyPose(BodyPoseResult p)
        {
            _lastPose = p;
            if (_body == null) return;
            var s = BodyPose.Scale((_bodyScaleBase.x, _bodyScaleBase.y, _bodyScaleBase.z), p);
            _body.localScale = new Vector3(s.x, s.y, s.z);
            _body.localPosition = new Vector3(_bodyBase.x * p.PosXZ, _bodyBase.y * p.Lift, _bodyBase.z * p.PosXZ);
        }

        /// <summary>
        /// The ship door squeeze and the door fade, on every peer. The body faces the way it slides, then gets narrower across
        /// the door and longer along the way. The fade shrinks the body to a speck and grows it back.
        /// </summary>
        private void ApplyDoorPlay()
        {
            if (_hopper == null || _body == null || _pivot == null) return;
            if (_hopper.DoorShotting)
            {
                var dir = _hopper.DoorShotDirection;
                if (dir.sqrMagnitude > 0.01f) _pivot.rotation = Quaternion.LookRotation(dir, Vector3.up);
                if (!GoodForBusinessPlugin.ModConfig.SlimeSquish.Value) return;
                ApplyPose(BodyPose.Resolve(BodyEffect.DoorShot, true, 1f, _hopper.DoorShotScale));
            }
            else if (_hopper.DoorSqueezing)
            {
                var dir = _hopper.HopDirection;
                if (dir.sqrMagnitude > 0.01f) _pivot.rotation = Quaternion.LookRotation(dir, Vector3.up);
                if (!GoodForBusinessPlugin.ModConfig.SlimeSquish.Value) return;
                ApplyPose(BodyPose.Resolve(BodyEffect.DoorSqueeze, true, 1f, _hopper.DoorSqueezeScale));
            }
            else if (_hopper.DoorFading)
            {
                ApplyPose(BodyPose.WithFade(_lastPose, _hopper.DoorFadeFactor));
            }
            else if (_hopper.OpeningHoldWidth.Value > 0f && !_hopper.IsHopping)
            {
                // No free spot out of an opening: stay at pass size so a player can walk by.
                if (!GoodForBusinessPlugin.ModConfig.SlimeSquish.Value) return;
                ApplyPose(BodyPose.Resolve(BodyEffect.DoorSqueeze, true, 1f, _hopper.OpeningHoldScale));
            }
        }

        /// <summary>The head shake turns the body about its own axis, so the face swings left and right.</summary>
        private void ApplyShake()
        {
            if (_body == null) return;
            if (_pose.ShakeDegrees != 0f)
            {
                if (!_wiggled) SetBodyRot(_bodyRotBase * Quaternion.Euler(0f, _pose.ShakeDegrees, 0f));
                _shaking = true;
            }
            else if (_shaking)
            {
                _shaking = false;
                if (!_wiggled) SetBodyRot(_bodyRotBase);
            }
        }

        /// <summary>Vanilla turns the colliders off while held. Make sure the scan node works from the first frame on the floor.</summary>
        private void EnableScanCollider()
        {
            if (_scan == null || (_bee != null && _bee.Away)) return; // a Bee Lover on its trip has no scan node
            foreach (var c in _scan.GetComponents<Collider>())
                if (!c.enabled) c.enabled = true;
        }

        private void SetBodyRot(Quaternion q)
        {
            _tilt.Snap(); // any other pose shows no tumble, so the beam shows none
            SetBodyRotRaw(q);
        }

        private void SetBodyRotRaw(Quaternion q)
        {
            _bodyRotPose = q;
            if (_body != null) _body.localRotation = _tumbleApplied ? TumbleLocal() * q : q;
        }

        private Quaternion _tumbleLocal = Quaternion.identity;
        private Quaternion TumbleLocal() => _tumbleLocal;

        /// <summary>Visual only. Turns the body about its centre while the slime floats on its orbit. The root, colliders and attachments do not move.</summary>
        private void TumbleTick()
        {
            if (_body == null || _pivot == null || _item != null || _sync == null || _sync.Goo == null) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var goo = _sync.Goo;
            var round = StartOfRound.Instance;
            var net = Unity.Netcode.NetworkManager.Singleton;
            bool want = goo.TumbleSettled && round != null && round.elevatorTransform != null && net != null
                && OrbitTumble.Wanted(cfg.OrbitTumble.Value, cfg.OrbitTumbleSpeed.Value, true);
            if (want && !_tumbleWanted && ModLog.DebugOn)
            {
                var spec0 = OrbitTumble.For(goo.NetworkObjectId);
                ModLog.Debug($"Orbit tumble: {goo.Kind} slime starts, one turn in {OrbitTumble.TurnSeconds(spec0, cfg.OrbitTumbleSpeed.Value):0.0} s.");
            }
            _tumbleWanted = want;
            _tumbleWeight = OrbitTumble.Step(_tumbleWeight, want, Time.deltaTime);
            if (_tumbleWeight <= 0f)
            {
                if (_tumbleApplied)
                {
                    _tumbleApplied = false;
                    _body.localRotation = _bodyRotPose;
                }
                return;
            }
            if (round == null || round.elevatorTransform == null || net == null) return;
            if (_tumbleId != goo.NetworkObjectId) { _tumbleId = goo.NetworkObjectId; _tumbleSpec = OrbitTumble.For(_tumbleId); }
            var r = OrbitTumble.Rotation(_tumbleSpec, net.ServerTime.Time, cfg.OrbitTumbleSpeed.Value);
            var q = Quaternion.Slerp(Quaternion.identity, new Quaternion(r.x, r.y, r.z, r.w), OrbitTumble.Smooth(_tumbleWeight));
            var ship = round.elevatorTransform.rotation;
            var pivot = _pivot.rotation;
            _tumbleLocal = Quaternion.Inverse(pivot) * ship * q * Quaternion.Inverse(ship) * pivot;
            _tumbleApplied = true;
            _body.localRotation = _tumbleLocal * _bodyRotPose;
        }

        private SlimeDecorView? _decor;

        /// <summary>
        /// True while a hand or a hostile carry holds the baby, so it sits still in the grip. A friendly carry by a creature
        /// is not one: the idle animations keep running.
        /// </summary>
        private bool HeldPosed => _item != null && (_item.isHeld || (_item.isHeldByEnemy && !(_sync != null && _sync.HoldKind == HoldKind.Friendly)));

        /// <summary>
        /// A baby in a friendly carry can be picked up by a player. Vanilla may turn the colliders of an enemy-carried item off,
        /// so keep the main collider on. Unproven in play: the game library has no method bodies to read.
        /// </summary>
        private void KeepGrabColliderOn()
        {
            if (_item == null || _sync == null || _sync.HoldKind != HoldKind.Friendly || !_item.isHeldByEnemy) return;
            var col = _item.GetComponent<Collider>();
            if (col != null && !col.enabled) col.enabled = true;
        }

        private const float WiggleSeconds = 0.6f;
        private float _wiggleUntil;

        /// <summary>A short happy wiggle, for a holder that landed from a leap. The idle animations resume after it.</summary>
        internal void Wiggle() => _wiggleUntil = Time.time + WiggleSeconds;

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("baby late");
            try
            {
                DeathTick();
                TumbleTick();
                bool heldNow = HeldPosed;
                KeepGrabColliderOn();
                if (_decor != null) _decor.SetHeldByLocal(heldNow && _item!.playerHeldBy != null && _item.playerHeldBy == (GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null));
                if (_pivot == null || _item == null || !heldNow) return;
                // Keep the slime upright with its flat bottom down, whatever the hand angle is, and face the holder.
                var holder = _item.playerHeldBy;
                float yaw = holder != null ? holder.transform.eulerAngles.y + 180f : _pivot.eulerAngles.y;
                _pivot.rotation = Quaternion.Euler(0f, yaw, 0f);
                // Put the body centre on the hold point.
                // A little higher than the hold point so the face shows on screen.
                _pivot.position = transform.position + Vector3.up * (0.1f - _bodyBase.y * _scale);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BabySlime.LateUpdate", faultEx);
            }
        }

        private Vector3 _casinoPoint;
        private float _casinoFaceUntil = -1f, _casinoLeanUntil = -1f, _casinoWatchStart = -1f;
        private int _casinoStep;

        /// <summary>
        /// Every peer. A casino reaction: face the game, lean in while it runs, dance on a win. The face is the host's NetworkVariable.
        /// A held baby shows the face and plays the chime only, because Update returns early for it.
        /// </summary>
        internal void ShowCasino(CasinoReact react, float seconds, Vector3 point, int step = 0)
        {
            _casinoStep = step;
            _casinoPoint = point;
            _casinoFaceUntil = Time.time + Mathf.Max(seconds, react == CasinoReact.None ? seconds : 6f);
            if (react == CasinoReact.Watch)
            {
                if (Time.time >= _casinoLeanUntil) _casinoWatchStart = Time.time;
                _casinoLeanUntil = Time.time + seconds;
            }
            else if (react != CasinoReact.None) _casinoLeanUntil = -1f;
            if (CasinoReaction.IsWin(react)) StartDance(seconds, react == CasinoReact.Jackpot ? 3 : react == CasinoReact.BigWin ? 2 : 1);
            if (ModLog.DebugOn && react != CasinoReact.Watch && react != CasinoReact.None)
                ModLog.Debug($"Slime casino reaction {react} ({seconds:0.0} s) at {transform.position}.");
        }

        private float _danceStart, _danceUntil, _danceLen = SlimeDance.Seconds;
        private bool _wiggled;
        private int _danceLevel;

        /// <summary>Start the happy dance for this long. Debug logs the start.</summary>
        internal void StartDance(float seconds, int casinoLevel = 0)
        {
            _danceLevel = casinoLevel;
            // A grow dance follows the eat show.
            _danceStart = Time.time + EatShow.DanceStartDelay(_eat, Time.time);
            _danceUntil = _danceStart + seconds;
            _danceLen = seconds;
            if (ModLog.DebugOn)
                ModLog.Debug($"Slime dance visual starts ({seconds:0} s) at {transform.position}.");
        }

        private bool _emoteSeen;
        private float _emoteStart = -1f, _emoteStop = -1f;

        /// <summary>Open-ended dance envelope while the host says the slime dances with an emote. 0 when not.</summary>
        private float EmoteEnvelope()
        {
            if (_sync == null) return 0f;
            bool on = _sync.EmoteDancing.Value;
            if (on != _emoteSeen)
            {
                _emoteSeen = on;
                if (on) { _emoteStart = Time.time; _emoteStop = -1f; }
                else _emoteStop = Time.time;
                if (ModLog.DebugOn)
                    ModLog.Debug($"Slime emote dance visual {(on ? "starts" : "stops")} at {transform.position}.");
            }
            if (_emoteStart < 0f) return 0f;
            return SlimeDance.OpenEnvelope(Time.time - _emoteStart, on ? (float?)null : Time.time - _emoteStop);
        }

        private bool _distractSeen;
        private float _distractStart = -1f, _distractStop = -1f;

        /// <summary>Open-ended show-off envelope while the host says the Distraction Slime dances. 0 when not.</summary>
        private float DistractEnvelope()
        {
            if (_sync == null) return 0f;
            bool on = _sync.DistractDancing.Value;
            if (on != _distractSeen)
            {
                _distractSeen = on;
                if (on)
                {
                    _distractStart = Time.time; _distractStop = -1f;
                    GoodForBusinessAPI.RaiseHappyDance(gameObject, GoodForBusinessAPI.ToApi(_sync.SlimeKind), GoodForBusinessAPI.DanceReason.Distracting);
                }
                else _distractStop = Time.time;
            }
            if (_distractStart < 0f) return 0f;
            return SlimeDance.OpenEnvelope(Time.time - _distractStart, on ? (float?)null : Time.time - _distractStop);
        }

        private float _bounceStart = -10f, _bounceStrength;

        /// <summary>A player bounced on this slime: squash and wobble. Visual only.</summary>
        internal void StartBounce(float strength) { _bounceStart = Time.time; _bounceStrength = strength; }

        private float _flightS = 1f, _flightTumble, _flightPoseAt = -100f, _landStart = -100f;
        private Vector3 _flightDir;
        private SuperJumpTilt _tilt;

        /// <summary>Poses the body with the tumble angle. The sky beam reads the same angle.</summary>
        private void SetBodyTumble(float degrees) => SetBodyRotRaw(_bodyRotBase * Quaternion.Euler(degrees, 0f, 0f));

        private void SnapTilt()
        {
            if (_tilt.Degrees == 0f) { _tilt.Snap(); return; }
            _tilt.Snap();
            if (_body != null) SetBodyRotRaw(_bodyRotBase);
        }

        /// <summary>The world rotation the super jump tumble adds to the body. Identity when the body shows no tumble.</summary>
        internal Quaternion BeamTilt
        {
            get
            {
                if (_tilt.Degrees == 0f || _pivot == null || _body == null) return Quaternion.identity;
                var w = _pivot.rotation * _bodyRotBase;
                return w * Quaternion.Euler(_tilt.Degrees, 0f, 0f) * Quaternion.Inverse(w);
            }
        }

        internal Vector3? BodyCentre => _body != null ? _body.position : (Vector3?)null;

        /// <summary>Visual only. The super jump pose for this frame: stretch factor, tumble in degrees and the way it faces.</summary>
        internal void SetFlightPose(float s, float tumbleDegrees, Vector3 dir, bool _ = false)
        {
            _flightS = s; _flightTumble = tumbleDegrees; _flightDir = dir; _flightPoseAt = Time.time; _landStart = -100f;
        }

        /// <summary>Visual only. The jump is over: squash and wobble for a moment, or at once back to normal.</summary>
        internal void EndFlightPose(bool land = true)
        {
            _flightPoseAt = -100f;
            if (land) { _landStart = Time.time; _tilt.Land(Time.time); }
            else { _landStart = -100f; SnapTilt(); }
        }

        private bool ApplyFlightPose()
        {
            bool flying = Time.time - _flightPoseAt < 0.3f;
            bool landing = !flying && Time.time - _landStart < SuperJumpPose.WobbleSeconds;
            if (!flying && !landing)
            {
                SnapTilt();
                return false;
            }
            if (!GoodForBusinessPlugin.ModConfig.SlimeSquish.Value) { SnapTilt(); return false; }
            float s = flying ? _flightS : SuperJumpPose.Land(Time.time - _landStart);
            if (flying)
            {
                var flat = _flightDir; flat.y = 0f;
                if (_pivot != null && flat.sqrMagnitude > 0.01f) _pivot.rotation = Quaternion.LookRotation(flat, Vector3.up);
            }
            ApplyPose(BodyPose.Resolve(BodyEffect.Hop, true, s, NoDoor));
            if (_body != null && flying && Mathf.Abs(_flightTumble) > 0.01f)
            {
                _tilt.Fly(_flightTumble);
                SetBodyTumble(_flightTumble);
            }
            else if (!flying && _body != null && _tilt.Degrees != 0f) SetBodyTumble(_tilt.Tick(Time.time));
            else if (_tilt.Degrees != 0f) SnapTilt();
            return true;
        }

        private float _nodPhase, _nodWeight;

        /// <summary>Moves the nod phase on by the current speed and the fade weight toward 1 (watching) or 0. Returns the weight.</summary>
        private float TickNod(bool watching)
        {
            float dt = Time.deltaTime;
            _nodWeight = Mathf.MoveTowards(_nodWeight, watching ? 1f : 0f, dt / CasinoAnticipation.BlendSeconds);
            if (_nodWeight > 0f)
                _nodPhase += CasinoAnticipation.NodHz(_casinoStep, Time.time - _casinoWatchStart) * dt;
            return _nodWeight;
        }

        private void ApplySquash(bool hopping, bool resting)
        {
            if (Time.time < _wiggleUntil && _pivot != null)
            {
                float k = (_wiggleUntil - Time.time) / WiggleSeconds;
                _wiggled = true;
                SetBodyRot(_bodyRotBase * Quaternion.Euler(0f, 0f, Mathf.Sin((WiggleSeconds - (_wiggleUntil - Time.time)) * 45f) * 14f * k));
                ApplyPose(BodyPoseResult.Neutral);
                return;
            }
            if (ApplyFlightPose()) return;
            if (_sync != null && _sync.Goo != null && _sync.Goo.IsFloating)
            {
                // Chain or orbit: only the orbit pose and tumble. No dance resumes after landing.
                if (_wiggled) { if (_pivot != null) SetBodyRot(_bodyRotBase); _wiggled = false; }
                _distractStart = _emoteStart = -1f; _danceUntil = 0f;
                ApplyPose(BodyPoseResult.Neutral);
                return;
            }
            float wakeAge = WakeAge;
            if (_wakeShow != WakeShow.None && wakeAge > 0f && GoodForBusinessPlugin.ModConfig.SlimeSquish.Value && NapWake.Height(_wakeShow, wakeAge) != 1f)
            {
                ApplyPose(BodyPose.Resolve(BodyEffect.Nap, true, NapWake.Height(_wakeShow, wakeAge), NoDoor));
                return;
            }
            float distractEnv = DistractEnvelope();
            bool distractDance = distractEnv > 0f && _sync != null && !hopping
                && (_hopper == null || _hopper.SecondsSinceLanding >= SlimeSquash.SettleSeconds)
                && _sync.Emotion.Value != (int)SlimeEmotion.Scared && _sync.Emotion.Value != (int)SlimeEmotion.Hurt;
            float emoteEnv = EmoteEnvelope();
            bool emoteDance = emoteEnv > 0f && _sync != null
                && _sync.Emotion.Value != (int)SlimeEmotion.Scared && _sync.Emotion.Value != (int)SlimeEmotion.Hurt;
            bool dancing = emoteDance || distractDance
                || (Time.time >= _danceStart && Time.time < _danceUntil && _sync != null && _sync.Emotion.Value == (int)SlimeEmotion.Happy);
            bool watching = !dancing && !hopping && Time.time < _casinoLeanUntil && _sync != null
                && _sync.Emotion.Value == (int)SlimeEmotion.Watching;
            float nodW = TickNod(watching);
            if (!dancing && !hopping && nodW > 0f)
            {
                // The nod-squish: squash down and tip toward the table, then spring up. It fades in and out, so it never snaps.
                float hz = CasinoAnticipation.NodHz(_casinoStep, Time.time - _casinoWatchStart);
                float depth = CasinoAnticipation.Depth(hz);
                float nod = CasinoAnticipation.Nod(_nodPhase) * nodW;
                _wiggled = true;
                SetBodyRot(Quaternion.Euler(CasinoAnticipation.Tilt(nod, depth), 0f, 0f) * _bodyRotBase
                    * Quaternion.Euler(0f, CasinoAnticipation.GlanceDegrees(Time.time - _casinoWatchStart) * nodW, 0f));
                if (GoodForBusinessPlugin.ModConfig.SlimeSquish.Value)
                    ApplyPose(BodyPose.Resolve(BodyEffect.Bob, true, CasinoAnticipation.HeightScale(nod, depth), NoDoor));
                else ApplyPose(BodyPoseResult.Neutral);
                return;
            }
            if (_wiggled && !dancing)
            {
                if (_pivot != null) SetBodyRot(_bodyRotBase);
                _wiggled = false;
            }
            if (dancing)
            {
                float t = distractDance ? Time.time - _distractStart : emoteDance ? Time.time - _emoteStart : Time.time - _danceStart;
                _wiggled = true; // _bodyRotBase is the built rotation, so a head shake in progress is never captured
                bool casinoDance = !distractDance && !emoteDance && _danceLevel > 0;
                if (casinoDance)
                {
                    SetBodyRot(_bodyRotBase * Quaternion.Euler(0f, CasinoDance.SpinDegrees(t, _danceLen, _danceLevel), 0f));
                    float sq = CasinoDance.Squash(t, _danceLen, _danceLevel);
                    if (GoodForBusinessPlugin.ModConfig.SlimeSquish.Value) ApplyPose(BodyPose.Resolve(BodyEffect.Dance, true, 1f - 0.2f * sq, NoDoor));
                    else ApplyPose(BodyPoseResult.Neutral);
                    if (_body != null) _body.localPosition += Vector3.up * (CasinoDance.HopLift(t, _danceLen, _danceLevel) / Mathf.Max(0.01f, _scale));
                    return;
                }
                SetBodyRot(_bodyRotBase * Quaternion.Euler(0f, distractDance ? SlimeDance.WiggleShowOff(t, distractEnv) : emoteDance ? SlimeDance.WiggleOpen(t, emoteEnv) : SlimeDance.WiggleDegrees(t, _danceLen), 0f));
                if (GoodForBusinessPlugin.ModConfig.SlimeSquish.Value)
                {
                    float sy = distractDance ? SlimeDance.StretchShowOff(t, distractEnv) : emoteDance ? SlimeDance.StretchOpen(t, emoteEnv) : SlimeDance.Stretch(t, _danceLen);
                    float sxz = 1f / Mathf.Sqrt(Mathf.Max(0.1f, sy));
                    ApplyPose(BodyPose.Resolve(BodyEffect.Dance, true, sy, NoDoor));
                }
                else ApplyPose(BodyPoseResult.Neutral);
                return;
            }
            if (Time.time - _bounceStart < SlimeSquash.BounceSeconds && GoodForBusinessPlugin.ModConfig.SlimeSquish.Value)
            {
                ApplyPose(BodyPose.Resolve(BodyEffect.Bounce, true, SlimeSquash.Bounce(Time.time - _bounceStart, _bounceStrength), NoDoor));
                return;
            }
            if (_pose.Active && _pose.Squash != 1f && GoodForBusinessPlugin.ModConfig.SlimeSquish.Value)
            {
                ApplyPose(BodyPose.Resolve(BodyEffect.EatSquash, true, _pose.Squash, NoDoor));
                return;
            }
            if (!GoodForBusinessPlugin.ModConfig.SlimeSquish.Value)
            {
                ApplyPose(BodyPoseResult.Neutral);
                if (resting) _body!.localPosition = _bodyBase + new Vector3(0f, 0.02f * Mathf.Abs(Mathf.Sin(Time.time * 1.5f * Mathf.PI + _phase)), 0f);
                return;
            }
            float s = 1f;
            if (_hopper != null && (hopping || _hopper.SecondsSinceLanding < SlimeSquash.SettleSeconds))
                s = SlimeSquash.Hop(_hopper.Phase, _hopper.PhaseProgress, _hopper.SecondsSinceLanding);
            else if (resting)
                s = SlimeSquash.Bob(Time.time, _phase);
            // Between plain and full detail the squash fades with the detail weight.
            if (_hopper != null && _hopper.DetailWeight < 1f) s = 1f + (s - 1f) * _hopper.DetailWeight;
            ApplyPose(BodyPose.Resolve(hopping ? BodyEffect.Hop : BodyEffect.Bob, true, s, NoDoor));
        }

        private bool _plainPosed;

        /// <summary>
        /// True while this slime draws plain: far from the view camera, and in no special pose (dance, eat, wiggle, shake, nap wake, bounce,
        /// casino watch, door play). The host's hop is unchanged; only squash, shake, face and the turn are skipped.
        /// </summary>
        private bool PlainNow()
        {
            var h = _hopper;
            if (h == null || _sync == null || h.DetailWeight > 0f || _pose.Active || _wiggled || _shaking) return false;
            if (h.DoorSqueezing || h.DoorShotting || h.DoorFading || h.OpeningHoldWidth.Value > 0f) return false;
            float t = Time.time;
            if (t < _wiggleUntil || t < _danceUntil || t < _casinoLeanUntil || _sync.EmoteDancing.Value || _sync.DistractDancing.Value) return false;
            if (t - _bounceStart < SlimeSquash.BounceSeconds || _wakeShow != WakeShow.None) return false;
            return true;
        }

        private void UpdateEmotion()
        {
            if (_sync == null || _bodyRenderer == null) return;
            int e = _sync.Emotion.Value;
            // Hurt and scared faces win over the open mouth.
            bool open = EatShow.OpenMouthShown((SlimeEmotion)e, _pose.MouthOpen);
            if (e == _shownEmotion && open == _shownOpen) return;
            _shownEmotion = e;
            _shownOpen = open;
            SlimeVisualFactory.SetFace(_bodyRenderer, _sync.SlimeKind, (SlimeEmotion)e, open, BabySlimeRegistration.DonorMaterial);
        }

        private void Build()
        {
            var pivotGo = new GameObject("Visual");
            _pivot = pivotGo.transform;
            _pivot.SetParent(transform, false);
            _pivot.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            _shownEmotion = _sync!.Emotion.Value;
            var body = SlimeVisualFactory.Build(_pivot, _sync.SlimeKind, BabySlimeRegistration.DonorMaterial, (SlimeEmotion)_shownEmotion);
            _body = body.transform;
            _bodyRenderer = body.GetComponent<Renderer>();
            _decor = body.GetComponent<SlimeDecorView>();
            if (_decor != null && _decor.HasPocket) _decor.SetLoaded(_sync.Goo != null && _sync.Goo.HasPackedCargo);
            if (_decor != null) _decor.Distracting = () => _sync != null && _sync.Distracting.Value;
            _bodyBase = _body.localPosition;
            _bodyScaleBase = _body.localScale;
            _bodyRotBase = _body.localRotation;
            _bodyRotPose = _bodyRotBase;
            if (_item != null) _item.mainObjectRenderer = body.GetComponent<MeshRenderer>();
            if (_sync.SlimeKind == SlimeType.Lantern && GetComponent<LanternGlow>() == null) gameObject.AddComponent<LanternGlow>();
            _scale = TargetScale();
            _built = true;
            if (GoodForBusinessPlugin.ModConfig.EatingAnimation.Value)
                SlimeVisualFactory.Prewarm(_sync.SlimeKind, BabySlimeRegistration.DonorMaterial);
            else SlimeVisualFactory.PrewarmAsleep(_sync.SlimeKind, BabySlimeRegistration.DonorMaterial);
        }
    }
}
