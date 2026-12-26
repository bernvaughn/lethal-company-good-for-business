using System.Collections;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Bees
{
    /// <summary>
    /// A grown Bee Lover slime takes one free bee hive a day. The slime hops out, is gone for TripSeconds,
    /// then the host removes the hive and its bees and the slime spits a Slimed Beehive onto the ship floor.
    /// Host logic: <see cref="HostTick"/> and <see cref="Trip"/>. Every peer runs the hop, sound and hiding.
    /// </summary>
    public class BeeLoverAbility : NetworkBehaviour
    {
        /// <summary>Host only. One per round. Reset when a day starts.</summary>
        public static readonly BeeHuntClaims Claims = new BeeHuntClaims();

        private const float CheckSeconds = 2f;
        private const float HopSeconds = 0.3f;
        private const float HopHeight = 0.8f;

        private BusinessGooAI? _goo;
        private SlimeNetworkSync? _sync;
        private Coroutine? _trip;
        private float _nextCheck;
        private float _hopTimer = -1f;
        private Transform? _visual;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<Collider> _hiddenCols = new List<Collider>();

        /// <summary>Host only. True while a trip runs, after the day's job is done, or while a free hive is left.</summary>
        public bool HasWork { get; private set; }

        public static bool HasWorkFor(BusinessGooAI goo)
        {
            var a = goo != null ? goo.GetComponent<BeeLoverAbility>() : null;
            return a != null && a.HasWork;
        }

        private void Awake()
        {
            _goo = GetComponent<BusinessGooAI>();
            _sync = GetComponent<SlimeNetworkSync>();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                Claims.Release((int)NetworkObjectId);
                if (_trip != null) StopCoroutine(_trip);
                _trip = null;
            }
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsServer || _goo == null || _sync == null || _trip != null) return;
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckSeconds;
            HostTick();
        }

        private static bool Landed()
        {
            var round = StartOfRound.Instance;
            return round != null && round.shipHasLanded && !round.shipIsLeaving && !round.inShipPhase;
        }

        private static HiveView View(RedLocustBees bees)
        {
            var hive = bees != null ? bees.hive : null;
            return new HiveView
            {
                Id = bees != null && bees.NetworkObject != null ? (int)bees.NetworkObject.NetworkObjectId : 0,
                Exists = bees != null && bees.NetworkObject != null && bees.NetworkObject.IsSpawned && hive != null && hive.NetworkObject != null && hive.NetworkObject.IsSpawned,
                Held = hive != null && (hive.isHeld || hive.isHeldByEnemy),
                InShip = hive != null && (hive.isInShipRoom || hive.isInElevator),
                BeesAlive = bees != null && !bees.isEnemyDead,
            };
        }

        private static List<HiveView> Hives(out Dictionary<int, RedLocustBees> byId)
        {
            byId = new Dictionary<int, RedLocustBees>();
            var list = new List<HiveView>();
            foreach (var bees in FindObjectsOfType<RedLocustBees>())
            {
                var v = View(bees);
                if (v.Id == 0) continue;
                byId[v.Id] = bees;
                list.Add(v);
            }
            return list;
        }

        private void HostTick()
        {
            if (_sync!.SlimeKind != SlimeType.BeeLover || !_sync.Grown.Value) return;
            if (_goo!.AbilityUsedToday) { HasWork = true; return; }
            if (_sync.IsCaptured || _goo.IsAway || _goo.isEnemyDead || !Landed()) { HasWork = false; return; }
            var hives = Hives(out _);
            bool tooBig = _goo.IsTooBig;
            if (tooBig)
            {
                var all = Claims.TryClaimAll((int)NetworkObjectId, _goo.AbilityUsedToday, hives);
                int free = 0;
                foreach (var h in hives) if (h.IsFree) free++;
                HasWork = all != null || free > 0;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value && all != null)
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Bee Lover (too big) starts a trip: {all.Count} free hive(s) found.");
                if (all == null) return;
                _trip = StartCoroutine(Trip(all));
                return;
            }
            var claimed = Claims.TryClaim((int)NetworkObjectId, _goo.AbilityUsedToday, hives);
            HasWork = true;
            if (claimed == null) return;
            _trip = StartCoroutine(Trip(new List<int> { claimed.Value }));
        }

        private IEnumerator Trip(List<int> hiveIds)
        {
            HasWork = true;
            int me = (int)NetworkObjectId;
            _goo!.IsAway = true;
            if (_goo.agent != null && _goo.agent.isOnNavMesh) _goo.agent.ResetPath();
            LeaveClientRpc();
            float end = Time.time + GoodForBusinessPlugin.ModConfig.BeeLoverTripSeconds.Value;
            while (Time.time < end)
            {
                var round = StartOfRound.Instance;
                if (round == null || round.shipIsLeaving || !round.shipHasLanded) break;
                yield return null;
            }

            bool spit = false;
            var views = Hives(out var byId);
            var landed = Landed();
            List<int> free;
            if (_goo.IsTooBig) free = Claims.FinishAll(me, views);
            else
            {
                free = new List<int>();
                var now = byId.TryGetValue(hiveIds[0], out var one) ? View(one) : new HiveView { Id = hiveIds[0] };
                if (Claims.Finish(me, now)) free.Add(hiveIds[0]);
            }
            int spat = 0;
            if (landed)
            {
                foreach (var id in free)
                {
                    if (!byId.TryGetValue(id, out var bees) || bees == null) continue;
                    if (RemoveHiveAndSpawnBeehive(bees, spat, free.Count)) spat++;
                }
                if (spat > 0) { spit = true; _goo.AbilityUsedToday = true; }
            }
            if (_goo.IsTooBig && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Bee Lover (too big) trip ends: {hiveIds.Count} hive(s) claimed, {free.Count} still free, {spat} Slimed Beehive(s) spat.");
            HasWork = true;
            _goo.IsAway = false;
            _trip = null;
            ReturnClientRpc(spit);
            if (spit) _goo.Celebrate(DanceReason.BeehiveFound);
        }

        /// <summary>Despawns the hive and the bees the way the game removes them, then spawns the Slimed Beehive.</summary>
        private bool RemoveHiveAndSpawnBeehive(RedLocustBees bees, int index = 0, int count = 1)
        {
            var prefab = SlimedBeehiveRegistration.Prefab;
            var round = StartOfRound.Instance;
            if (prefab == null || round == null || round.elevatorTransform == null) return false;
            var hive = bees.hive;
            if (hive != null && hive.NetworkObject != null && hive.NetworkObject.IsSpawned)
                hive.NetworkObject.Despawn(true);
            // The zap effect and the sounds are children of the bees object, so this removes them too.
            if (RoundManager.Instance != null && bees.NetworkObject != null && bees.NetworkObject.IsSpawned)
                RoundManager.Instance.DespawnEnemyOnServer(bees.NetworkObject);

            var pos = transform.position + transform.forward * 0.6f;
            // A too-big slime that roams outside puts the hive on the deck, so it is not marked in-ship on the ground.
            if (_goo != null && _goo.IsTooBig && !_goo.OnDeck(round)) pos = _goo.DeckPoint(round);
            if (count > 1)
            {
                float ang = index * Mathf.PI * 2f / count;
                pos += new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.7f;
            }
            if (Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out var hit, 4f, StartOfRound.Instance.collidersAndRoomMaskAndDefault))
                pos = hit.point + Vector3.up * 0.1f;
            var go = Instantiate(prefab, pos, Quaternion.identity);
            var item = go.GetComponent<SlimedBeehiveItem>();
            var no = go.GetComponent<NetworkObject>();
            no.Spawn();
            go.transform.SetParent(round.elevatorTransform, true);
            item.PlaceInShipClientRpc();
            var bc = GoodForBusinessPlugin.ModConfig;
            int value = StageBonus.BeehiveValueFor(bc.SlimedBeehiveValuePerSizeStage.Value, bc.SlimedBeehiveValue.Value, _sync!.Goo != null ? _sync.Goo.SizeStage.Value : 0);
            item.SetScrapValue(value);
            if (RoundManager.Instance != null)
                RoundManager.Instance.SyncScrapValuesClientRpc(new[] { new NetworkObjectReference(no) }, new[] { value });
            return true;
        }

        /// <summary>True on every peer while this slime is away on a trip. The terminal roster reads it.</summary>
        public bool Away { get; private set; }

        [ClientRpc]
        private void LeaveClientRpc()
        {
            Away = true;
            PlaySound(false);
            _hopTimer = 0f;
            StartCoroutine(HideAfterHop());
        }

        [ClientRpc]
        private void ReturnClientRpc(bool spit)
        {
            Away = false;
            SetShown(true);
            _hopTimer = 0f;
            PlaySound(spit);
        }

        private IEnumerator HideAfterHop()
        {
            yield return new WaitForSeconds(HopSeconds);
            SetShown(false);
        }

        private void SetShown(bool shown)
        {
            if (shown)
            {
                foreach (var r in _hidden) if (r != null) r.enabled = true;
                foreach (var c in _hiddenCols) if (c != null) c.enabled = true;
                _hidden.Clear();
                _hiddenCols.Clear();
                return;
            }
            _hidden.Clear();
            _hiddenCols.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                r.enabled = false;
                _hidden.Add(r);
            }
            foreach (var c in GetComponentsInChildren<Collider>(false))
            {
                if (!c.enabled) continue;
                if (c.GetComponent<ScanNodeProperties>() == null && c.GetComponent<EnemyAICollisionDetect>() == null) continue;
                c.enabled = false;
                _hiddenCols.Add(c);
            }
        }

        private void PlaySound(bool spit)
        {
            var src = GetComponent<AudioSource>();
            if (src == null) return;
            var round = StartOfRound.Instance;
            if (round != null && round.ship3DAudio != null) src.outputAudioMixerGroup = round.ship3DAudio.outputAudioMixerGroup;
            var clip = BabySlime.FindEatClip();
            if (clip != null) src.PlayOneShot(clip, spit ? 1f : 0.8f);
        }

        // Runs after BabySlime has set the look position, so the hop adds to the bob.
        private void LateUpdate()
        {
            if (_hopTimer < 0f) return;
            _hopTimer += Time.deltaTime;
            if (_visual == null) _visual = transform.Find("Visual");
            if (_visual != null)
            {
                float t = Mathf.Clamp01(_hopTimer / HopSeconds);
                _visual.localPosition += Vector3.up * (Mathf.Sin(t * Mathf.PI) * HopHeight);
            }
            if (_hopTimer >= HopSeconds) _hopTimer = -1f;
        }
    }
}
