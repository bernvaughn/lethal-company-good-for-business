# Internals

Notes for developers. Players do not need them.

## Frame budget

A napping slime runs nothing of its own. `NapHost` checks it twice a second (`nap check` and `nap zzz` in the `Frame window` line, target under 0.01 ms per napper per frame) and runs the herd ticks (`BusinessGooAI.HerdTick`). The landing summary shows `napping avg`. `Tests/NapBenchmarkTests.cs` counts the work. Idle for the clock means `NapIdleMode`: `Mode.Idle`, or `Mode.Out` with no trip goal (a launched grown slime), or a giant resting near the ship. A wander hop keeps a running clock (`NapClock.NoteHop`). A due slime that the rule refuses is counted per `NapRefusal` reason: Debug line `Nap refused (<reason>)` once per reason per 30 s, totals in the Frame window line. A changed signal version or watch distance runs one AI interval asleep (a probe, `NapRules.ProbeSeconds`); the slime wakes as `Job: <counter>` only when that interval did something other than idle. A stack base with riders may nap; its riders show `Napping` (same network bool, not in `NapHost`) and wake with it. The heartbeat shows `stacked R, napping N`. The wake look is `NapWake` (pure): the host maps the reason to a `WakeShow` (`NapWake.ShowFor`), writes `SlimeNetworkSync.WakeShow` before `Napping` goes false, and each peer plays it (`BabySlime.StartWakeShow`); the host never waits for it. The Debug line `Slime nap end (<reason>, wake show <kind>)` names it. A player near (`Player` wake at 4 m, `Player` refusal at 6 m) and a close look (`Look`, `NapRules.LookWakesNapper`; off the ship a look wakes after `NapRules.LookHoldSeconds`, counted by `NapRules.LookHold` on the looking client) are off for a slime on the ship or floating in orbit (`NapRules.OnShip`); a too-big slime landed on the deck counts as outside.

The target, landed, with 30 grown slimes (set in `FrameCost`, no setting):

| Role | Mod average per frame | Longest mod frame |
| --- | --- | --- |
| Host | 4 ms | 20 ms |
| Client | 1 ms | 5 ms |

"Mod" means every timed system, the untimed code of each `Update` and `LateUpdate` included (each has a root timer). Timers run on the host and on clients, with `DebugLogging` on. Every line names the role.

- `Frame window (host, N frames): ...` every 5 s: mod total average and maximum, and each system.
- `Frame cost (host): ...` when a frame is over 50 ms, at most once per second.
- `Long call <system> <ms> ms, step ...` for one mod call over 50 ms. `Long frame <ms> ms, mod <ms> ms, GC gen0 +a gen1 +b gen2 +c` for a real frame over 150 ms: a GC count change means a collection. The window line ends with `alloc N KB/frame`.
- Per-frame cost rules: a resting slime sleeps (`WakeWheel`), plans go through `PlanQueue` (1 ms per frame) and `RouteFollow` (one plan per goal), scene scans go through `ItemSnapshot` (one per 2 s). `Tests/HerdBenchmarkTests.cs` guards the counted work in CI (drive calls, A* expansions, plans, scans, bytes). It prints the time and never asserts it.
- Floor jump search rules: an idle slime with no trip never searches (`FloorSearchGate.NeedsTarget`). The landing spot list is shared per map version and floor pair (`FloorSpotCache`, one build per frame for the herd). A search cut by the 4 ms limit resumes at its next candidate (`PickProgress`), it never restarts. Counters `floor search asked/full/from cache/skipped/ended by limit` are on the `Frame window` line and after the landing summary.
- `Landing frames summary (host): slimes 30, frames 9000, mod avg 3.10 ms (budget 4), max 14.8 ms (budget 20), frames over 20 ms 0, frames over 4 ms 120; top: ...` once per landing, at take-off. The top three costs rank by own time; a timer with children reports its rest as "name other". Compare a friend's `client` line with the owner's `host` line.

All work that may wait draws from one cap of 3 ms per frame (`ThinkBudget`): AI intervals, heavy searches, the timed checks (separate, under map, under hull, outside shut door, building clear) and the danger scan. A waiting job keeps its place; at least one job runs per frame; a job runs anyway after its longest wait: hop decision 6 frames, AI interval 3, danger scan 15, timed check 30. Each AI interval and search turn has a 4 ms deadline in its candidate loops. Motion (hop arcs, super jump charge-up, tumble, bounce, launch and ejection flights) never asks the budget, so thinking may be later but motion does not stutter.

`Tests/HerdFrameSimTests.cs` runs a model of 30 and 70 slimes. The costs are scaled from the owner's 2026-12-30 log, so the numbers are a model, not a play test. A play test with a friend's client log is still needed.

## The ship exit

