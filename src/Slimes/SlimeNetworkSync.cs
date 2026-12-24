using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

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

        /// <summary>Sticky. Once true it stays true, even if the cost rises later.</summary>
        public readonly NetworkVariable<bool> Grown = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>The face to show, as a SlimeEmotion value. Only the host writes it.</summary>
        public readonly NetworkVariable<int> Emotion = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Personal size factor, rolled once by the host at hatch. Read it through PersonalSize.</summary>
        public readonly NetworkVariable<float> SizeFactor = new NetworkVariable<float>(
            1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>
        /// Personal size factor, always 0.5 to 1.5. The wander story reads it through SlimeSize.Bravery.
        /// The too-big story reads it through SlimeSize.ClampForDoor.
        /// </summary>
        public float PersonalSize => SlimeSize.Sanitize(SizeFactor.Value);

        private const float FeedRange = 4f;
        private const float EmotionTick = 0.25f;
        private readonly SlimeEmotionState _emotions = new SlimeEmotionState();
        private float _nextEmotionTick;
        private readonly HashSet<ulong> _eating = new HashSet<ulong>();
        private float _nextCheck;
        private float _nextBite;

        /// <summary>True when this slime takes no more food: a grown slime, except a Medic below its cost.</summary>
        public bool IsFull => !MedicBites.AcceptsFood(SlimeKind, Grown.Value, Fed.Value, Cost.Value);

        /// <summary>How big the slime looks, 0 (baby size) to 1 (grown size).</summary>
        public float SizeFill => MedicBites.Fill(SlimeKind, Grown.Value, Fed.Value, Cost.Value);

        /// <summary>Raised on every peer after a bite.</summary>
        public event System.Action? BittenEvent;

        /// <summary>Raised on every peer after a feed. The argument is true when the slime grew on this feed.</summary>
        public event System.Action<bool>? FedEvent;

        public SlimeType SlimeKind => (SlimeType)Kind.Value;

        private bool _hasPending;
        private SlimeType _pendingKind;
        private int _pendingFed;
        private bool _pendingGrown;
        private float _pendingSize = 1f;

        /// <summary>Host only. Call before Spawn().</summary>
        public void Init(SlimeType kind, int cost) => Init(kind, cost, 1f);

        public void Init(SlimeType kind, int cost, float sizeFactor)
        {
            SizeFactor.Value = SlimeSize.Sanitize(sizeFactor);
            Kind.Value = (int)kind;
            Cost.Value = cost;
        }

        /// <summary>
        /// Host only. Stores the state read from a ship save. Vanilla loads item data around Spawn(),
        /// so apply it now when spawned, otherwise in OnNetworkSpawn.
        /// </summary>
        public void SetPendingSave(SlimeType kind, int fed, bool grown) => SetPendingSave(kind, fed, grown, 1f);

        public void SetPendingSave(SlimeType kind, int fed, bool grown, float sizeFactor)
        {
            _pendingSize = sizeFactor;
            _hasPending = true;
            _pendingKind = kind;
            _pendingFed = fed;
            _pendingGrown = grown;
            if (IsSpawned && IsServer) ApplyPending();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer && _hasPending) ApplyPending();
        }

        private void ApplyPending()
        {
            _hasPending = false;
            Kind.Value = (int)_pendingKind;
            Cost.Value = ConfiguredCost();
            SizeFactor.Value = SlimeSize.Sanitize(_pendingSize);
            Fed.Value = _pendingFed;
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

        private void PublishEmotion()
        {
            int now = (int)_emotions.Current(Time.time);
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
            PublishEmotion();
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;
            TickEmotion();
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 1f;
            int cost = ConfiguredCost();
            if (Cost.Value != cost) Cost.Value = cost;
            if (!Grown.Value && Growth.IsGrown(Fed.Value, Cost.Value))
                Grown.Value = true;
            TryBecomeCreature();
        }

        /// <summary>Host only. A grown baby item in the ship, not held, turns into a creature.</summary>
        private void TryBecomeCreature()
        {
            var item = GetComponent<BabySlimeItem>();
            if (item == null || !Grown.Value || item.isHeld || item.isHeldByEnemy) return;
            var round = StartOfRound.Instance;
            if (round == null || round.shipInnerRoomBounds == null) return;
            if (!round.shipInnerRoomBounds.bounds.Contains(transform.position)) return;
            GooSpawner.FromBaby(this);
        }

        /// <summary>A player asks to feed the item in their hand.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void FeedServerRpc(NetworkObjectReference itemRef, ServerRpcParams rpcParams = default)
        {
            var round = StartOfRound.Instance;
            if (round == null || !itemRef.TryGet(out var itemObj)) return;
            var item = itemObj.GetComponent<GrabbableObject>();
            if (item == null) return;

            PlayerControllerB? sender = null;
            foreach (var p in round.allPlayerScripts)
            {
                if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
            }
            if (sender == null || !sender.isPlayerControlled || sender.isPlayerDead) return;
            if (sender.currentlyHeldObjectServer != item) return;
            if ((sender.transform.position - transform.position).sqrMagnitude > FeedRange * FeedRange) return;
            if (!_eating.Add(itemObj.NetworkObjectId)) return;

            if (HeldItems.CheckFeed(item, IsFull) != FeedVerdict.Ok)
            {
                _eating.Remove(itemObj.NetworkObjectId);
                return;
            }

            bool food = FoodCheck.IsFood(item);
            int mult = GoodForBusinessPlugin.ModConfig.FoodMultiplier.Value;
            int value = FoodRules.FedAmount(item.scrapValue, food, mult);
            bool grewNow = ApplyFed(value, FoodRules.BonusApplies(food, mult) ? $" (food x{mult})" : "");

            FedClientRpc((int)sender.playerClientId, itemRef, grewNow);
            if (itemObj.IsSpawned) itemObj.Despawn();
            _eating.Remove(itemObj.NetworkObjectId);
        }

        /// <summary>A player asks to eat a bite. The host checks it, shrinks the slime and tells every peer to heal.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void BiteServerRpc(ServerRpcParams rpcParams = default)
        {
            var round = StartOfRound.Instance;
            if (round == null || Time.time < _nextBite) return;
            PlayerControllerB? sender = null;
            foreach (var p in round.allPlayerScripts)
            {
                if (p != null && p.actualClientId == rpcParams.Receive.SenderClientId) { sender = p; break; }
            }
            if (sender == null || !sender.isPlayerControlled) return;
            if ((sender.transform.position - transform.position).sqrMagnitude > FeedRange * FeedRange) return;
            var verdict = MedicBites.Check(SlimeKind, Grown.Value, Fed.Value, sender.health, MedicBites.MaxPlayerHealth, sender.isPlayerDead);
            if (verdict != BiteVerdict.Ok) return;

            var cfg = GoodForBusinessPlugin.ModConfig;
            _nextBite = Time.time + 0.5f;
            Fed.Value = MedicBites.FedAfterBite(Fed.Value, Cost.Value, cfg.MedicBiteSteps.Value);
            int heal = cfg.MedicBiteHeal.Value;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Medic bite heals {heal}, slime now {Fed.Value} / {Cost.Value}.");
            BitClientRpc((int)sender.playerClientId, heal);
        }

        /// <summary>Runs on every peer. Heals the player and plays the bite sound.</summary>
        [ClientRpc]
        public void BitClientRpc(int playerIndex, int heal)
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

        /// <summary>Host only. Adds scrap value to the total fed. Returns true when the slime grew on this feed.</summary>
        private bool ApplyFed(int value, string note = "")
        {
            Fed.Value = Growth.AddFed(Fed.Value, value);
            bool grewNow = !Grown.Value && Growth.IsGrown(Fed.Value, Cost.Value);
            if (grewNow) Grown.Value = true;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime fed {value}{note}, now {Fed.Value} / {Cost.Value}{(grewNow ? " (grown)" : "")}.");
            return grewNow;
        }

        /// <summary>Host only. Test hotkey. Feeds exactly the cost left. Returns false when the slime does not grow.</summary>
        public bool GrowOneStage()
        {
            if (!IsServer || !IsSpawned) return false;
            if (!TestHotkeys.ShouldGrow(IsSpawned, SlimeKind, Grown.Value)) return false;
            bool grewNow = ApplyFed(TestHotkeys.FeedToGrow(Fed.Value, Cost.Value));
            FedClientRpc(-1, default, grewNow);
            return true;
        }

        /// <summary>Runs on every peer. Removes the item from the holder's slot and plays the sounds.</summary>
        [ClientRpc]
        public void FedClientRpc(int playerIndex, NetworkObjectReference itemRef, bool grewNow)
        {
            var round = StartOfRound.Instance;
            if (round != null && itemRef.TryGet(out var itemObj) && playerIndex >= 0 && playerIndex < round.allPlayerScripts.Length)
            {
                var item = itemObj.GetComponent<GrabbableObject>();
                if (item != null) HeldItems.RemoveFromHolder(round.allPlayerScripts[playerIndex], item);
            }
            FedEvent?.Invoke(grewNow);
        }

        /// <summary>Runs on every peer. Puts a spat-out item on the ship floor with value 0.</summary>
        [ClientRpc]
        public void SpitItemClientRpc(NetworkObjectReference itemRef)
        {
            if (!itemRef.TryGet(out var obj)) return;
            var item = obj.GetComponent<GrabbableObject>();
            var round = StartOfRound.Instance;
            if (item == null) return;
            if (round != null && round.elevatorTransform != null) item.transform.SetParent(round.elevatorTransform, true);
            item.isInElevator = true;
            item.isInShipRoom = true;
            item.hasHitGround = true;
            item.reachedFloorTarget = true;
            item.fallTime = 1f;
            item.startFallingPosition = item.transform.localPosition;
            item.targetFloorPosition = item.transform.localPosition;
            item.SetScrapValue(0);
        }
    }
}
