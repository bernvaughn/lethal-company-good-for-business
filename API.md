# Good for Business API

Other mods can ask about slimes, react to what happens to them and make a few requests. They do not need this mod's private code.

- Class: `GoodForBusiness.GoodForBusinessAPI`, in `GoodForBusiness.dll`.
- Plugin GUID: `com.bernvaughn.GoodForBusiness`.
- Names are a promise. Later versions only add to them. `ApiVersion` goes up by one when they do.
- Every call is safe with `null`, with a non-slime object and before a round starts. Queries then give `false`, `null`, `0` or an empty list. No call throws.
- A slime is identified by its `GameObject`. A baby is a held item (`GrabbableObject`). A grown slime is an `EnemyAI` (`Business Goo`). Most members also take a `GrabbableObject` or an `EnemyAI`.
- A baby that grows is **replaced** by a new `GameObject`. Listen to `OnBecameCreature` to follow it. It fires off the ship too.

## Version

```csharp
int v = GoodForBusinessAPI.ApiVersion; // 3
```

`ApiVersion` is a property, not a `const`. Your mod reads the installed value at run time.

## Which side runs what

| Group | Runs on | Notes |
|---|---|---|
| Queries | Every player's game | Same answer on the host and on every client. |
| Requests | Host only | Return `false` on a client or when refused. |
| Events | Every player's game | Raised on the Unity main thread. |
| `AddNeverEatTest` | Every player's game | Add it on every game, so the tip and the host agree. |
| `AddWanderBlockTest` | Host reads it | Add it on every game for simplicity. |

## What you can ask (queries)

| Member | Result |
|---|---|
| `IsSlime(obj)` | True for a living, spawned slime (baby or grown). |
| `IsSlimeEgg(obj)` | True for a spawned slime egg that is not hatching. |
| `GetAllSlimes()` | A new `List<GameObject>` of every living slime. Never null. |
| `GetKind(slime)` | `SlimeKind`: `None` (0), `Equipment` (1), `BeeLover` (2), `Medic` (3), `Lantern` (4), `Scout` (5), `Rescue` (9), `Porter` (10), `Scavenger` (11), `Casino` (12), `Distraction` (13), `Cooking` (14), `Forager` (15). IDs 6, 7 and 8 are retired. New values go at the end. |
| `GetSizeStage(slime)` | 0 for a baby. 1 for a grown baby item. A grown creature is 1 plus its size stage. The stage can go above 3 when `StageGrowthCosts` has more entries. `Capture` refuses a slime that is too big for the ship door (see `IsTooBigForShip`). |
| `GetSizeFactor(slime)` | The slime's own size, 0.5 to 1.5. 0 for a non-slime. |
| `IsTooBigForShip(slime)` | True for a grown slime at a size stage that is too big for the ship door (set by the `DoorLimitStage` setting). Same answer on every player's game. False for a baby and a non-slime. `Capture` refuses it. |
| `CanHold(slime, kind)` | True when `HoldHostile` or `HoldFriendly` (by `SlimeHold` kind) would succeed now. Same rule as the call. |
| `GetHold(slime)` | `SlimeHold.None`, `Hostile` or `Friendly`. |
| `GetHolder(slime)` | The holder id. `""` for a creature carrying a baby with no call. null when not held. |

Note: an idle grown slime may ride on another slime by itself. It then reads as a friendly hold whose holder id is this mod's GUID (`com.bernvaughn.GoodForBusiness`). `HoldHostile` or `HoldFriendly` from your mod takes such a rider: it hops off first. Do not use that id as your own.
| `CanCapture(slime)` | Old name of `CanHold(slime, Hostile)`. True when `Capture` would succeed now. No side effect. It uses the same rule as `Capture`. False for a captured slime, a non-slime and every refused state below. On a client it follows the host by about one network tick, and it says no until the host has sent its first answer. |
| `GetRadius(slime)` | World radius of the slime's body in metres, so you can fit something round it. 0 for a non-slime. It changes as the slime grows or shrinks. |
| `GetGrowthProgress(slime, out fed, out cost)` | True for a slime. `fed` and `cost` are the host's numbers. |
| `GetEmotion(slime)` | `SlimeEmotion`: `Happy` (0), `Excited`, `Sad`, `Scared`, `Hurt`, `Watching` (6, a Casino Slime that watches a game: wide eyes with a highlight and a small open "ooh" mouth). |
| `IsCaptured(slime)` | Old name: true while `GetHold` is `Hostile`. |
| `GetCaptor(slime)` | The captor's plugin GUID, or `null`. |
| `IsAboardShip(slime)` | True when the slime is inside the ship. |
| `GetBabyState(baby)` | One `int` with everything about a baby: kind, growth, grown flag and size (the value the game saves with the item). 0 for a non-baby. A real baby is never 0. |