One component (`ShipExit`) finds the real exit opening of the ship in use, once per ship, and every slime job reads only it: the ramp and deck checks, the aboard switch at the door, the door keep-out, launches at landing, the door shot, the too-big home point, the chain release, flying home, Distraction, and the Porter and Scavenger returns. The outward direction is always a hull axis (ship-local +-x or +-z): the room-box face the game's outside door point lies beyond. It is never taken from the ship origin or the door object. From that point, `DoorPointExit` marches inward until solid hull stands on both sides, which gives the threshold and width. The finder then gathers the other candidates (the door object, the door panels, the walk-map crossing, the inner room box face), each with its normal snapped to a hull axis (a raw normal more than 15 degrees off an axis is rejected) and also slid along the wall to the real gap, and accepts one only if it is a real opening: not inside a wall, clear from inside to outside, solid jambs on both sides, a width of 1 to 3.5 m, and a normal within 15 degrees of a hull axis. A passing door-point candidate wins. If none passes, the outside door point with the snapped axis and a 1.6 m width is used and a warning is logged; the door object is never used. The load log has one `Ship exit candidate` line per candidate (pass, or the rule it broke) and one `Ship exit chosen` line. It works on the standard ship and the two-story ship, with no fixed positions.


## Wander and job log lines

- `Slime nap start (<ship|outside|orbit|facility>)` and `Slime nap end (<reason>)`, rate limited. Reasons: Job, Danger, Hit, Recall, TakeOff, Landing, Player and Look (never for a slime on the ship or floating), Feed, Hold, LandedOn, StateChanged, Rested, Backstop, Despawn. `Backstop` means a job input is missing from `NapSignals`: treat it as a bug.
- `Nap voice on #<id>, distance <d>, volume <v>` (one per bubble voice start, rate limited) and `Nap face not ready for <kind>` (a napper waited over 2 s for its Asleep face). No voice line near a napper means no voice started: check the distance against 10 m and the four-voice cap.

With `DebugLogging` on, a slime that goes around or waits for a monster logs these lines:

- `Slime goes around (<monster>, <kind>): <d> m, detour +<x> m`
- `Slime waits (Monster, <kind>): <monster> <d> m, retry <n> of <max>`
- `Slime retries (<kind>): route clear`
- `Slime gives up (<kind>): <reason>`
- `Slime ignores`, `Slime flees`, `Slime resumes`
- `Slime keeps clear (<monster>, <kind>): <d> m, detour +<x> m`
- `Slime flees (<monster>, <kind>): hit`

## The throw

Every slime that carries cargo to the ship (Porter, Forager, Scavenger) delivers it with one action, the throw. The pure rule is `SlimeThrow` (`src/Logic`): `InDoorwayZone`, `Decide` (doorway, through the door, over the hull), `SpotFree` and `PickSpot` (door lane, stations, 0.5 m edge gap to items and used spots, players), `Line` and the take-off `Tally`. The game side is `SlimeThrower` (host): one queue, one thing per 0.4 s, spots from `FindFloor`, and `ThrowCargoClientRpc` (wind-up squash through `BabySlime.StartBounce`, then the spit sound, ship credit and arc on every peer).

- Order: a door-size carrier aims at the door threshold (`BusinessGooAI.CarrierHome`). It walks, hops or squeezes there, or super jumps. A carry-home jump with a goal aboard lands on `ShipWalkMap.GroundEnd` instead of being refused (`SlimeThrow.RetargetsAboardGoal`). In the doorway zone it throws from the doorway. After `SlimeThrow.ReachSeconds` (10 s) with no progress it throws from where it stands. A too-big slime always throws from outside.
- Cause of the old fault: the walk map classes the ramp as ship floor, so `IsAboardPoint` was true at `ShipExit.Outside` and the jump was refused.
- Take-off and recall: `SlimeThrower.PullAboardNow` places cargo on the floor at once. It is not a throw and is not counted.
- Out of scope: Scout keys, Bee Lover hives, made items (`MadeItemSpit`) and Casino chips are not carried deliveries.

## Optional mods: plugin GUIDs

| Optional mod | Plugin GUID | What it adds | Without it |
| --- | --- | --- | --- |
| Lethal Gorilla | `bcs4313_Gorilla` | Distraction Slimes draw gorillas into the mod's enemy-fight state. | Gorillas are treated like any other monster. |
| JPOG Raptor | `JPOGRaptor` | Distraction Slimes redirect raptors through their help-call mode. | Raptors are treated like any other monster. |
| FairAI | `GoldenKitten.FairAI` | Slimes ignore FairAI quicksand. | Slimes can sink in FairAI quicksand (set `Quicksand Kill = false` in its config). |
| Hung to Dry | `Militus.HungToDry` | The Rescue Slime and the Silk Bundle. | Neither is added. |
| TooManyEmotes | `FlipMods.TooManyEmotes` | Slimes join a player's emote. | Slimes do not join emotes. |
| Interactive Terminal API | `WhiteSpike.InteractiveTerminalAPI` | The interactive slime list on the terminal. | The plain terminal page is used. |
| LethalLevelLoader | `imabatby.lethallevelloader` | Food tags for what slimes eat. | Item names decide. |
| DawnLib | `com.github.teamxiaolan.dawnlib` | Food tags for what slimes eat. | Item names decide. |
| Lethal Casino | `mrgrm7.LethalCasino` | The Casino Slime, its chips and its reaction to the games. | No Casino Slime. |
| Lethal Casino Plus | `LittleMarkoG.LethalCasinoPlus` | The Casino Slime also reacts to the Plus games. | It reacts to the Lethal Casino games only. |
| Sell Bodies | `Entity378.sellbodies` | The Scavenger Slime, which hauls monster bodies. | No Scavenger Slime. |
| Farm and Cook | `MelanieMelicious.FarmAndCook` | The Cooking Slime and its recipes. | No Cooking Slime. |
| RandomDelivery | `Timofey.RandomDelivery` | The Porter Slime reads the mod's trap list. | It finds traps by a turret or landmine near a delivered item. |
| LethalThings Reloaded | `HQ_Team.LethalThingsReloaded.Internals` | A grown slime or a loose baby that touches a teleporter pad is teleported like a player. The pad picks the spot, plays its sounds and keeps its cooldown. The original Evaisa LethalThings is not covered. | Teleporter pads do not move slimes. |

