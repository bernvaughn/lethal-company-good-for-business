using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A grown Scout picks its own fire exit, unlocks doors near its route and carries keys home.
    /// Host decides. Every player sees the same door, the same carried keys and the same dropped keys.
    /// </summary>
    public partial class BusinessGooAI
    {
        /// <summary>How many keys the Scout carries. Every peer reads it for the scan tag.</summary>
        public readonly NetworkVariable<int> ScoutKeys = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // ---- Own fire exit (host) ----

        private static readonly Dictionary<ulong, int> FireClaims = new Dictionary<ulong, int>();
        private static int _scoutLanding;
        private int _myFireLanding = -1;
        private int _myFireId;
        private Vector3? _myFireOut, _myFireIn, _myFireFwd;
        private bool _firePickPending = true;

        private bool OwnFire => Kind == SlimeType.Scout && !IsTooBig && _myFireId >= 1 && _myFireLanding == _scoutLanding;
        private Vector3? FireOutNow => OwnFire ? _myFireOut : _fireOut;
        private Vector3? FireInNow => OwnFire ? _myFireIn : _fireIn;
        private bool HasFireNow => OwnFire || _hasFire;
        private int FireIdNow => OwnFire ? _myFireId : _fireId;
        private Vector3? FireFwdNow => OwnFire ? _myFireFwd : _fireOutFwd;

        /// <summary>Host. Picks the fire exit for the next walk in. A lap after the wait prefers another exit.</summary>
        private void PickOwnFire(bool lap)
        {
            if (_entrances.Count == 0) return;
            var ids = new List<int>();
            foreach (var e in _entrances) ids.Add(e.id);
            var claims = new Dictionary<int, int>();
            foreach (var c in FireClaims)
            {
                if (c.Key == NetworkObjectId) continue;
                claims[c.Value] = claims.TryGetValue(c.Value, out var n) ? n + 1 : 1;
            }
            int last = lap && _myFireLanding == _scoutLanding ? _myFireId : 0;
            int id = ScoutFirePick.Pick(ids, claims, last, (float)_rng.NextDouble());
            _firePickPending = false;
            _myFireLanding = _scoutLanding;
            _myFireId = 0;
            _myFireOut = _myFireIn = _myFireFwd = null;
            FireClaims.Remove(NetworkObjectId);
            if (id < 1) return;
            foreach (var e in _entrances)
            {
                if (e.id != id) continue;
                _myFireId = id;
                _myFireOut = e.outside;
                _myFireIn = e.inside;
                _myFireFwd = _entranceFwd.TryGetValue(id, out var f) ? f : (Vector3?)null;
                FireClaims[NetworkObjectId] = id;
                if (DebugOn) ModLog.Debug($"Scout picked fire exit {id}.");
                return;
            }
        }

        private void EndScoutTripClaims()
        {
            FireClaims.Remove(NetworkObjectId);
            _firePickPending = true;
        }

        // ---- Landing caches ----

        private static readonly List<DoorLock> ScoutDoors = new List<DoorLock>();
        private static bool _scoutDoorsLoaded;
        private static readonly HashSet<int> GaveUpDoors = new HashSet<int>();
        private static readonly HashSet<int> GaveUpKeys = new HashSet<int>();
        /// <summary>The doors a Scout unlocked this landing. A late joiner gets them again.</summary>
        internal static readonly List<DoorLock> ScoutUnlocked = new List<DoorLock>();

        /// <summary>Clears the door and key memory. Called on each landing and scene change.</summary>
        internal static void ResetScoutLanding()
        {
            _scoutLanding++;
            FireClaims.Clear();
            ScoutDoors.Clear();
            _scoutDoorsLoaded = false;
            GaveUpDoors.Clear();
            GaveUpKeys.Clear();
            ScoutUnlocked.Clear();
        }

        /// <summary>One door lookup per landing, on the host.</summary>
        private static void EnsureScoutDoors()
        {
            if (_scoutDoorsLoaded) return;
            _scoutDoorsLoaded = true;
            ScoutDoors.Clear();
            foreach (var d in FindObjectsOfType<DoorLock>()) if (d != null) ScoutDoors.Add(d);
        }

        // ---- Errands (host) ----

        private ErrandKind _errandKind;
        private DoorLock? _errandDoor;
        private KeyItem? _errandKey;
        private float _errandSince, _nextErrandCheck, _unlockCallAt, _nextErrandGoal;
        private bool _unlockCalled, _errandToggle;
        /// <summary>Errand time leaves the leg timer alone, so the route timeout ignores it.</summary>
        private float _errandStartedAt;

        private static Vector3 DoorSpot(DoorLock d) => d.lockPickerPosition != null ? d.lockPickerPosition.position : d.transform.position;

        private ErrandCandidate Measure(Vector3 target, bool findPath)
        {
            var me = transform.position;
            var c = new ErrandCandidate { Exists = true, FlatMeters = Flat(me, target), Dy = target.y - me.y };
            c.PathMeters = c.FlatMeters;
            if (findPath)
            {
                if (NavLength(me, target, out var len)) c.PathMeters = len;
                else c.Exists = false;
            }
            return c;
        }

        private KeyFacts FactsOf(KeyItem k) => new KeyFacts
        {
            IsKey = k != null,
            Spawned = k != null && k.NetworkObject != null && k.NetworkObject.IsSpawned,
            HeldByPlayer = k != null && k.isHeld,
            HeldByEnemy = k != null && k.isHeldByEnemy,
            HasParent = k != null && k.parentObject != null,
            InShip = k != null && PorterRun.InShipNow(k),
            InFacility = k != null && k.isInFactory,
            ClaimedByOther = k != null && PorterRun.IsClaimed(k),
        };

        /// <summary>The nearest locked door within the side-trip range by flat distance. No path search.</summary>
        private DoorLock? NearestLockedDoor()
        {
            DoorLock? best = null;
            float bestD = ScoutErrand.DoorSideTripMeters;
            var me = transform.position;
            foreach (var d in ScoutDoors)
            {
                if (d == null || !d.isLocked || GaveUpDoors.Contains(d.GetInstanceID())) continue;
                var p = DoorSpot(d);
                if (Mathf.Abs(p.y - me.y) > ScoutErrand.SameLevelMeters) continue;
                float f = Flat(me, p);
                if (f <= bestD) { bestD = f; best = d; }
            }
            return best;
        }

        private KeyItem? NearestKey()
        {
            KeyItem? best = null;
            float bestD = ScoutErrand.KeySideTripMeters;
            var me = transform.position;
            foreach (var k in KeyItemTrackPatch.Live())
            {
                if (k == null || GaveUpKeys.Contains(k.GetInstanceID())) continue;
                if (ScoutKeyRules.TakeWhy(FactsOf(k)) != null) continue;
                var p = k.transform.position;
                if (Mathf.Abs(p.y - me.y) > ScoutErrand.SameLevelMeters) continue;
                float f = Flat(me, p);
                if (f <= bestD) { bestD = f; best = k; }
            }
            return best;
        }

        private void EndErrand(bool keepLegTimer = false)
        {
            if (_errandKind == ErrandKind.None) return;
            _errandKind = ErrandKind.None;
            _errandDoor = null;
            _errandKey = null;
            _unlockCalled = false;
            if (!keepLegTimer) _legSince += Time.time - _errandStartedAt;
        }

        /// <summary>
        /// Host. Runs on the Scout's own tick. Returns true when an errand took the tick. It reads no wider than
        /// one path per check: the side trips use flat distance first and one path to the nearest thing.
        /// </summary>
        private bool ScoutErrandTick(ScoutAction action)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool walking = action == ScoutAction.GoToMain || action == ScoutAction.GoToStart;
            bool free = InFacility && walking && !_jf.Active && !ShipRecall.Active;
            if (!free)
            {
                if (_errandKind != ErrandKind.None) EndErrand();
                return false;
            }
            bool doors = cfg.ScoutUnlocksDoors.Value, keys = cfg.ScoutCollectsKeys.Value;
            if (!doors && !keys) { EndErrand(); return false; }
            if (_errandKind == ErrandKind.None)
            {
                if (Time.time < _nextErrandCheck) return false;
                _nextErrandCheck = Time.time + ScoutErrand.CheckIntervalSeconds;
                EnsureScoutDoors();
                var door = doors ? NearestLockedDoor() : null;
                var key = keys ? NearestKey() : null;
                if (door == null && key == null) return false;
                // One path per check. With both in range the two kinds take turns.
                _errandToggle = !_errandToggle;
                bool useDoor = ScoutErrand.WhichToMeasure(door != null, key != null, _errandToggle) == ErrandKind.Door;
                var input = new ErrandInput { UnlocksDoors = doors, CollectsKeys = keys, FreeToRun = true };
                if (useDoor) input.Door = Measure(DoorSpot(door!), true);
                else input.Key = Measure(key!.transform.position, true);
                var kind = ScoutErrand.Choose(input);
                if (kind == ErrandKind.None)
                {
                    if (useDoor && !input.Door.Exists) GaveUpDoors.Add(door!.GetInstanceID());
                    else if (!useDoor && !input.Key.Exists) GaveUpKeys.Add(key!.GetInstanceID());
                    return false;
                }
                _errandKind = kind;
                _errandDoor = useDoor ? door : null;
                _errandKey = useDoor ? null : key;
                _errandSince = _errandStartedAt = Time.time;
                _unlockCalled = false;
                _nextErrandGoal = 0f;
                LogWhere(useDoor ? "going to unlock a door" : "going to pick up a key");
            }
            return RunErrand(doors, keys);
        }

        private bool RunErrand(bool doors, bool keys)
        {
            bool isDoor = _errandKind == ErrandKind.Door;
            var door = _errandDoor;
            var key = _errandKey;
            bool gone = isDoor ? door == null : key == null || ScoutKeyRules.TakeWhy(FactsOf(key)) != null;
            var input = new ErrandInput
            {
                UnlocksDoors = doors, CollectsKeys = keys, FreeToRun = true, Current = _errandKind,
                SecondsInErrand = Time.time - _errandSince, UnlockCalled = _unlockCalled,
                DoorStillLocked = door != null && door.isLocked,
                SecondsSinceUnlockCall = Time.time - _unlockCallAt,
            };
            if (!gone)
            {
                var c = Measure(isDoor ? DoorSpot(door!) : key!.transform.position, false);
                if (isDoor) input.Door = c; else input.Key = c;
            }
            var step = ScoutErrand.Step(input);
            switch (step)
            {
                case ErrandAction.Walk:
                    if (Time.time >= _nextErrandGoal)
                    {
                        _nextErrandGoal = Time.time + 1.5f;
                        SetGoal3(isDoor ? DoorSpot(door!) : key!.transform.position, false);
                    }
                    return true;
                case ErrandAction.Unlock:
                    _unlockCalled = true;
                    _unlockCallAt = Time.time;
                    if (!UnlockDoorNow(door!)) { GaveUpDoors.Add(door!.GetInstanceID()); FinishErrand(); return false; }
                    return true;
                case ErrandAction.TakeKey:
                    TakeScoutKey(key!);
                    FinishErrand();
                    return true;
                case ErrandAction.GiveUp:
                    if (isDoor && door != null) GaveUpDoors.Add(door.GetInstanceID());
                    if (!isDoor && key != null) GaveUpKeys.Add(key.GetInstanceID());
                    LogWhere("gave up an errand and went on");
                    FinishErrand();
                    return false;
                default:
                    // The unlock worked.
                    if (isDoor && _unlockCalled)
                    {
                        Celebrate(DanceReason.ScoutUnlockedDoor, 1f);
                        FinishErrand();
                        return true;
                    }
                    FinishErrand();
                    return false;
            }
        }

        /// <summary>The errand is over: the route goal is set again.</summary>
        private void FinishErrand()
        {
            EndErrand();
            var g = ScoutGoal(_leg == ScoutLeg.None ? ScoutLeg.ToMain : _leg);
            if (g.HasValue) SetGoal3(g.Value, false);
        }

        // ---- Unlock ----

        /// <summary>Host. The game's own unlock path: every player sees and hears the door unlock. No key is used.</summary>
        private bool UnlockDoorNow(DoorLock door)
        {
            try
            {
                if (door.NetworkObject == null || !door.NetworkObject.IsSpawned) return false;
                door.UnlockDoorSyncWithServer();
                door.OpenDoorAsEnemyServerRpc();
                var twin = door.twinDoor;
                if (twin != null && twin.isLocked && twin.NetworkObject != null && twin.NetworkObject.IsSpawned)
                {
                    twin.UnlockDoorSyncWithServer();
                    twin.OpenDoorAsEnemyServerRpc();
                }
                if (!ScoutUnlocked.Contains(door)) ScoutUnlocked.Add(door);
                if (DebugOn) ModLog.Debug("Scout unlocked a door.");
                return true;
            }
            catch (Exception e)
            {
                ModLog.WarnEvery("Scout could not unlock a door: " + e.Message);
                return false;
            }
        }

        // ---- Keys ----

        private readonly List<KeyItem> _scoutKeys = new List<KeyItem>();
        private readonly Dictionary<KeyItem, List<Renderer>> _hiddenKeys = new Dictionary<KeyItem, List<Renderer>>();
        private readonly List<Transform> _keyPoints = new List<Transform>();

        /// <summary>Host. The Scout takes a loose key and carries it. The key is not eaten, used or counted as food.</summary>
        private void TakeScoutKey(KeyItem key)
        {
            if (ScoutKeyRules.TakeWhy(FactsOf(key)) != null) return;
            _scoutKeys.Add(key);
            ScoutKeys.Value = _scoutKeys.Count;
            ScoutKeyClientRpc(key.NetworkObject, _scoutKeys.Count - 1, true, Vector3.zero, false);
            if (DebugOn) ModLog.Debug($"Scout took a key ({_scoutKeys.Count} carried).");
        }

        private Transform KeyPoint(int slot)
        {
            int s = Mathf.Min(slot, ScoutKeyRules.ShownKeys - 1);
            while (_keyPoints.Count <= s)
            {
                var go = new GameObject("ScoutKey" + _keyPoints.Count);
                go.transform.SetParent(transform, false);
                _keyPoints.Add(go.transform);
            }
            float r = EquipmentDrop.BodyRadius(this);
            float h = EquipmentDrop.BodyHeight(this);
            var p = ScoutKeyRules.HatSlot(s);
            var t = _keyPoints[s];
            t.position = transform.position + new Vector3(p.x * r, p.y * h, p.z * r);
            return t;
        }

        /// <summary>Every peer. A key rides on the hat band, or drops to the floor at a spot. Safe to repeat for a late joiner.</summary>
        [ClientRpc]
        internal void ScoutKeyClientRpc(NetworkObjectReference keyRef, int slot, bool take, Vector3 spot, bool aboard, ClientRpcParams rpcParams = default)
        {
            try
            {
                _ = rpcParams; // read by the generated RPC code: targets one client
                if (!keyRef.TryGet(out var obj)) return;
                var item = obj.GetComponent<KeyItem>();
                if (item == null) return;
                if (take)
                {
                    item.parentObject = KeyPoint(slot);
                    item.isHeldByEnemy = true;
                    item.hasHitGround = false;
                    item.EnablePhysics(false);
                    if (!ScoutKeyRules.Shown(slot) && !_hiddenKeys.ContainsKey(item))
                    {
                        var rs = new List<Renderer>();
                        foreach (var r in item.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; rs.Add(r); }
                        _hiddenKeys[item] = rs;
                    }
                    return;
                }
                if (_hiddenKeys.TryGetValue(item, out var hidden))
                {
                    foreach (var r in hidden) if (r != null) r.enabled = true;
                    _hiddenKeys.Remove(item);
                }
                SlimeCarry.DropItem(item, spot, aboard);
            }
            catch (Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.ScoutKeyClientRpc", faultEx, this);
            }
        }

        /// <summary>Host. Sends the carried keys to one late joiner. Returns how many.</summary>
        internal int ResendScoutKeysTo(ClientRpcParams target)
        {
            int sent = 0;
            for (int i = 0; i < _scoutKeys.Count; i++)
            {
                var k = _scoutKeys[i];
                if (k == null || k.NetworkObject == null || !k.NetworkObject.IsSpawned) continue;
                ScoutKeyClientRpc(k.NetworkObject, i, true, Vector3.zero, false, target);
                sent++;
            }
            return sent;
        }

        /// <summary>
        /// Host. Puts every carried key on the floor, each on its own spot. On the ship floor when the Scout is aboard,
        /// else where it stands. Each key is a normal item again.
        /// </summary>
        internal void DropScoutKeys(string why)
        {
            if (!IsServer || _scoutKeys.Count == 0) return;
            var round = StartOfRound.Instance;
            bool aboard = round != null && IsAboard(round);
            var chosen = new List<(float x, float z)>();
            var origin = transform.position;
            float radius = round != null ? EquipmentDrop.BodyRadius(this) : 0.6f;
            var fallback = ScoutKeyRules.DropOffsets(_scoutKeys.Count, radius);
            for (int i = 0; i < _scoutKeys.Count; i++)
            {
                var k = _scoutKeys[i];
                if (k == null || k.NetworkObject == null || !k.NetworkObject.IsSpawned) continue;
                Vector3 spot = origin + (i < fallback.Count ? new Vector3(fallback[i].x, 0f, fallback[i].z) : Vector3.zero);
                if (round != null)
                {
                    for (int tries = 0; tries < 6; tries++)
                    {
                        var s = EquipmentDrop.FindSpot(origin, origin + Vector3.up * 0.4f, radius, aboard, round, out _);
                        if (ScoutKeyRules.TooClose(chosen, s.x, s.z)) continue;
                        spot = s;
                        break;
                    }
                }
                chosen.Add((spot.x, spot.z));
                var local = aboard && round != null && round.elevatorTransform != null ? round.elevatorTransform.InverseTransformPoint(spot) : spot;
                try { ScoutKeyClientRpc(k.NetworkObject, i, false, local, aboard); }
                catch (Exception e) { ModLog.WarnEvery("Scout key drop failed: " + e.Message); }
            }
            if (DebugOn) ModLog.Debug($"Scout dropped {_scoutKeys.Count} key(s) ({why}, aboard {aboard}).");
            _scoutKeys.Clear();
            ScoutKeys.Value = 0;
        }

        /// <summary>Host. Every tick of a Scout with keys: aboard again, or too big now, so the keys go down.</summary>
        private void ScoutKeysHomeCheck(StartOfRound round)
        {
            if (_scoutKeys.Count == 0) return;
            bool tooBig = IsTooBig;
            if (ScoutKeyRules.DropNow(_scoutKeys.Count, tooBig, InFacility, tooBig || IsAboard(round))) DropScoutKeys(tooBig ? "grew too big" : "aboard");
        }
    }
}
