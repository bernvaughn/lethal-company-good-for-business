# Internals

Notes for developers. Players do not need them.

## Frame budget

The target, landed, with 30 grown slimes (set in `FrameCost`, no setting):

| Role | Mod average per frame | Longest mod frame |
| --- | --- | --- |
| Host | 4 ms | 20 ms |
| Client | 1 ms | 5 ms |

"Mod" means every timed system, the untimed code of each `Update` and `LateUpdate` included (each has a root timer). Timers run on the host and on clients, with `DebugLogging` on. Every line names the role.

- `Frame window (host, N frames): ...` every 5 s: mod total average and maximum, and each system.
- `Frame cost (host): ...` when a frame is over 50 ms, at most once per second.
- `Landing frames (host): slimes 30, frames 9000, mod avg 3.10 ms (budget 4), max 14.8 ms (budget 20), frames over 20 ms 0, frames over 4 ms 120; top: ...` once per landing, at take-off. The top three costs rank by own time; a timer with children reports its rest as "name other". Compare a friend's `client` line with the owner's `host` line.

All work that may wait draws from one cap of 3 ms per frame (`ThinkBudget`): AI intervals, heavy searches, the timed checks (separate, under map, under hull, outside shut door, building clear) and the danger scan. A waiting job keeps its place; at least one job runs per frame; a job runs anyway after its longest wait: hop decision 6 frames, AI interval 3, danger scan 15, timed check 30. Each AI interval and search turn has a 4 ms deadline in its candidate loops. Motion (hop arcs, super jump charge-up, tumble, bounce, launch and ejection flights) never asks the budget, so thinking may be later but motion does not stutter.

`Tests/HerdFrameSimTests.cs` runs a model of 30 and 70 slimes. The costs are scaled from the owner's 2026-12-30 log, so the numbers are a model, not a play test. A play test with a friend's client log is still needed.

## The ship exit

One component (`ShipExit`) finds the real exit opening of the ship in use, once per ship, and every slime job reads only it: the ramp and deck checks, the aboard switch at the door, the door keep-out, launches at landing, the door shot, the too-big home point, the chain release, flying home, Distraction, and the Porter and Scavenger returns. The outward direction is always a hull axis (ship-local +-x or +-z): the room-box face the game's outside door point lies beyond. It is never taken from the ship origin or the door object. From that point, `DoorPointExit` marches inward until solid hull stands on both sides, which gives the threshold and width. The finder then gathers the other candidates (the door object, the door panels, the walk-map crossing, the inner room box face), each with its normal snapped to a hull axis (a raw normal more than 15 degrees off an axis is rejected) and also slid along the wall to the real gap, and accepts one only if it is a real opening: not inside a wall, clear from inside to outside, solid jambs on both sides, a width of 1 to 3.5 m, and a normal within 15 degrees of a hull axis. A passing door-point candidate wins. If none passes, the outside door point with the snapped axis and a 1.6 m width is used and a warning is logged; the door object is never used. The load log has one `Ship exit candidate` line per candidate (pass, or the rule it broke) and one `Ship exit chosen` line. It works on the standard ship and the two-story ship, with no fixed positions.


## Wander and job log lines

With `DebugLogging` on, a slime that goes around or waits for a monster logs these lines:

- `Slime goes around (<monster>, <kind>): <d> m, detour +<x> m`
- `Slime waits (Monster, <kind>): <monster> <d> m, retry <n> of <max>`
- `Slime retries (<kind>): route clear`
- `Slime gives up (<kind>): <reason>`
- `Slime ignores`, `Slime flees`, `Slime resumes`
- `Slime keeps clear (<monster>, <kind>): <d> m, detour +<x> m`
- `Slime flees (<monster>, <kind>): hit`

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
| Shopping Cart | `com.github.WhiteSpike.ShoppingCart` | Slimes use shopping carts. | They do not use carts. |

Each mod is read by reflection (Interactive Terminal API is the one hard link, kept behind a guard). With a mod missing, the log has one line, for example `Lethal Gorilla not installed; gorilla targeting off.` If an installed mod has been updated and a member this mod reads is gone, the log has one warning with the mod, its version and the missing member, for example `Lethal Gorilla 1.5.0: Gorilla.src.GorillaAI.anger not found; gorilla targeting off.` The feature stays off for that session. CI fails if the built DLL references any other optional mod.

## Unavailable kinds in a save


The host drops slimes with retired IDs 6, 7 and 8 when loading a save. It also drops eggs with ID 7. Each dropped item gets one log entry.

A kind is unavailable when its `Enable<Kind>` setting is false or the mod it needs is not installed. When the host loads a save, each egg, baby, grown and too-big slime of an unavailable kind (on the ship, in orbit or outside) becomes an available kind. The new kind is a weighted pick using the egg weights (`Weight` of each kind). It keeps its age, size stage, health fraction, position and fed progress. If the growth cost of the new kind is different, the fed total is set to the new kind's threshold for the same stage plus the same fraction of progress to the next stage. Cooking contents are reset unless the new kind holds them. The pick is seeded from the save, so it is the same on every load, and the result is written to the save. Turning a kind back on does not convert anything back. With no kind available, nothing changes. A setting changed during a session counts at the next load. The host sees one tip, such as "2 Casino slimes became other kinds", and the log names each slime (`Kind unavailable: Casino (required mod missing) -> Lantern, size stage 2`). Clients that join later do not see the tip. Dead Slimes keep their kind. Items held by a storage mod convert only if that mod restores them through the game's own item loader. This was not checked. With `ConvertUnavailableKinds` false, a baby or grown slime keeps its kind (a slime that is off by config still acts; one whose mod is missing has no ability), and an egg keeps its kind and picks a new one when it hatches. With no kind on, the egg stays an egg.

## Enemy type names


A grown slime is an enemy type named `Business Goo`, with prefab name `GoodForBusiness_Goo`. Other mods match on these names. Keep both in the Orbit Enemy Purge keep list. The type is in no moon spawn list. It never hurts a player.