Each mod is read by reflection (Interactive Terminal API is the one hard link, kept behind a guard). With a mod missing, the log has one line, for example `Lethal Gorilla not installed; gorilla targeting off.` If an installed mod has been updated and a member this mod reads is gone, the log has one warning with the mod, its version and the missing member, for example `Lethal Gorilla 1.5.0: Gorilla.src.GorillaAI.anger not found; gorilla targeting off.` The feature stays off for that session. CI fails if the built DLL references any other optional mod.

## Unavailable kinds in a save


The host drops slimes with retired IDs 6, 7 and 8 when loading a save. It also drops eggs with ID 7. Each dropped item gets one log entry.

A kind is unavailable when its `Enable<Kind>` setting is false or the mod it needs is not installed. When the host loads a save, each egg, baby, grown and too-big slime of an unavailable kind (on the ship, in orbit or outside) becomes an available kind. The new kind is a weighted pick using the egg weights (`Weight` of each kind). It keeps its age, size stage, health fraction, position and fed progress. If the growth cost of the new kind is different, the fed total is set to the new kind's threshold for the same stage plus the same fraction of progress to the next stage. Cooking contents are reset unless the new kind holds them. The pick is seeded from the save, so it is the same on every load, and the result is written to the save. Turning a kind back on does not convert anything back. With no kind available, nothing changes. A setting changed during a session counts at the next load. The host sees one tip, such as "2 Casino slimes became other kinds", and the log names each slime (`Kind unavailable: Casino (required mod missing) -> Lantern, size stage 2`). Clients that join later do not see the tip. Dead Slimes keep their kind. Items held by a storage mod convert only if that mod restores them through the game's own item loader. This was not checked. With `ConvertUnavailableKinds` false, a baby or grown slime keeps its kind (a slime that is off by config still acts; one whose mod is missing has no ability), and an egg keeps its kind and picks a new one when it hatches. With no kind on, the egg stays an egg.

## What the save holds

All mod data lives in the current save slot, as ES3 keys and as the one int the game saves with each item.

| Key or item | Holds |
| --- | --- |
| `GoodForBusiness_SaveFormat` | The save format number (now 1). A missing key means 1. The mod never lowers it. |
| `GoodForBusiness_GrownSlimes` | One JSON string: `{"v":1,"slimes":[...]}`. One record per grown slime. |
| `GoodForBusiness_GrownSlimes_Unreadable` | A copy of grown slime data this build could not read. The mod never reads it. It is deleted when the crew is fired. |
| `GoodForBusiness_LoreScans` | The kinds the crew scanned, as names separated by commas. |
| `GoodForBusiness_FirstTips` | Which first-time HUD tips the host saw. A joining client keeps its own record in the separate file `GoodForBusiness_ClientTips`. |
| Egg item int | Bits 0-7: the kind id (the `SlimeType` number). Bits 8-15: hatch days + 1 (0 means a save from before the timer: the egg rolls once on load). `EggSave` packs and unpacks it. |
| Baby item int | Bits 0-3 kind, bit 4 grown, bits 5-23 fed total, bits 24-30 size code. Forager (15) fills the kind bits. A 16th kind needs a new format, and a test fails until it has one. |
| Dead Slime item int | The kind id. |

**Saved:** kind, fed total, lifetime fed total (grown slimes only), size stage, size factor, health, position (ship-local), whether the daily ability is used, Cooking contents and the scanned lore.

**Not saved:**
- The lifetime total of a baby. It reloads as the fed total.
- A Rescue digest in progress.
- Chain, trip, carry, job and emotion states. Only the position is saved. On load the slime appears aboard the ship, or on the deck when it is too big. A slime that is away on a trip or on the chain returns to the ship.
- An item a Porter or Scavenger carries. The slime saves its own position. The item is a normal game item, so the base game saves it by its own rules. This was not checked in a running game.