## What you can do (requests, host only)

| Member | Result |
|---|---|
| `Feed(slime, amount)` | Adds growth as if scrap of that value was fed. A hurt grown slime heals first, and only the rest counts toward growth. Refused for a full, dead or captured slime, when `amount` is 0 or less, or before the first landing of a session while the host setting `[General] WaitForFirstLanding` (default true) is on. |
| `Hurt(slime, damage)` | Hits a grown slime through the normal damage path. A baby has no health, so it is refused. A hurt slime looks smaller and regrows over time. |
| `Kill(slime)` | Kills a grown slime. The normal death message shows. |
| `SetEmotion(slime, emotion, seconds)` | Shows a face for 0 to 600 seconds, then goes back to the mod's own choice. `Happy` is refused. |
| `HoldHostile(slime, holderId)` | Hostile hold: the old `Capture`. Scared face. The holder parents and moves it. Refused whenever `CanHold` is false. See "Capturing a slime". |
| `HoldFriendly(slime, holderId)` | Friendly hold: happy face. A baby may be marked before or after the carry starts. A grown slime is not moved by the mod; the holder parents it. |
| `HoldFriendly(slime, holderId, seatHost, seatLocal)` | Grown slime only. Pins the rider to `seatLocal` in the space of the spawned `NetworkObject` on `seatHost` (or its parent), drawn from network state on every player's game. |
| `ReleaseHold(slime, holderId)` | Ends a hold of either kind. Only the holder's id works. |
| `Wiggle(slime)` | A short happy wiggle of a friendly baby on every player's game. The holder mod calls it when its creature lands a leap. The mod also does it by itself when the holder was fast and stops. |
| `SpawnBaby(state, position)` | Spawns the baby that a `GetBabyState` value describes and returns its `GameObject`. Null when refused: not host, no round running (in orbit), a position with NaN or infinity. It uses the normal spawn path, so `OnHatched` fires for the new object. A baby with the grown flag becomes a creature as after a save load, but only after the first landing of the session while `WaitForFirstLanding` is on. |
| `Capture(slime, captorId)` | Old name of `HoldHostile`. |
| `Release(slime, captorId)` | Old name: gives back a hostile hold. Only the captor's id works. |

### The two holds

| | Hostile hold | Friendly hold |
|---|---|---|
| Face | Scared | Happy |
| Baby | Held like an item (`isHeldByEnemy`, `parentObject`). The mod does not move it. A player cannot pick it up or feed it. | Same carry. A player can pick it up (this ends the hold, `OnHoldReleased`) and feed it. Idle animations run. |
| Grown slime | The holder parents and moves it. | The holder moves it, or it rides on a seat (`HoldFriendly` with a seat). |
| Baby grows | Waits until released (explicit call). A carried one drops first. | Leaves the hold by itself, placed next to the holder, then grows. |
| Take-off inside the ship | Released | Stays aboard, still held |
| Take-off outside | Grown slime: left behind, with the notice. Baby: left outside like an item, no notice | Grown slime: released and recalled like any slime. Baby: left outside like an item, no notice |

- Any creature that carries a baby with no API call is a hostile hold with holder id `""`. This covers a hoarding bug. `GetHold` says `Hostile`, `OnHeld` and `OnCaptured` fire, and it ends when the carry ends. `HoldFriendly` on it makes it friendly. Only an explicit hold (a real id) stops the mod from driving the slime.
- Both holds also end by themselves at round end, when the holder or seat object is destroyed or despawned, and when the slime dies. A hold is never saved; a slime saved while held is saved at the holder's position, not held.
- A long hold does not stop growth, hunger or timers. Nothing teleports the slime away.

