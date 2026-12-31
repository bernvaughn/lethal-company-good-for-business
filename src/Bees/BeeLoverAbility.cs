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
    /// A grown Bee Lover slime takes one free bee hive a day. The slime flies out of the door toward the hive and is hidden once
    /// it is far away. After TripSeconds it flies back in, the host removes the hive and its bees and the slime spits a Slimed Beehive.
    /// Host logic: <see cref="HostTick"/> and <see cref="Trip"/>. Every peer reads <see cref="Phase"/> to hide the body and
    /// switch off the scan node, the feed prompt and the colliders, and shows the HUD tips.
    /// </summary>
    public class BeeLoverAbility : NetworkBehaviour
    {
        /// <summary>Host only. One per round. Reset when a day starts.</summary>
        public static readonly BeeHuntClaims Claims = new BeeHuntClaims();

        private const float CheckSeconds = 2f;

        private BusinessGooAI? _goo;
        private SlimeNetworkSync? _sync;
        private Coroutine? _trip;
        private float _nextCheck;
        private bool _bodyHidden, _collidersOff;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<Collider> _hiddenCols = new List<Collider>();

        /// <summary>Host only. True while a trip runs, after the day's job is done, or while a free hive is left.</summary>
        public bool HasWork { get; private set; }

        private void Awake()
        {
            _goo = GetComponent<BusinessGooAI>();
            _sync = GetComponent<SlimeNetworkSync>();
        }

        /// <summary>The trip phase (a <see cref="BeeTripPhase"/>). The host writes it. A client that joins late reads the right state.</summary>
        public readonly NetworkVariable<int> Phase = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public BeeTripPhase PhaseNow => (BeeTripPhase)Phase.Value;

        /// <summary>True on every peer while this slime is on a trip (leaving, away or returning). The terminal roster reads it.</summary>
        public bool Away => BeeTrip.IsAway(PhaseNow);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Phase.OnValueChanged += OnPhaseChanged;
            ApplyPhase();
        }

        private void OnPhaseChanged(int previous, int current) => ApplyPhase();

        public override void OnNetworkDespawn()
        {
            Phase.OnValueChanged -= OnPhaseChanged;
            if (IsServer)
            {
                Claims.Release((int)NetworkObjectId);
                if (_trip != null) StopCoroutine(_trip);
                _trip = null;
                if (_goo != null) _goo.IsAway = false;
                Phase.Value = (int)BeeTripPhase.Home;
            }
            SetBodyHidden(false);
            SetCollidersOff(false);
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            try
            {
                if (!IsServer || _goo == null || _sync == null || _trip != null) return;
                if (Time.time < _nextCheck) return;
                _nextCheck = Time.time + CheckSeconds;
                HostTick();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BeeLoverAbility.Update", faultEx);
            }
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
            if (_sync.IsCaptured || _goo.IsAway || _goo.isEnemyDead || !Landed() || StartOfRound.Instance.hangarDoorsClosed) { HasWork = false; return; } // a trip starts only once the door is open
            var hives = Hives(out _);
            bool tooBig = _goo.IsTooBig;
            if (tooBig)
            {
                var all = Claims.TryClaimAll((int)NetworkObjectId, _goo.AbilityUsedToday, hives);
                int free = 0;
                foreach (var h in hives) if (h.IsFree) free++;
                HasWork = all != null || free > 0;
                if (ModLog.DebugOn && all != null)
                    ModLog.Debug($"Bee Lover (too big) starts a trip: {all.Count} free hive(s) found.");
                if (all == null) return;
                _trip = StartCoroutine(Trip(all));
                return;
            }
            var claimed = Claims.TryClaim((int)NetworkObjectId, _goo.AbilityUsedToday, hives);
            HasWork = true;
            if (claimed == null) return;
            _trip = StartCoroutine(Trip(new List<int> { claimed.Value }));
        }

        private static bool ShipMustReturn()
        {
            var round = StartOfRound.Instance;
            return round == null || BeeTrip.EarlyReturn(round.shipIsLeaving, round.shipHasLanded);
        }

        private IEnumerator Trip(List<int> hiveIds)
        {
            HasWork = true;
            int me = (int)NetworkObjectId;
            var round = StartOfRound.Instance;
            bool tooBig = _goo!.IsTooBig;
            _goo.IsAway = true;
            if (_goo.agent != null && _goo.agent.isOnNavMesh) _goo.agent.ResetPath();
            // A too-big slime that stands outside comes back to that spot. Otherwise it comes back to the deck.
            Vector3? outsideSpot = tooBig && round != null && !_goo.OnDeck(round) ? transform.position : (Vector3?)null;
            Hives(out var byId0);
            Vector3? nearest = null;
            foreach (var id in hiveIds)
            {
                if (!byId0.TryGetValue(id, out var bees) || bees == null || !View(bees).IsFree) continue;
                var point = bees.hive.transform.position;
                if (!nearest.HasValue || (point - transform.position).sqrMagnitude < (nearest.Value - transform.position).sqrMagnitude)
                    nearest = point;
            }

            Phase.Value = (int)BeeTripPhase.Leaving;
            TripClientRpc(true, 0, false);
            _goo.BeeLeaveFlight(nearest);
            float guard = Time.time + 40f;
            bool early = false;
            while (SlimeLaunch.IsLaunching(_sync) && Time.time < guard)
            {
                if (ShipMustReturn()) { early = true; break; }
                yield return null;
            }
            if (SlimeLaunch.IsLaunching(_sync)) SlimeLaunch.Cancel(_sync);
            _goo.FinishBeeLeave();

            if (!early)
            {
                Phase.Value = (int)BeeTripPhase.Away;
                float end = Time.time + GoodForBusinessPlugin.ModConfig.BeeLoverTripSeconds.Value;
                while (Time.time < end && !ShipMustReturn()) yield return null;
            }

            // Settle the hives exactly as before: the hive goes only when the ship is still landed.
            var views = Hives(out var byId);
            var landed = Landed();
            List<int> free;
            if (tooBig) free = Claims.FinishAll(me, views);
            else
            {
                free = new List<int>();
                var now = byId.TryGetValue(hiveIds[0], out var one) ? View(one) : new HiveView { Id = hiveIds[0] };
                if (Claims.Finish(me, now)) free.Add(hiveIds[0]);
            }
            int toSpit = 0;
            if (landed && SlimedBeehiveRegistration.Prefab != null)
            {
                foreach (var id in free)
                {
                    if (!byId.TryGetValue(id, out var bees) || bees == null) continue;
                    RemoveHive(bees);
                    toSpit++;
                }
            }

            // Fly home from the hive's direction.
            round = StartOfRound.Instance;
            Phase.Value = (int)BeeTripPhase.Returning;
            float flight = round != null ? _goo.BeeReturnFlight(round, outsideSpot, toSpit) : 0f;
            float limit = Time.time + flight + 2f;
            while (SlimeLaunch.IsLaunching(_sync) && Time.time < limit) yield return null;
            if (SlimeLaunch.IsLaunching(_sync))
            {
                SlimeLaunch.Cancel(_sync);
                if (!tooBig) _goo.TeleportToShipIfOutside("bee trip landing timed out");
            }
            bool outside = tooBig && outsideSpot.HasValue && round != null && !round.shipIsLeaving;
            _goo.FinishBeeReturn(outside);

            int spat = 0;
            for (int i = 0; i < toSpit; i++)
                if (SpawnBeehive(i, toSpit)) spat++;
            if (spat > 0) _goo.AbilityUsedToday = true;
            if (tooBig && ModLog.DebugOn)
                ModLog.Debug($"Bee Lover (too big) trip ends: {hiveIds.Count} hive(s) claimed, {free.Count} still free, {spat} Slimed Beehive(s) spat.");
            HasWork = true;
            _goo.IsAway = false;
            _trip = null;
            Phase.Value = (int)BeeTripPhase.Home;
            TripClientRpc(false, spat, spat > 0);
            if (spat > 0) _goo.Celebrate(DanceReason.BeehiveFound);
        }

        /// <summary>Despawns the hive and the bees the way the game removes them.</summary>
        private void RemoveHive(RedLocustBees bees)
        {
            var hive = bees.hive;
            if (hive != null && hive.NetworkObject != null && hive.NetworkObject.IsSpawned)
                hive.NetworkObject.Despawn(true);
            // The zap effect and the sounds are children of the bees object, so this removes them too.
            if (RoundManager.Instance != null && bees.NetworkObject != null && bees.NetworkObject.IsSpawned)
                RoundManager.Instance.DespawnEnemyOnServer(bees.NetworkObject);
        }

        /// <summary>Spawns one Slimed Beehive on the ship floor beside the slime.</summary>
        private bool SpawnBeehive(int index, int count)
        {
            var prefab = SlimedBeehiveRegistration.Prefab;
            var round = StartOfRound.Instance;
            if (prefab == null || round == null || round.elevatorTransform == null) return false;
            var pos = transform.position + transform.forward * 0.6f;
            // A return jump can land beside the door. Put the hive on the deck in that case.
            if (_goo != null && !_goo.OnDeck(round)) pos = _goo.DeckPoint(round);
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

        /// <summary>Every peer. The sound always plays. The crew gets a tip when the slime leaves and when it is back only if the local ShowTripTips is on.</summary>
        [ClientRpc]
        private void TripClientRpc(bool leaving, int spat, bool spit)
        {
            try
            {
                PlaySound(spit);
                var text = BeeTrip.TipFor(leaving, spat, GoodForBusinessPlugin.ModConfig?.BeeLoverShowTripTips.Value ?? false);
                if (text != null) ModTips.Show(BeeTrip.TipHeader, text);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BeeLoverAbility.TripClientRpc", faultEx);
            }
        }

        /// <summary>Hides the body only in the Away phase. Colliders (scan node, feed prompt, body) are off in every phase but Home.</summary>
        private void ApplyPhase()
        {
            var ph = PhaseNow;
            SetBodyHidden(BeeTrip.Hidden(ph));
            SetCollidersOff(!BeeTrip.CollidersOn(ph));
        }

        private void SetBodyHidden(bool hide)
        {
            if (hide == _bodyHidden) return;
            _bodyHidden = hide;
            if (!hide)
            {
                foreach (var r in _hidden) if (r != null) r.enabled = true;
                _hidden.Clear();
                return;
            }
            _hidden.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                r.enabled = false;
                _hidden.Add(r);
            }
        }

        private void SetCollidersOff(bool off)
        {
            if (off == _collidersOff) return;
            _collidersOff = off;
            if (!off)
            {
                foreach (var c in _hiddenCols) if (c != null) c.enabled = true;
                _hiddenCols.Clear();
                return;
            }
            _hiddenCols.Clear();
            foreach (var c in GetComponentsInChildren<Collider>(false))
            {
                if (!c.enabled) continue;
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
    }
}