**Versions.** `SaveFormat.Current` and `GrownSlimeSave.Version` change together. Bump both when an older build could not read the new JSON.
- A grown slime blob with a newer `v` is held untouched. No grown slime loads, and the mod writes no grown slime data for that session. One warning gives both numbers.
- An entry whose kind name this build does not know (a newer build wrote it) is kept and written back unchanged. An entry that is corrupt is dropped. One warning counts both.
- Data that is not JSON, or lacks `v` or `slimes`, is unreadable. It is copied once to the `_Unreadable` key before a save can replace it.
- A grown slime that throws while it loads stays in the save and is written back.
- Every item save and load override, and the load patch, catches its own exceptions. A mod error is a log line. It never stops the game's item loop.

**After the mod is removed.** The extra ES3 keys are ignored by the plain game. Slime items keep their item IDs, which are past the end of the plain game's item list. The plain game's loop is not guarded in this repository's references (the reference assembly has no method bodies), so the claim below is **not proven**: it is expected that the plain game cannot build an item with an unknown ID, so slime eggs, babies and Dead Slimes are lost and the ID may stop the load loop for later items. This matches other mods that add items. Grown slimes are not items, so they are simply gone. No fix is made: the mod cannot run when it is removed. Make a copy of the save before you remove the mod.

## Enemy type names


A grown slime is an enemy type named `Business Goo`, with prefab name `GoodForBusiness_Goo`. Other mods match on these names. Keep both in the Orbit Enemy Purge keep list. The type is in no moon spawn list. It never hurts a player.


## Hung to Dry facts from its author

Source: the Hung to Dry author (Militus1), PR 366 comments, 2026-12-31.

- A despawned tarantula (for example one eaten by a too-big Rescue Slime within `EatRangeMeters`) releases whoever it has, dragged or held at the burrow. The player lies free, a crewmate can pull them out, and they get up alone after about 30 s. No `LetGo` call is needed before the eat. Not tested in game by either side.
- Burrows are outdoors and shared between trapdoor spiders and tarantulas (Hung to Dry settings `TrapdoorSpiderMoons`, burrow spacing). A too-big slime can reach them.
- "Old Tarantula" is deprecated: it is never placed on a moon any more. "Tarantula Wolf Spider" is the one that matters. The name stays in our lists, harmless, for old versions.

Size rule: a grown Rescue Slime waits while a player is held at a burrow, like a crewmate. A too-big one frees them (owner, 2026-12-31).

## Crash breadcrumbs

The mod keeps a ring of its latest events and writes it to the log when something fails. It works with `DebugLogging` off. It adds no setting.

**Crumb kinds.** `State`, `JobStart`, `JobEnd`, `SuperJump`, `Spawn`, `Despawn`, `Rpc`, `Fault` and `Phase`. A crumb holds the time, the frame, the slime id, a fixed tag, two numbers and a position. It holds no text, so recording does not allocate (about 130 ns per record in the unit test). The shared ring keeps the last 256 crumbs. The last 8 state changes of each slime are also kept, and dropped on despawn. A slime records a `State` crumb only when its packed state key changes (mode, travel mode and job flags).

**Fault line.** Every Harmony prefix, postfix and finalizer, every RPC handler and every `Update`, `LateUpdate`, `FixedUpdate` and `DoAIInterval` catches and calls `ModFault.Report`. `Tests/FaultGuardTests.cs` fails when one does not. The first fault of a site, exception type and first mod stack frame logs one `FAULT` error line with the slime kind, state and position (world and ship-local), the short stack, and the crumbs. Repeats only count. An exception that Unity logs from mod code (outside a guard) is reported the same way. A faulting `bool` prefix returns `true`, so the vanilla method runs.

**Recovery and parking.** A slime that faults gives up its job, cancels its hop and rests 2 s. Three faults in 10 s park it for 30 s. The log shows one `parked` line and one `resumed` line.

**Heartbeat.** Every 30 s (real time) one `heartbeat` line: phase, moon, players, slimes by state, slime loop ms (average and max per frame), crumb ms per frame and the fault count. Crumbs are also written on a scene unload.

**Cost.** A record is a lock and a struct copy. The state key is a few field reads per slime per frame. Text is built only on a dump and for the heartbeat. The heartbeat prints the crumbs' own ms, so a play log shows the real cost. The target is under 0.05 ms per frame with 20 slimes.

**How the BepInEx disk log flushes.** I read `BepInEx.Logging.DiskLogListener` in `BepInEx.BaseLib` 5.4.20 (the dependency of `BepInEx.Core` 5.4.21) and in `BepInEx.dll` of the Thunderstore `BepInExPack` 5.4.2305. Both are the same. The listener writes through a synchronized `StreamWriter`. A `Timer` calls `LogWriter.Flush()` every 2000 ms. No setting controls this: there is no `InstantFlushing` in either build. A hard crash can lose up to 2 s of log lines. The mod calls `ModLog.Flush()` (`DiskLogListener.LogWriter.Flush()`) after a fault dump, a scene-unload dump and each heartbeat. The `[Logging.Disk]` section of `BepInEx/config/BepInEx.cfg` only has `Enabled`, `LogLevels`, `WriteUnityLog` and `AppendLog`. For the crumbs to reach the file, keep `Enabled = true` and keep `LogLevels` on `Info`, `Warning` and `Error` (the default and `All` both do). The mod never changes the BepInEx config.