### Capture rules

- `captorId` is your plugin GUID. It must not be empty or blank, at most 100 characters and 120 bytes.
- `Capture` is refused (one rule, shared with `CanCapture`) when the slime is:
  - already captured (even by you), dead, or dying;
  - at the too-big stage;
  - held by a player or by a monster, or a Bee Lover away on its hive trip;
  - in a launch, a super jump (wind-up or flight), or a flight out of the ship;
  - in the landing descent (the ship is coming down, so it is refused for every slime);
  - crossing a mineshaft shaft;
  - floating in orbit or on the ship roof, or on the orbit chain;
  - during the ship recall before take-off.
- On a client `Capture` always returns `false`. Call it on the host.
- A captured slime drops its job. A Porter, Forager or Scavenger puts its load down where it stands. A Distraction Slime lets its monster go. A Cooking Slime keeps what it holds. A Lantern Slime keeps its light on. On `Release` the slime starts fresh: idle, with no old trip.
- `Release` un-parents the slime if needed, puts it on the nearest valid floor or NavMesh point and lets it behave normally again.
- A captured slime is released by itself when the round ends. It is also released when the parent object that your mod put it under is destroyed or despawned.
- At take-off, a captured slime that is **inside the ship** is released. A **grown** slime left **outside** is left behind, with the message "Your X Slime was left behind." **Babies never produce a lost notice**: a baby outside at take-off, in any hold, is handled like an item left outside (no notice, nothing recorded). `OnReleased` is raised first for the one released.
- Capture is never saved. After a reload no slime is captured.

### Capturing a slime: what your mod must do

1. **Ask first.** Call `CanCapture(slime)`, then `Capture(slime, yourGuid)` on the host. Check the result. A slime can become busy between the two calls.
2. **Host parents and moves it.** Only the host can change the parent of a networked object. Move or parent the slime's `GameObject` on the host. The mod adds no position sync for a captured slime: if you move it, make sure the move reaches every client (for example parent it to a networked object that you move), and test it on a client.
3. **Fit it.** Use `GetRadius(slime)` to place it so that it does not sink into your object. Read it again if the slime may grow.
4. **What the slime ignores while held.** It does not wander, hop, take a job, answer a monster hit, a Medic bite or a feed, or walk back to the ship at the recall. It shows the scared face. A captured baby cannot be picked up. `Feed` is refused for it.
5. **How it ends.** Your mod calls `Release`. Or the parent object that you put it under is destroyed or despawned. Or the round ends. Or the ship takes off: inside the ship it is released, outside a grown slime is left behind (a baby is left like an item). Listen to `OnReleased` to stop your own code in every case.

## A baby that waits on a moon

A mod can leave a baby behind with its own creature and bring it back on a later visit. Nothing depends on the old `GameObject`.

1. As the ship starts to leave, read `GetBabyState(baby)` and keep the `int`.
2. On a later visit, on the host, call `SpawnBaby(state, position)`.
3. Call `HoldFriendly(newBaby, yourGuid)` on the result.

- The bit layout of the state only gains bits and never moves them, so old values stay readable. A retired kind (6, 7, 8), an unknown kind or a garbage value gives a plain Equipment baby (fed 0, not grown, normal size). It never throws and never gives nothing.
- **Babies never produce a lost notice.** "Your X Slime was left behind" is only for a grown slime in a hostile hold. A baby outside at take-off is handled like an item left outside: no notice, nothing recorded. It may be a loot bug nest baby that was never the crew's.
- Not play-tested.

## Hooks

```csharp
GoodForBusinessAPI.AddNeverEatTest(item => item.name.Contains("QuestItem"));
GoodForBusinessAPI.AddWanderBlockTest(point => Vector3.Distance(point, trap) < 10f);
```

- `AddNeverEatTest` / `RemoveNeverEatTest`: a slime refuses any item for which `test(GrabbableObject)` is true.
- `AddWanderBlockTest` / `RemoveWanderBlockTest`: a slime does not choose to wander to a spot for which `test(Vector3)` is true. It tries a few spots, then waits.
- A test that throws counts as `false`, and the error is logged.
- Add each test once. Keep the same delegate to remove it.

