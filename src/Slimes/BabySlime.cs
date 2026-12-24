using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Cosmetic part of the baby slime. Runs on every peer. It parents to the ship, builds the look,
    /// turns to the nearest player and bobs. It is not an enemy and it has no colliders that block.
    /// </summary>
    public class BabySlime : MonoBehaviour
    {
        private SlimeNetworkSync? _sync;
        private Transform? _body;
        private Renderer? _bodyRenderer;
        private int _shownEmotion;
        private Vector3 _bodyBase;
        private bool _built;
        private float _phase;
        private InteractTrigger? _trigger;
        private ScanNodeProperties? _scan;
        private AudioSource? _audio;
        private bool _iconTried;
        private float _scale = 1f;
        private static AudioClip? _eatClip;
        private const float GrownScale = 4f;

        private void Start()
        {
            _sync = GetComponent<SlimeNetworkSync>();
            _phase = Random.value * 6.28f;
            _trigger = GetComponentInChildren<InteractTrigger>(true);
            _scan = GetComponentInChildren<ScanNodeProperties>(true);
            _audio = GetComponent<AudioSource>();
            if (_trigger != null) _trigger.onInteract.AddListener(OnInteract);
            _sync.FedEvent += OnFed;
        }

        private void OnDestroy()
        {
            if (_sync != null) _sync.FedEvent -= OnFed;
            if (_trigger != null) _trigger.onInteract.RemoveListener(OnInteract);
        }

        /// <summary>The local player pressed the interact key on the slime. Ask the host to feed.</summary>
        private void OnInteract(PlayerControllerB player)
        {
            if (_sync == null || !_sync.IsSpawned) return;
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (player != local || local == null) return;
            var held = local.currentlyHeldObjectServer;
            if (HeldItems.CheckFeed(held, _sync.Grown.Value) != FeedVerdict.Ok) return;
            _sync.FeedServerRpc(held.NetworkObject);
        }

        private void OnFed(bool grewNow)
        {
            if (_audio == null) return;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null)
                _audio.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
            var clip = grewNow ? HUDManager.Instance?.levelIncreaseSFX : FindEatClip();
            if (clip != null) _audio.PlayOneShot(clip);
        }

        private static AudioClip? FindEatClip()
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

        private void UpdateFeedState()
        {
            if (_sync == null) return;
            bool grown = _sync.Grown.Value;
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            var verdict = HeldItems.CheckFeed(local != null ? local.currentlyHeldObjectServer : null, grown);
            if (_trigger != null)
            {
                _trigger.interactable = verdict == FeedVerdict.Ok;
                _trigger.hoverTip = FeedRules.TipFor(FeedVerdict.Ok);
                _trigger.disabledHoverTip = FeedRules.TipFor(verdict);
                if (!_iconTried && _trigger.hoverIcon == null)
                {
                    _iconTried = true;
                    foreach (var t in FindObjectsOfType<InteractTrigger>())
                    {
                        if (t != _trigger && t.hoverIcon != null)
                        {
                            _trigger.hoverIcon = t.hoverIcon;
                            _trigger.disabledHoverIcon = t.disabledHoverIcon;
                            break;
                        }
                    }
                }
            }
            if (_scan != null)
            {
                _scan.headerText = (grown ? "" : "Baby ") + Growth.KindName(_sync.SlimeKind);
                _scan.subText = Growth.ScanText(_sync.Fed.Value, _sync.Cost.Value, grown);
            }
            float want = grown ? GrownScale : 1f;
            _scale = Mathf.MoveTowards(_scale, want, (GrownScale - 1f) * Time.deltaTime);
            transform.localScale = Vector3.one * _scale;
        }

        private void Update()
        {
            if (_sync == null || !_sync.IsSpawned) return;
            var round = StartOfRound.Instance;
            if (round == null) return;

            if (!_built)
            {
                if (_sync.SlimeKind == SlimeType.None) return;
                Build(round);
            }

            UpdateFeedState();
            UpdateEmotion();

            // Placement is local to the ship, so it follows the ship in flight.
            transform.localPosition = _sync.ShipLocalPosition.Value;

            var target = NearestPlayerPosition(round);
            if (target.HasValue)
            {
                var flat = target.Value - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f)
                {
                    var want = Quaternion.LookRotation(flat, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, want, 4f * Time.deltaTime);
                }
            }

            if (_body != null)
                _body.localPosition = _bodyBase + new Vector3(0f, 0.02f * Mathf.Abs(Mathf.Sin(Time.time * 1.5f * Mathf.PI + _phase)), 0f);
        }

        private void UpdateEmotion()
        {
            if (_sync == null || _bodyRenderer == null) return;
            int e = _sync.Emotion.Value;
            if (e == _shownEmotion) return;
            _shownEmotion = e;
            SlimeVisualFactory.SetEmotion(_bodyRenderer, _sync.SlimeKind, (SlimeEmotion)e, BabySlimeRegistration.DonorMaterial);
        }

        private void Build(StartOfRound round)
        {
            if (round.elevatorTransform != null)
                transform.SetParent(round.elevatorTransform, false);
            transform.localPosition = _sync!.ShipLocalPosition.Value;
            transform.localRotation = Quaternion.Euler(0f, _sync.ShipLocalYaw.Value, 0f);
            _shownEmotion = _sync.Emotion.Value;
            _body = SlimeVisualFactory.Build(transform, _sync.SlimeKind, BabySlimeRegistration.DonorMaterial, (SlimeEmotion)_shownEmotion).transform;
            _bodyRenderer = _body.GetComponent<Renderer>();
            _bodyBase = _body.localPosition;
            _built = true;
        }

        private Vector3? NearestPlayerPosition(StartOfRound round)
        {
            Vector3? best = null;
            float bestSq = float.MaxValue;
            var players = round.allPlayerScripts;
            if (players == null) return null;
            foreach (var p in players)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = p.transform.position; }
            }
            return best;
        }
    }
}