The play test of this feature has not been done.

## Late join and rejoin

A player joins only in orbit. The mod has no join hook. A joiner gets slime state in one of three ways:

- **NV**: a NetworkVariable. Netcode sends the current value when the object spawns for the joiner, and the slime code reads it in `Update` or on the first value.
- **Vanilla**: the game's own join sync (item spawn transform, held items, ship scrap values). Unproven until a play test.
- **Moon**: a ClientRpc only. Take-off ends the job (`EndLeftoverJobs`, `PublishGiantState`), so a joiner in orbit sees the default.

A DLL-metadata test (`Tests/LateJoinSnapshotTests.cs`) fails if a NetworkVariable or NetworkList field in the built mod has no `Class.Field` name in this section. Add a row when you add a field.

| State | How a late joiner gets it | Fields | Test |
| --- | --- | --- | --- |
| Kind, baby or grown | NV; the baby's look is rebuilt from `Kind` on spawn | `SlimeNetworkSync.Kind`, `SlimeNetworkSync.Grown` | `LateJoinSnapshotTests.BabySnapshotRoundTrips` |
| Size stage, health, size | NV | `BusinessGooAI.SizeStage`, `BusinessGooAI.Health`, `BusinessGooAI.MaxHealth`, `SlimeNetworkSync.SizeFactor` | `LateJoinSnapshotTests.HealthFillFromSyncedValues` |
| Fed total, growth cost | NV | `SlimeNetworkSync.Fed`, `SlimeNetworkSync.Cost` | `BabySlimeSaveTests` |
| Scout keys carried | NV for the count (scan line `Keys: N`); the host resends each carried key in `ResendCarryTo`; the doors a Scout unlocked are resent in `LateJoinResend` (`SlimeNetworkSync.ScoutDoorClientRpc`), because vanilla does not resend lock state | `BusinessGooAI.ScoutKeys` | `ScoutKeyRulesTests`; hand check |
| Napping | NV | `SlimeNetworkSync.Napping` | a late joiner gets it with the spawn; every peer shows the closed eyes and the sleepy bubble sound. Not saved: a loaded slime starts awake. |
| Wake show | NV | `SlimeNetworkSync.WakeShow` | the host writes the `WakeShow` int (0 none, 1 short, 2 full) just before `Napping` goes false; a late joiner sees `Napping` false and no edge, so no show plays. Look only. |
| Emotion, emote dance | NV | `SlimeNetworkSync.Emotion`, `SlimeNetworkSync.EmoteDancing` | none (cosmetic) |
| Position: ship and deck | Vanilla spawn transform; grown slimes re-parent to the ship on every peer in `OnNetworkSpawn` | none | hand check |
| Position: chain and floating in orbit | NV | `BusinessGooAI.OrbitAngle0`, `BusinessGooAI.OrbitDistance`, `BusinessGooAI.OrbitPhase`, `BusinessGooAI.OrbitStart`, `BusinessGooAI.OrbitFromX`, `BusinessGooAI.OrbitFromY`, `BusinessGooAI.OrbitFromZ`, `BusinessGooAI.OrbitHeight`, `BusinessGooAI.OrbitBobSpeed`, `BusinessGooAI.OrbitOutYaw`, `BusinessGooAI.OrbitTilt`, `BusinessGooAI.OrbitTiltYaw`, `BusinessGooAI.OrbitSpeed`, `BusinessGooAI.OrbitOutPitch`, `BusinessGooAI.ChainState`, `BusinessGooAI.ChainDepth`, `BusinessGooAI.ChainStrand`, `BusinessGooAI.ChainHingeX`, `BusinessGooAI.ChainHingeZ`, `BusinessGooAI.ChainFoldStart`, `BusinessGooAI.ChainFoldDir`, `BusinessGooAI.ChainStart`, `BusinessGooAI.ChainDuration`, `BusinessGooAI.ChainFromX`, `BusinessGooAI.ChainFromY`, `BusinessGooAI.ChainFromZ` | `ChainStrandsTests`; hand check in `MULTIPLAYER_TESTING.md` |
| Hold (hostile or friendly, API v3) | NV; one string (`H` or `F` plus holder id; id "" is a creature carrying a baby); `OnValueChanged` and the first value both call `SetGrabbable` | `SlimeNetworkSync.Hold` | `LateJoinSnapshotTests.CaptorSnapshot`, `HoldRulesTests` |
| Seat of a grown rider in a friendly hold | NV (ulong id and three floats, as Vector3 is not allowed; an int seat index, 0 for no stack seat); every peer pins the slime in `LateUpdate` | `SlimeNetworkSync.SeatHostId`, `SlimeNetworkSync.SeatX`, `SlimeNetworkSync.SeatY`, `SlimeNetworkSync.SeatZ`, `SlimeNetworkSync.SeatIndex` | hand check |
| Must slimes wait for the first landing (feed prompt) | NV; the host publishes `SessionGate.Closed` each frame, a client reads it, default false | `SlimeNetworkSync.WaitsForLanding` | `SessionGateTests` |
| Can this slime be held now (API `CanHold`, `CanCapture`) | NV; the host publishes the pure `CaptureRules.StateVerdict` each frame, a client reads it, default `Busy` | `SlimeNetworkSync.CaptureBlock` | `CaptureRulesTests` |
| Bee Lover away | NV; `Phase` drives hide and colliders on the first value | `BeeLoverAbility.Phase` | `LateJoinSnapshotTests.BeeLoverPhaseSnapshot` |
| Slimes on jobs (trip) | NV for the trip flag. The job itself ends at take-off. | `SlimeHopper.OnTrip`, `SlimeHopper.OpeningHoldWidth` | `BeeTripTests` |
| Giant on a moon, giant ship effects | NV; reset at take-off | `BusinessGooAI.FirstGiantStage`, `BusinessGooAI.GiantOnMoon` | `LateJoinSnapshotTests.GiantSnapshot` |
| Carried items (Porter, Forager, Scavenger, Rescue digest), chips bags | ClientRpc only, so `LateJoinResend` re-sends them to the joiner 4 s after connect (PR 352). Take-off ends the jobs, so in orbit nothing is carried. | none | `HostOnlyEffectsTests`; hand check |
| Cooking contents | NV | `SlimeNetworkSync.CookHeld`, `SlimeNetworkSync.CookTarget`, `SlimeNetworkSync.CookBusy`, `SlimeNetworkSync.CookNoRecipe` | `CookingRulesTests` |
| Lantern light and giant beacon | NV | `SlimeNetworkSync.LightFactor` | none (visual) |
| Casino Slime lucky charm | NV | `SlimeNetworkSync.CharmTarget`, `SlimeNetworkSync.CharmLevel` | none (every peer reads the values each frame; a late joiner sees the sparkle and raises its own luck copy) |
| Searchlight and door glow | NV | `BusinessGooAI.SearchTarget` | none (visual) |
| Scout trail and mote cloud | NV serial; the joiner asks for the trail. A giant on a moon only. | `ScentTrailEffect._serial` | `ScentTrailSyncTests` |
| Distraction beacon and beams | NV | `SlimeNetworkSync.Distracting`, `SlimeNetworkSync.DistractDancing`, `SlimeNetworkSync.BeamMonster`, `SlimeNetworkSync.BeamTurret0`, `SlimeNetworkSync.BeamTurret1`, `SlimeNetworkSync.BeamTurret2`, `SlimeNetworkSync.BeamTurret3` | `DistractBeamRulesTests` |
| Medic size | NV (`SizeFactor`, `Health`) | see size | `LateJoinSnapshotTests.HealthFillFromSyncedValues` |
| Casino visit state | Moon: the visit ends at take-off | none | `CasinoVisitTests` |
| Eggs and their kinds | NV; the egg item spawns with vanilla item sync | `SlimeEggItem._kind`, `SlimeEggItem._hatchDays` (int, -1 until the host rolls; the host counts it down in `EggHatcher.OnTakeOff`) | `LateJoinSnapshotTests.EggKindFromSave` |
| Dead Slime kind | NV | `DeadSlimeItem.Kind` | none |
| Dead Slime and chip scrap values | Vanilla `SyncShipUnlockablesClientRpc` carries scrap values. Unproven until a play test. | none | hand check |
| Bestiary unlocks | Vanilla: on first terminal use the game calls `SyncTerminalValuesServerRpc` and the host replies with `scannedEnemyIDs`, which includes the saved slime scans added by `TerminalLoreStartPatch`. Bug 01a2ccac-8e75-7541-8c96-f08f043cbcac closed this as a comment only. Unproven until a play test. | none | `LateJoinSnapshotTests.ScanListRoundTrips` covers the save format |

