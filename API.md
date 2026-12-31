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
int v = GoodForBusinessAPI.ApiVersion; // 2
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
| `CanCapture(slime)` | True when `Capture` would succeed now. No side effect. It uses the same rule as `Capture`. False for a captured slime, a non-slime and every refused state below. On a client it follows the host by about one network tick, and it says no until the host has sent its first answer. |
| `GetRadius(slime)` | World radius of the slime's body in metres, so you can fit something round it. 0 for a non-slime. It changes as the slime grows or shrinks. |
| `GetGrowthProgress(slime, out fed, out cost)` | True for a slime. `fed` and `cost` are the host's numbers. |
| `GetEmotion(slime)` | `SlimeEmotion`: `Happy` (0), `Excited`, `Sad`, `Scared`, `Hurt`, `Watching` (6, a Casino Slime that watches a game: wide eyes with a highlight and a small open "ooh" mouth). |
| `IsCaptured(slime)` | True while another mod holds the slime. |
| `GetCaptor(slime)` | The captor's plugin GUID, or `null`. |
| `IsAboardShip(slime)` | True when the slime is inside the ship. |

## What you can do (requests, host only)

| Member | Result |
|---|---|
| `Feed(slime, amount)` | Adds growth as if scrap of that value was fed. A hurt grown slime heals first, and only the rest counts toward growth. Refused for a full, dead or captured slime, or when `amount` is 0 or less. |
| `Hurt(slime, damage)` | Hits a grown slime through the normal damage path. A baby has no health, so it is refused. A hurt slime looks smaller and regrows over time. |
| `Kill(slime)` | Kills a grown slime. The normal death message shows. |
| `SetEmotion(slime, emotion, seconds)` | Shows a face for 0 to 600 seconds, then goes back to the mod's own choice. `Happy` is refused. |
| `Capture(slime, captorId)` | Takes hold of the slime. Refused whenever `CanCapture` is false. See "Capturing a slime". |
| `Release(slime, captorId)` | Gives the slime back. Only the captor's id works. |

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
- At take-off, a captured slime that is **inside the ship** is released. One left **outside** is left behind, with the message "Your X Slime was left behind." `OnReleased` is raised first for the one released.
- Capture is never saved. After a reload no slime is captured.

### Capturing a slime: what your mod must do

1. **Ask first.** Call `CanCapture(slime)`, then `Capture(slime, yourGuid)` on the host. Check the result. A slime can become busy between the two calls.
2. **Host parents and moves it.** Only the host can change the parent of a networked object. Move or parent the slime's `GameObject` on the host. The mod adds no position sync for a captured slime: if you move it, make sure the move reaches every client (for example parent it to a networked object that you move), and test it on a client.
3. **Fit it.** Use `GetRadius(slime)` to place it so that it does not sink into your object. Read it again if the slime may grow.
4. **What the slime ignores while held.** It does not wander, hop, take a job, answer a monster hit, a Medic bite or a feed, or walk back to the ship at the recall. It shows the scared face. A captured baby cannot be picked up. `Feed` is refused for it.
5. **How it ends.** Your mod calls `Release`. Or the parent object that you put it under is destroyed or despawned. Or the round ends. Or the ship takes off: inside the ship it is released, outside it is left behind. Listen to `OnReleased` to stop your own code in every case.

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
| `OnCaptured` | `GameObject slime, string captorId` |
| `OnReleased` | `GameObject slime, string captorId` |
| `OnBecameCreature` | `GameObject baby, GameObject creature` |
| `OnHappyDance` | `GameObject slime, SlimeKind kind, DanceReason reason`. Fires on every player's game when a slime starts the 6 second happy dance. Reason 1 is retired. `DanceReason`: `ItemMade` (0, Equipment), `MedicBite` (2), `ScoutReachedMain` (3), `BeehiveFound` (4, the Bee Lover slimed a hive), `LanternInside` (5), `GrewStage` (6), `BecameGrown` (7), `Rescued` (8, a Rescue Slime cut a player down), `CasinoJackpot` (9, a Casino Slime cheers a casino jackpot), `AteFromMedic` (10, a hurt slime ate from a giant Medic), `Distracting` (11, a Distraction Slime dances to draw a monster; fires once per lure), `LandedOnMoon` (12, a too-big slime lands from orbit; a 2.5 second dance). New values go at the end. |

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

The full, compiling sample is in `examples/SoftDependencyExample/`. It also has a tiny captor: on the host, F8 holds the nearest slime that `CanCapture` allows at `GetRadius + 1` m above its start for 10 s, then calls `Release`. It stops early on `OnReleased`. CI builds it. It is never packaged.

To compile against the API, reference `GoodForBusiness.dll` from the installed mod.
