using System;
using System.Collections.Generic;
using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness
{
    /// <summary>
    /// The public API for other mods. Names here are a promise: later versions only add to them,
    /// and <see cref="ApiVersion"/> goes up by one when they do. No call throws. See API.md.
    /// A slime is identified by its GameObject: a baby is a held item, a grown slime is an EnemyAI.
    /// </summary>
    public static partial class GoodForBusinessAPI
    {
        // ---- Internals ----

        private static readonly TestList<GrabbableObject> NeverEat = new TestList<GrabbableObject>();
        private static readonly TestList<Vector3> WanderBlock = new TestList<Vector3>();

        private static void LogError(Exception e)
        {
            try { ModLog.WarnEvery($"API problem: {e}"); }
            catch { /* the log may not exist yet */ }
        }

        private static T Guard<T>(Func<T> body, T fallback)
        {
            try { return body(); }
            catch (Exception e) { LogError(e); return fallback; }
        }

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        private static SlimeNetworkSync? Resolve(GameObject? obj)
        {
            if (obj == null) return null;
            var sync = obj.GetComponent<SlimeNetworkSync>();
            if (sync == null || !sync.IsSpawned || sync.SlimeKind == Core.SlimeType.None) return null;
            return sync;
        }

        private static BusinessGooAI? Creature(SlimeNetworkSync sync) => sync.GetComponent<BusinessGooAI>();

        private static bool IsDead(SlimeNetworkSync sync)
        {
            var goo = Creature(sync);
            return goo != null && goo.isEnemyDead;
        }

        internal static bool IsNeverEatByApi(GrabbableObject item) => NeverEat.AnyTrue(item, LogError);

        internal static bool IsWanderBlocked(Vector3 point) => WanderBlock.AnyTrue(point, LogError);

        // ---- Queries (every player's game) ----

        public static bool IsSlime(GameObject? obj) => Guard(() => Resolve(obj) != null, false);
        public static bool IsSlime(GrabbableObject? obj) => obj != null && IsSlime(obj.gameObject);
        public static bool IsSlime(EnemyAI? obj) => obj != null && IsSlime(obj.gameObject);

        public static bool IsSlimeEgg(GameObject? obj) => Guard(() =>
        {
            if (obj == null) return false;
            var egg = obj.GetComponent<SlimeEggItem>();
            return egg != null && egg.IsSpawned && !egg.IsHatching;
        }, false);
        public static bool IsSlimeEgg(GrabbableObject? obj) => obj != null && IsSlimeEgg(obj.gameObject);

        /// <summary>A new list of every living slime, babies and grown. Never null.</summary>
        public static List<GameObject> GetAllSlimes() => Guard(() =>
        {
            var list = new List<GameObject>();
            foreach (var sync in SlimeNetworkSync.All)
                if (sync != null && sync.IsSpawned && !IsDead(sync)) list.Add(sync.gameObject);
            return list;
        }, new List<GameObject>());

        public static SlimeKind GetKind(GameObject? slime) => Guard(() => { var s = Resolve(slime); return s == null ? SlimeKind.None : ToApi(s.SlimeKind); }, SlimeKind.None);
        public static SlimeKind GetKind(GrabbableObject? slime) => slime == null ? SlimeKind.None : GetKind(slime.gameObject);
        public static SlimeKind GetKind(EnemyAI? slime) => slime == null ? SlimeKind.None : GetKind(slime.gameObject);

        /// <summary>0 is a baby. A grown baby item is 1. A grown creature is 1 plus its size stage. 0 for a non-slime.</summary>
        public static int GetSizeStage(GameObject? slime) => Guard(() =>
        {
            var s = Resolve(slime);
            if (s == null) return 0;
            var goo = Creature(s);
            if (goo != null) return 1 + goo.SizeStage.Value;
            return s.Grown.Value ? 1 : 0;
        }, 0);
        public static int GetSizeStage(GrabbableObject? slime) => slime == null ? 0 : GetSizeStage(slime.gameObject);
        public static int GetSizeStage(EnemyAI? slime) => slime == null ? 0 : GetSizeStage(slime.gameObject);
        public static float GetSizeFactor(EnemyAI? slime) => slime == null ? 0f : GetSizeFactor(slime.gameObject);

        /// <summary>This slime's own size factor, 0.5 to 1.5. 0 for a non-slime.</summary>
        public static float GetSizeFactor(GameObject? slime) => Guard(() => { var s = Resolve(slime); return s == null ? 0f : s.PersonalSize; }, 0f);
        public static float GetSizeFactor(GrabbableObject? slime) => slime == null ? 0f : GetSizeFactor(slime.gameObject);

        /// <summary>True when this slime is at a size stage that is too big for the ship door. Same answer on every player's game. False for a non-slime.</summary>
        public static bool IsTooBigForShip(GameObject? slime) => Guard(() => { var s = Resolve(slime); var goo = s != null ? Creature(s) : null; return goo != null && goo.IsTooBig; }, false);
        public static bool IsTooBigForShip(GrabbableObject? slime) => slime != null && IsTooBigForShip(slime.gameObject);
        public static bool IsTooBigForShip(EnemyAI? slime) => slime == null ? false : IsTooBigForShip(slime.gameObject);

        /// <summary>
        /// True when HoldHostile would succeed on the host now. The old name for CanHold(slime, SlimeHold.Hostile).
        /// </summary>
        public static bool CanCapture(GameObject? slime) => CanHold(slime, SlimeHold.Hostile);
        public static bool CanCapture(GrabbableObject? slime) => slime != null && CanCapture(slime.gameObject);
        public static bool CanCapture(EnemyAI? slime) => slime != null && CanCapture(slime.gameObject);

        /// <summary>
        /// True when HoldHostile or HoldFriendly (by kind) would succeed on the host now. It has no side effect.
        /// On a client it follows the host by about one network tick. False for a non-slime, a held slime, and every state a hold refuses.
        /// </summary>
        public static bool CanHold(GameObject? slime, SlimeHold kind) => Guard(() =>
        {
            var s = Resolve(slime);
            return s != null && s.CanHold(FromApi(kind));
        }, false);
        public static bool CanHold(GrabbableObject? slime, SlimeHold kind) => slime != null && CanHold(slime.gameObject, kind);
        public static bool CanHold(EnemyAI? slime, SlimeHold kind) => slime != null && CanHold(slime.gameObject, kind);

        /// <summary>
        /// Everything about a baby in one int: kind, growth, grown flag and size. It is the same packed value the game saves with the item.
        /// Give it to SpawnBaby later to make the same baby again. Works on every player's game. 0 for a non-baby (a grown creature, an egg, anything else).
        /// Nothing may rely on the baby's GameObject surviving the round: keep this value, not the object.
        /// </summary>
        public static int GetBabyState(GameObject? baby) => Guard(() =>
        {
            var s = Resolve(baby);
            var item = s != null ? s.GetComponent<BabySlimeItem>() : null;
            return item == null || Creature(s!) != null ? 0 : item.GetItemDataToSave();
        }, 0);
        public static int GetBabyState(GrabbableObject? baby) => baby == null ? 0 : GetBabyState(baby.gameObject);

        /// <summary>
        /// Host only. Spawns the baby described by a GetBabyState value at a world position, through the normal spawn path, and returns its GameObject.
        /// Returns null when not the host, when no round is running (the ship is in orbit), when the game is not ready, or when the position is not a real point.
        /// An old value, a retired kind or garbage never fails: it gives a plain Equipment baby. Call HoldFriendly on the result if you want to carry it.
        /// </summary>
        public static GameObject? SpawnBaby(int state, Vector3 position) => Guard<GameObject?>(() =>
        {
            var round = StartOfRound.Instance;
            var prefab = GoodForBusiness.Slimes.BabySlimeRegistration.Prefab;
            if (!IsHost || round == null || prefab == null || round.elevatorTransform == null || round.inShipPhase) return null;
            if (!BabySlimeSave.PositionOk(position.x, position.y, position.z)) return null;
            BabySlimeSave.Resolve(state, out var kind, out int fed, out bool grown, out float size);
            bool inShip = round.shipInnerRoomBounds != null && GoodForBusiness.Slimes.ShipClearance.InShip(position);
            EggHatcher.SpawnBaby(round, prefab, kind, position, inShip, out var sync);
            sync.SetPendingSave(kind, fed, grown, size);
            return sync.gameObject;
        }, null);

        /// <summary>World radius of the slime's body in metres, so a captor can fit something round it. 0 for a non-slime.</summary>
        public static float GetRadius(GameObject? slime) => Guard(() =>
        {
            var s = Resolve(slime);
            if (s == null) return 0f;
            var goo = Creature(s);
            if (goo != null) return GoodForBusiness.Slimes.EquipmentDrop.BodyRadius(goo);
            var baby = s.GetComponent<GoodForBusiness.Slimes.BabySlime>();
            return baby != null ? baby.WorldBodyRadius() : 0f;
        }, 0f);
        public static float GetRadius(GrabbableObject? slime) => slime == null ? 0f : GetRadius(slime.gameObject);
        public static float GetRadius(EnemyAI? slime) => slime == null ? 0f : GetRadius(slime.gameObject);

        /// <summary>The amount fed and the cost to grow. False for a non-slime.</summary>
        public static bool GetGrowthProgress(GameObject? slime, out int fed, out int cost)
        {
            int f = 0, c = 0;
            bool ok = Guard(() =>
            {
                var s = Resolve(slime);
                if (s == null) return false;
                f = s.Fed.Value;
                c = s.Cost.Value;
                return true;
            }, false);
            fed = ok ? f : 0;
            cost = ok ? c : 0;
            return ok;
        }
        public static bool GetGrowthProgress(GrabbableObject? slime, out int fed, out int cost) => GetGrowthProgress(slime != null ? slime.gameObject : null, out fed, out cost);
        public static bool GetGrowthProgress(EnemyAI? slime, out int fed, out int cost) => GetGrowthProgress(slime != null ? slime.gameObject : null, out fed, out cost);

        public static SlimeEmotion GetEmotion(GameObject? slime) => Guard(() => { var s = Resolve(slime); return s == null ? SlimeEmotion.Happy : ToApi((Logic.SlimeEmotion)s.Emotion.Value); }, SlimeEmotion.Happy);
        public static SlimeEmotion GetEmotion(GrabbableObject? slime) => slime == null ? SlimeEmotion.Happy : GetEmotion(slime.gameObject);
        public static SlimeEmotion GetEmotion(EnemyAI? slime) => slime == null ? SlimeEmotion.Happy : GetEmotion(slime.gameObject);

        /// <summary>The old name: true for a hostile hold, including a creature carrying a baby with no call.</summary>
        public static bool IsCaptured(GameObject? slime) => GetHold(slime) == SlimeHold.Hostile;
        public static bool IsCaptured(GrabbableObject? slime) => slime != null && IsCaptured(slime.gameObject);
        public static bool IsCaptured(EnemyAI? slime) => slime != null && IsCaptured(slime.gameObject);

        /// <summary>The old name: the holder id of a hostile hold ("" for a creature carrying a baby with no call), or null when not in a hostile hold.</summary>
        public static string? GetCaptor(GameObject? slime) => GetHold(slime) == SlimeHold.Hostile ? GetHolder(slime) : null;
        public static string? GetCaptor(GrabbableObject? slime) => slime == null ? null : GetCaptor(slime.gameObject);
        public static string? GetCaptor(EnemyAI? slime) => slime == null ? null : GetCaptor(slime.gameObject);

        /// <summary>None, Hostile or Friendly. None for a non-slime.</summary>
        public static SlimeHold GetHold(GameObject? slime) => Guard(() => { var s = Resolve(slime); return s == null ? SlimeHold.None : ToApi(s.HoldKind); }, SlimeHold.None);
        public static SlimeHold GetHold(GrabbableObject? slime) => slime == null ? SlimeHold.None : GetHold(slime.gameObject);
        public static SlimeHold GetHold(EnemyAI? slime) => slime == null ? SlimeHold.None : GetHold(slime.gameObject);

        /// <summary>The id of the holder: "" for a creature carrying a baby with no call. null when the slime is not held or not a slime.</summary>
        public static string? GetHolder(GameObject? slime) => Guard<string?>(() => { var s = Resolve(slime); return s != null && s.IsHeldAny ? s.HolderId : null; }, null);
        public static string? GetHolder(GrabbableObject? slime) => slime == null ? null : GetHolder(slime.gameObject);
        public static string? GetHolder(EnemyAI? slime) => slime == null ? null : GetHolder(slime.gameObject);

        public static bool IsAboardShip(GameObject? slime) => Guard(() =>
        {
            var s = Resolve(slime);
            var round = StartOfRound.Instance;
            return s != null && round != null && round.shipInnerRoomBounds != null && GoodForBusiness.Slimes.ShipClearance.InShip(s.transform.position);
        }, false);
        public static bool IsAboardShip(GrabbableObject? slime) => slime != null && IsAboardShip(slime.gameObject);
        public static bool IsAboardShip(EnemyAI? slime) => slime != null && IsAboardShip(slime.gameObject);

        // ---- Requests (host only) ----

        /// <summary>Adds growth as if scrap of this value was fed. False on a client, for a full, dead or captured slime, or amount 0 or less.</summary>
        public static bool Feed(GameObject? slime, int amount) => Guard(() => { var s = Resolve(slime); return s != null && IsHost && s.FeedFromApi(amount); }, false);
        public static bool Feed(GrabbableObject? slime, int amount) => slime != null && Feed(slime.gameObject, amount);
        public static bool Feed(EnemyAI? slime, int amount) => slime != null && Feed(slime.gameObject, amount);

        /// <summary>Hurts a grown slime through the normal hit path. A baby has no health, so it returns false.</summary>
        public static bool Hurt(GameObject? slime, int damage) => Guard(() =>
        {
            var s = Resolve(slime);
            var goo = s != null ? Creature(s) : null;
            if (goo == null || !IsHost || damage <= 0 || goo.isEnemyDead) return false;
            goo.ApiHit(damage);
            return true;
        }, false);
        public static bool Hurt(EnemyAI? slime, int damage) => slime != null && Hurt(slime.gameObject, damage);

        /// <summary>Kills a grown slime with the normal death message. A baby has no health, so it returns false.</summary>
        public static bool Kill(GameObject? slime) => Guard(() =>
        {
            var s = Resolve(slime);
            var goo = s != null ? Creature(s) : null;
            if (goo == null || !IsHost || goo.isEnemyDead) return false;
            goo.ApiHit(Math.Max(1, goo.enemyHP));
            return true;
        }, false);
        public static bool Kill(EnemyAI? slime) => slime != null && Kill(slime.gameObject);

        /// <summary>Shows a face for 0 to 600 seconds, then the mod goes back to its own choice. Happy is refused.</summary>
        public static bool SetEmotion(GameObject? slime, SlimeEmotion emotion, float seconds) => Guard(() =>
        {
            var s = Resolve(slime);
            if (s == null || !IsHost || emotion == SlimeEmotion.Happy || !(seconds > 0f) || IsDead(s)) return false;
            return s.SetEmotion(FromApi(emotion), Math.Min(seconds, 600f));
        }, false);
        public static bool SetEmotion(GrabbableObject? slime, SlimeEmotion emotion, float seconds) => slime != null && SetEmotion(slime.gameObject, emotion, seconds);
        public static bool SetEmotion(EnemyAI? slime, SlimeEmotion emotion, float seconds) => slime != null && SetEmotion(slime.gameObject, emotion, seconds);

        /// <summary>
        /// Hostile hold: the old Capture. The mod stops moving the slime, it shows the scared face, and the holder parents and moves it.
        /// holderId is your plugin GUID. The slime drops its job. Refused (see CanHold) when already held, dead or dying, too big,
        /// held by a player or (for a grown slime) a monster, away on a trip, mid launch, super jump, landing descent or shaft crossing,
        /// floating in orbit, on the chain, during the ship recall, or when the id is empty or too long.
        /// A baby is held like an item: the holder carries it (isHeldByEnemy, parentObject) and the mod does not move it.
        /// </summary>
        public static bool HoldHostile(GameObject? slime, string? holderId) => Hold(slime, SlimeHold.Hostile, holderId, null, default);
        public static bool HoldHostile(GrabbableObject? slime, string? holderId) => slime != null && HoldHostile(slime.gameObject, holderId);
        public static bool HoldHostile(EnemyAI? slime, string? holderId) => slime != null && HoldHostile(slime.gameObject, holderId);

        /// <summary>
        /// Friendly hold: happy face, a player can pick a baby up out of it, and it can be fed. The same refusals as HoldHostile.
        /// A baby may be marked before or after the carry starts. A grown slime is not moved by the mod; the holder parents it.
        /// </summary>
        public static bool HoldFriendly(GameObject? slime, string? holderId) => Hold(slime, SlimeHold.Friendly, holderId, null, default);
        public static bool HoldFriendly(GrabbableObject? slime, string? holderId) => slime != null && HoldFriendly(slime.gameObject, holderId);
        public static bool HoldFriendly(EnemyAI? slime, string? holderId) => slime != null && HoldFriendly(slime.gameObject, holderId);

        /// <summary>
        /// Friendly hold of a grown slime that rides on a seat: it is pinned to seatLocal in the space of the NetworkObject on seatHost
        /// (or its parent), on every player's game. The host object must be spawned. Refused for a baby (a baby is carried like an item).
        /// </summary>
        public static bool HoldFriendly(GameObject? slime, string? holderId, GameObject? seatHost, Vector3 seatLocal) =>
            seatHost != null && Hold(slime, SlimeHold.Friendly, holderId, seatHost, seatLocal);
        public static bool HoldFriendly(EnemyAI? slime, string? holderId, GameObject? seatHost, Vector3 seatLocal) =>
            slime != null && HoldFriendly(slime.gameObject, holderId, seatHost, seatLocal);

        private static bool Hold(GameObject? slime, SlimeHold kind, string? holderId, GameObject? seatHost, Vector3 seatLocal) => Guard(() =>
        {
            var s = Resolve(slime);
            if (s == null || holderId == null) return false;
            if (seatHost != null && Creature(s) == null) return false;
            return s.TryHold(FromApi(kind), holderId, seatHost, seatLocal);
        }, false);

        /// <summary>The old name of HoldHostile.</summary>
        public static bool Capture(GameObject? slime, string? captorId) => HoldHostile(slime, captorId);
        public static bool Capture(GrabbableObject? slime, string? captorId) => slime != null && HoldHostile(slime.gameObject, captorId);
        public static bool Capture(EnemyAI? slime, string? captorId) => slime != null && HoldHostile(slime.gameObject, captorId);

        /// <summary>Ends a hold of either kind. Only the holder's id releases it. Host only.</summary>
        public static bool ReleaseHold(GameObject? slime, string? holderId) => Guard(() => { var s = Resolve(slime); return s != null && holderId != null && s.TryRelease(holderId, false); }, false);
        public static bool ReleaseHold(GrabbableObject? slime, string? holderId) => slime != null && ReleaseHold(slime.gameObject, holderId);
        public static bool ReleaseHold(EnemyAI? slime, string? holderId) => slime != null && ReleaseHold(slime.gameObject, holderId);

        /// <summary>The old name: gives back a hostile hold only. Only the holder's id releases it.</summary>
        public static bool Release(GameObject? slime, string? captorId) => Guard(() => { var s = Resolve(slime); return s != null && captorId != null && s.TryRelease(captorId, true); }, false);
        public static bool Release(GrabbableObject? slime, string? captorId) => slime != null && Release(slime.gameObject, captorId);
        public static bool Release(EnemyAI? slime, string? captorId) => slime != null && Release(slime.gameObject, captorId);

        /// <summary>Plays the short happy wiggle on every player's game, for a holder that just landed from a leap. Host only. A grown rider ignores it.</summary>
        public static bool Wiggle(GameObject? slime) => Guard(() => { var s = Resolve(slime); return s != null && IsHost && s.HoldKind == HoldKind.Friendly && s.Wiggle(); }, false);
        public static bool Wiggle(GrabbableObject? slime) => slime != null && Wiggle(slime.gameObject);
        public static bool Wiggle(EnemyAI? slime) => slime != null && Wiggle(slime.gameObject);

        // ---- Hooks ----

        /// <summary>A slime refuses any item for which the test returns true. Add it on every player's game.</summary>
        public static void AddNeverEatTest(Func<GrabbableObject, bool>? test) => Guard(() => NeverEat.Add(test), false);
        public static void RemoveNeverEatTest(Func<GrabbableObject, bool>? test) => Guard(() => NeverEat.Remove(test), false);

        /// <summary>Slimes do not choose to wander to a spot for which the test returns true. Only the host reads it.</summary>
        public static void AddWanderBlockTest(Func<Vector3, bool>? test) => Guard(() => WanderBlock.Add(test), false);
        public static void RemoveWanderBlockTest(Func<Vector3, bool>? test) => Guard(() => WanderBlock.Remove(test), false);

        // ---- Events (every player's game, main thread) ----

        public static event Action<GameObject>? OnHatched;
        public static event Action<GameObject, string, int>? OnFed;
        public static event Action<GameObject, int>? OnGrew;
        public static event Action<GameObject, int>? OnHurt;
        /// <summary>Fires when a slime starts to die. It then swells and bursts (or shrinks when DeathBurst is false).</summary>
        public static event Action<GameObject, SlimeKind>? OnDied;
        /// <summary>Fires when the shrink ends. The arguments are the slime, its kind and the Dead Slime item (null when none).</summary>
        public static event Action<GameObject, SlimeKind, GameObject?>? OnDeathFinished;
        public static event Action<GameObject, SlimeEmotion>? OnEmotionChanged;
        /// <summary>The old name of OnHeld for a hostile hold. The id is "" for a creature carrying a baby with no call.</summary>
        public static event Action<GameObject, string>? OnCaptured;
        /// <summary>The old name of OnHoldReleased for a hostile hold.</summary>
        public static event Action<GameObject, string>? OnReleased;
        /// <summary>A slime was held. The arguments are the slime, the holder id ("" for a creature carrying a baby with no call) and the kind.</summary>
        public static event Action<GameObject, string, SlimeHold>? OnHeld;
        /// <summary>A hold ended, by the holder, a player, growth, the round, take-off or the end of the holder. Same arguments as OnHeld.</summary>
        public static event Action<GameObject, string, SlimeHold>? OnHoldReleased;
        /// <summary>A grown baby item is replaced by a new creature object. The arguments are the old and the new GameObject.</summary>
        public static event Action<GameObject, GameObject>? OnBecameCreature;
        /// <summary>A slime starts the happy dance. The arguments are the slime, its kind and the reason.</summary>
        public static event Action<GameObject, SlimeKind, DanceReason>? OnHappyDance;

        internal static void RaiseHatched(GameObject o) => SafeInvoke.Raise(OnHatched, o, LogError);
        internal static void RaiseFed(GameObject o, string item, int amount) => SafeInvoke.Raise(OnFed, o, item, amount, LogError);
        internal static void RaiseGrew(GameObject o, int stage) => SafeInvoke.Raise(OnGrew, o, stage, LogError);
        internal static void RaiseHurt(GameObject o, int damage) => SafeInvoke.Raise(OnHurt, o, damage, LogError);
        internal static void RaiseDeathFinished(GameObject o, SlimeKind kind, GameObject? item) => SafeInvoke.Raise(OnDeathFinished, o, kind, item, LogError);
        internal static void RaiseDied(GameObject o, SlimeKind kind) => SafeInvoke.Raise(OnDied, o, kind, LogError);
        internal static void RaiseEmotionChanged(GameObject o, SlimeEmotion e) => SafeInvoke.Raise(OnEmotionChanged, o, e, LogError);
        internal static void RaiseCaptured(GameObject o, string captor) => SafeInvoke.Raise(OnCaptured, o, captor, LogError);
        internal static void RaiseHeld(GameObject o, string holder, HoldKind kind) => SafeInvoke.Raise(OnHeld, o, holder, ToApi(kind), LogError);
        internal static void RaiseHoldReleased(GameObject o, string holder, HoldKind kind) => SafeInvoke.Raise(OnHoldReleased, o, holder, ToApi(kind), LogError);
        internal static void RaiseReleased(GameObject o, string captor) => SafeInvoke.Raise(OnReleased, o, captor, LogError);
        internal static void RaiseHappyDance(GameObject o, SlimeKind kind, DanceReason reason) => SafeInvoke.Raise(OnHappyDance, o, kind, reason, LogError);
        internal static void RaiseBecameCreature(GameObject baby, GameObject creature) => SafeInvoke.Raise(OnBecameCreature, baby, creature, LogError);
    }
}