### Disconnect and rejoin

- A client that leaves while holding an egg or a baby: the game drops the items. `HeldItems.RemoveFromHolder` and `EggHatcher` check for a missing holder, so a hatch with no holder does not throw.
- On `GameNetworkManager.Disconnect`, `LeaveSavePatch` clears the per-session statics: spawner, orbit, chain, ejection, launch, Scavenger deaths, landing launch, the grown slime store, Casino watch and the host helpers.
- Other statics (tip "seen" sets, ship walk map caches) are rebuilt when a ship loads. This was not proven by a play test.
- The host leaving ends the session for every client. Clients run `OnNetworkDespawn` cleanups, which only remove list entries.

## Indoor standoff and slip

- `SlimeStandoff` and `StandoffWatch` (src/Logic) handle hops refused by other slimes in the facility. The slime on a job, else the lower id, has the right of way and passes through the blocker for one hop after 2 s or 2 refusals. The other backs off 0.5, 1, 2, 4 s (cap 4 s) and passes through when its waits would pass 6 s. Six seconds of refusals by slimes alone count as one failed try for `IndoorLastResort`.
- The facility hop test counts only slimes on the slime's own level, and skips a slime hidden in a shaft crossing.
- `Squeeze.SlipAllowed`: a PathBlocked or BodyBlocked refusal twice within 1.5 m, with a measured opening, a complete nav path of at most one hop and a clear segment, starts a scripted squeeze hop (the shaft hop RPC). `Squeeze.NeededOpening` is the number the log shows as "needs".
- A shaft exit spot is free of players and slimes (`ShaftRoute.PickExit`, `RingCandidates`), and is re-checked while the slime is hidden. `ShaftRoute.OtherLevelLeg` sends a goal or climb on the other level to the shaft. `ScoutRoute.LegDistance` makes a Scout arrive only on the goal's level.