## Events

All events run on the Unity main thread on every player's game. If a listener throws, the error is logged and the other listeners still run.

| Event | Arguments |
|---|---|
| `OnHatched` | `GameObject slime` |
| `OnFed` | `GameObject slime, string itemName, int amount` |
| `OnGrew` | `GameObject slime, int newStage` |
| `OnHurt` | `GameObject slime, int damage` |
| `OnDied` | `GameObject slime, SlimeKind kind`. Fires when the death starts. The slime then swells and bursts into goo (or shrinks when `DeathBurst` is false). |
| `OnDeathFinished` | `GameObject slime, SlimeKind kind, GameObject? deadSlime`. Fires when the shrink ends, just before the slime is despawned. `deadSlime` is the "Dead Slime" item, or null when none was left. The Dead Slime is a scrap item, not a slime. |
| `OnEmotionChanged` | `GameObject slime, SlimeEmotion emotion` |
| `OnHeld` | `GameObject slime, string holderId, SlimeHold kind` |
| `OnHoldReleased` | `GameObject slime, string holderId, SlimeHold kind`. Every ending, including a player's pickup. |
| `OnCaptured` | Old name for a hostile `OnHeld`: `GameObject slime, string captorId`. The id is `""` for a creature carrying a baby. |
| `OnReleased` | Old name for a hostile `OnHoldReleased`. |
| `OnBecameCreature` | `GameObject baby, GameObject creature` |
| `OnHappyDance` | `GameObject slime, SlimeKind kind, DanceReason reason`. Fires on every player's game when a slime starts the 6 second happy dance. Reason 1 is retired. `DanceReason`: `ItemMade` (0, Equipment), `MedicBite` (2), `ScoutReachedMain` (3), `BeehiveFound` (4, the Bee Lover slimed a hive), `LanternInside` (5), `GrewStage` (6), `BecameGrown` (7), `Rescued` (8, a Rescue Slime cut a player down), `CasinoJackpot` (9, a Casino Slime cheers a casino jackpot), `AteFromMedic` (10, a hurt slime ate from a giant Medic), `Distracting` (11, a Distraction Slime dances to draw a monster; fires once per lure), `LandedOnMoon` (12, a too-big slime lands from orbit; a 2.5 second dance), `ScoutUnlockedDoor` (13, a grown Scout unlocked a door; a 1 second wiggle). New values go at the end. |

## Soft dependency example

Check `Chainloader.PluginInfos`, then call from a separate class marked `NoInlining`. Your mod then loads without Good for Business.

```csharp
[BepInPlugin("com.example.softdependency", "Soft Dependency Example", "1.0.0")]
[BepInDependency("com.bernvaughn.GoodForBusiness", BepInDependency.DependencyFlags.SoftDependency)]
public class ExamplePlugin : BaseUnityPlugin
{
    private void Start()
    {
        if (!Chainloader.PluginInfos.ContainsKey("com.bernvaughn.GoodForBusiness")) return;
        GoodForBusinessLink.Hook(Logger);
    }
}

internal static class GoodForBusinessLink
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Hook(ManualLogSource log)
    {
        log.LogInfo($"API version {GoodForBusiness.GoodForBusinessAPI.ApiVersion}");
        GoodForBusiness.GoodForBusinessAPI.OnCaptured += (slime, who) => log.LogInfo($"Captured by {who}");
    }
}
```

The full, compiling sample is in `examples/SoftDependencyExample/`. It also has a friendly holder: on the host, F9 pins the nearest grown slime to the local player for 10 s with `HoldFriendly` (seat), calls `Wiggle` once and stops on `OnHoldReleased`. It also has a tiny captor: on the host, F8 holds the nearest slime that `CanCapture` allows at `GetRadius + 1` m above its start for 10 s, then calls `Release`. It stops early on `OnReleased`. On the host, F7 keeps the `GetBabyState` of the nearest baby, and a second F7 calls `SpawnBaby` in front of the player and `HoldFriendly` on the result. CI builds it. It is never packaged.

To compile against the API, reference `GoodForBusiness.dll` from the installed mod.