## Sliced work and threads

- `SliceTime` holds one `FrameBudget` for all sliced work. `WalkMapSliceMs` is the total per frame. Claimants: `walk map`, `probe`, `landing plan`, `roof retry`, `face upload`, `structures`, `stack keep`. A claimant alone gets the whole total. A claimant that was busy last frame keeps a fair share this frame. A step that has started still finishes, so each step must be small.
- Code in `Task.Run` lives in `src/Logic` and uses no Unity call: `FaceTextureBuild.Build` and `WalkMapFinish.Compute`. The test project compiles that folder without game types, so a Unity call there breaks the build. The main thread reads every Unity value first and hands plain data over. The worker owns the walk graph until it ends; nothing is published before.
- `FrameWatch` writes a `Long call` line for a mod call over 20 ms, once per step. A sliced job hands the longest step of its last pump to the open timer, so the line reads like `walk map refresh > walk map > floor filter`.
- Face materials: a miss in `SlimeVisualFactory` queues the build once per key. A flat body shows until the face is ready. `FaceUploadDriver` makes one texture per frame.

## Idle slime stack

Idle grown slimes stack on the surface and inside the ship (ship stacks: see the end of this section). On the surface they stack, largest at the bottom. The room above decides the height: the host casts once up from the base (`StackHost.SurfaceHeadroomFor`, sphere cast, no hit means open sky), keeps the result on the stack, and a join must fit under it (`StackRules.FitsUnder`). A safety cap stops the rest: 8 riders on an idle giant, 5 on a grown base (`StackRules.MaxGiantRiders`, `MaxGrownRiders`; `MaxStack` is the tallest column and sizes the client seat table). Riders leave from the top down (`StackRules.LeaveOrder`) and hop-off spots keep 1 m from a living player. The pure rules are in `src/Logic/StackRules.cs`; the host side is `src/Slimes/StackHost.cs`.

**Ship stacks** (owner decision 2026-12-31, reverses the surface-only rule). `StackPlace.Ship` rules in `StackRules`: the slime must be in the room on a deck floor (`StackFacts.InRoom`), never too big, and the landing state, recall and take-off do not break the stack. The stack keeps a ship-local spot (`Stack.LocalSpot`). Height: `StackRules.StackTop` plus `CeilingGap` (0.15 m) must fit under the headroom that `ShipStackSpots.Headroom` measures (sphere cast up, then ship renderer undersides such as lamps and the monitor wall; cached per spot and walk map build). `ShipStackSpot` (pure) holds the keep-clear discs and the door lane; `ShipStackSpots` builds them from interaction triggers, terminal, charger, lever, suits. A base spot also keeps `PlayerWidth` of walkway. When the deck pool has no spot, `PickDestination` tries `StackHost.TryJoin` before the floor search. At touchdown riders of kinds that pop out leave (`StackLeave.Landing`). The wake check drops the top rider that no longer fits (`NoHeadroom`), a rider that grew (`Grew`), or the stack when a keep-clear place appeared (`KeepClear`). `SlimeNetworkSync.SeatRoom` (float) limits the join arc and top hop on every peer. Logs: `Slime stack formed|joined|left (ship ...)`. Benchmark: `HerdBenchmarkTests.FullDeckShipHerdJoinsStacksAndStopsSearching`. Not checked in code: feed reach to a top rider near the ceiling; the Porter item drop area is not a keep-clear place.

- Ship join details (fix 2027-01-01). The ship rule does not read `InHull`: the host gives `InHull` true for every slime inside the hull box, so `InRoom` is the only place test. `InRoom` comes from `StackRules.InShipRoom`: the walk map when it is ready, else the ship room bounds (the map is cleared at take-off and descent, so a stack stays). A new join still needs the map (`MapNotReady`). `ShipStackSpots` caches the blocked answer per spot, build and keep-clear version, as it caches headroom; `TryJoinShip` drops a base known blocked or too low before it picks, so a retry reaches a third base (two new measures per call at most). A due nap makes one join try first (`StackRules.JoinBeforeNap`, counted as `StackHost.NapJoinTries`); a rider shows the nap of its base. Refusals are counted by reason (`ShipJoinRefusal`) in the debug line `Ship stack refused (<reason>): N so far, ...` (TooLow carries the headroom and its source, `cast` or `renderer`; Blocked carries the ship-local spot) and in the `Frame window` line.
- Invite (story 2027-01-01). A stack may also start from the base: `BeginNap` enrolls a napping slime in `StackHost`'s invite queue (`StackInviteQueue`). Each due host (2 per frame for the herd, retry 15 to 30 s) finds the nearest slime in reach (`ShipJoinReach` or `JoinReach`), sorted by distance, tries up to 3 (`InviteTries`), and joins the first that passes `StackRules.InviteCheck` (size order, rider limit, reach, floor; the guest through `MayBeInvited`, so job, trip, super jump, launch, eject, float, chain, held, fleeing, scared, hurt, dancing, fed, cooldown, riding and carrying riders refuse), then on the ship `ShipFits` (ceiling) and one monster scan for the host. A host in a keep-clear place invites nobody (`HostBlocked`, with the place named: `Station:<label>`, `DoorLane`, `Opening`). A napping guest is handed to the seat by `NapHandToSeat` and keeps napping: no wake show. The rider's own idle try (`StackIdleTick`) is unchanged. Counts: `InvitesSent`, `InvitesAccepted` and refusals by `InviteRefusal` are in the `Ship stack refused` line, `StackHost.SummaryText` and the debug line `Slime stack invite (<reason>)`. Tests: `StackInviteTests`, `ShipDeckStackSimTests`.
- A rider is a friendly hold with holder id `PluginInfo.GUID` and a seat on the base slime. `SeatIndex` is its place in the stack (1 and up). Every peer draws the seat in `SeatDrive`: the join hop, a small sway and the happy hop of the top rider (`StackHopClientRpc`).
- A rider runs no path plan, no hop drive and no job search (it is `Captured`). The one cost is `StackHost.Tick`, a wake check once per 0.5 s for the whole herd. It breaks a stack for a job, danger, hurt, fright, recall, take-off, a base that moved or left, and a rider that has ridden its lease (45 to 90 s, so a job can start).
- A base with riders stays put: `StackBaseHold` at the top of `DriveTick` and `StackBaseStays` in the AI interval (giants too), and `SeparateTick` skips it. A job of its own drops the riders first (`BaseJob`). Safety hops still drop them; the log says `left (base hops: <mode>, <size>, <plan>)`. The base naps with its riders (`StackHost.OnBaseNap`). A rider leaves only for a real job: when its lease is over and its kind's signal version changed (or 240 s passed), `StackHost.Check` runs one AI interval for it (`StackJobProbe`, a napper's backstop model, no body-moving chores) and the rider leaves (`Job`) only if that interval found a job (`StackRules.ProbeDue`, `LeaseLeave`; `StackHost.Probes`). Body shape is cached per size (`StackShape`); a join scans monsters once (`StackHost.MonsterScans`).
- Direct hooks break a stack at once: a hit, feeding, the base hop, super jump, launch, chain, float, mouth grab, teleport and hold.
- Another mod's `HoldHostile` or `HoldFriendly` takes a rider: the rider hops off first (`HoldRules.CheckHold` `ownId`).

## Far detail
- Host: a slime over 60 m from every living player (`FarHost`, back under 55 m) runs one idle AI interval in three (`FarRules`). A job signal change (`NapSignals.VersionFor`) or a monster in the band runs it at once. Hits, holds, the danger scan, flee and jobs do not change. A spectator's camera follows a living player, so the test on living players covers a spectated slime.
- Every peer: `SlimeDetail` reads `StartOfRound.activeCamera` once per frame; `SlimeHopper.DetailWeight` (0 to 1 in 0.1 s, `DetailRules`) scales only the arc height, squash, shake and face work. The hop start, end and duration do not change, so x and z never jump. A nap, hold, launch, float or door hop is always full detail. Not networked.


## Casino audience
- One play session per game (`CasinoAudienceHost`): it opens on a round event from a game reader and ends after 20 s with no round (`CasinoAudience.SessionIdleSeconds`). Grown Casino Slimes inside the casino are sent to the played games on a round start and on the 0.6 s watch tick (`CasinoAudience.Assign`): one slime for each game first, then the nearest free slimes up to 3 per game. The slot of a slime that finds no spot goes to the next nearest. A slime within 4 m of its game watches at once, with no spot search.
- One watcher rule for the pose, the result reaction and the lucky charm (`CasinoAudience.IsWatcher`): sent to the game, or within `CasinoWatchMeters` with a clear line while a round runs. A watcher that is not sent holds where it stands until the result, so the pose shows.
- Plus Dice, Plinko and Coin Flip finish inside the start call, so the snapshot never shows `Hand.Active`. `PlusTableRound` reads a new `RoundId` with a stake as a start, the table's `BusyUntil` as the running time and the end of it as the result.
- A spot search that the 4 ms turn ended before it checked any point (`no free spot ... 0 of 0 points on the floor`) is a budget cut, not a full floor: the game stays in the round and the slime asks again at the next interval.
- Debug lines: `Casino round start: ...`, `Casino audience: ...`, `Casino Slime #id pose end at <game>: <reason>`, `Casino session at <game> ended: ...`, `search cut by the 4 ms turn ...`.
