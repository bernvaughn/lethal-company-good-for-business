# Changelog

## Unreleased

- Fix: a Scavenger carried off a Dead Slime that a player had put on the Company sell counter, and the desk still paid for it (owner play test 2026-12-31). It was one item, sold and carried at once (read from code, not proven in game). Items on a sell counter, under the desk or in the counter trigger are now never carried by any slime on any moon (the Porter and Forager rule existed but nothing set its fact). The Scavenger job is off on the Company moon, so it also leaves a crewmate body or a Dead Slime that died there. A Scavenger whose load is despawned now ends the trip and frees its claim instead of "delivering" nothing. No setting changed. Not play-tested.
- Fix (most likely cause, not proven): the Lantern beacon, the searchlight line and the Distraction beam were gone in Stormy weather while the dome lamps still showed (owner play test 2026-12-31). Every beam now has an opaque emissive core next to its additive halo, built like the lit dome lamp, so fog can shorten a beam but not hide it. The additive glow material now calls `HDMaterial.ValidateMaterial` and no longer sets a keyword HDRP does not have. New Debug lines: `Giant beacon on/off (reason), factor F, weather W`, `Distraction beam on/off (reason), targets N, weather W`, `GiantOnMoon true/false (inputs), weather W`, and one `Glow render` line (fog, shader, keywords, visibility) 2 s after a beacon turns on. No setting changed. Not play-tested; the owner should check a stormy landing with DebugLogging on.
- Public API version 3 (only additions). Two holds: `HoldHostile` (the old `Capture`, scared face, the holder moves the slime) and `HoldFriendly` (happy face), with `ReleaseHold`, `GetHold`, `GetHolder`, `CanHold`, `Wiggle`, `OnHeld` and `OnHoldReleased`. The old names still work and mean the hostile hold. A baby is held like an item. Any creature that carries a baby with no API call is now a hostile hold with holder id "" (`GetHold` says Hostile, `OnCaptured` fires with ""), which covers a hoarding bug. A friendly baby can be picked up by a player (ends the hold) and fed; it leaves the hold when it grows. A grown slime can ride in a friendly hold on a seat (`HoldFriendly(slime, id, seatHost, seatLocal)`), pinned from network state on every player's game. A friendly hold aboard the ship survives take-off; outside it is released and recalled. The chain and the Distraction mouth hold are unchanged (not host-plus-offset, so moving them is not small or safe). Player pickup out of a carry is unproven. Also `GetBabyState(baby)` (one int with kind, growth, grown flag and size; 0 for a non-baby) and host-only `SpawnBaby(state, position)` (normal spawn path, returns the new GameObject or null; a retired, unknown or garbage state gives a plain Equipment baby). Rule: babies never produce a lost notice. A baby outside at take-off, in any hold, is left like an item (no notice, nothing recorded); the notice is only for a grown slime in a hostile hold. No setting changed. Not play-tested.
- Change: large herds cost less per frame (story "Choppy and low fps with a large herd", parts 2 and 3). Path search reuses its buffers and a heap: 47.6 KB to 0.9 KB per frame and 0.65 to 0.13 ms per frame for 48 slimes on a 4000 node test map, same paths. A slime plans a ship route once per goal and walks the stored corners; it plans again only when the goal moves, the map is rebuilt or it leaves the route. Plans share one queue with a 1 ms cap per frame, and a goal with no route is not planned again for 1.5 s. A resting slime is not driven: its rest timer runs down and it wakes in a frame bucket by its id (rest lengths unchanged). A hop refused by another slime or no floor waits 0.5, 1, 2, then 4 s. Idle slimes aboard rest longer when more than 12 are idle. Items, turrets and mines are scanned once per 2 s for all slimes. The hover icon is looked up once for all baby slimes. Host-wide ticks run once per frame, not once per slime. The orbit walk map and the free-width pass are built in slices. The turret escape check of a slime outdoors runs every 0.1 s (every frame while an escape goes). A pile build that runs out of time resumes where it stopped instead of restarting. A bench test (`HerdBenchmarkTests`) runs 48 and 12 simulated slimes for 5 minutes and fails above 4 ms average (1.5 ms for 12) or any 20 ms frame. No setting changed. Not play-tested.
- Change: measurement for the large-herd frame cost (story "Choppy and low fps with a large herd", part 1, no behaviour change). One mod call over 50 ms now writes a `Long call` line with its longest step. A real frame over 150 ms writes a `Long frame` line with the GC count change, so a GC frame shows apart from a mod frame. The `Frame window` line shows heap growth in KB per frame. `Host chores` has a timer for each step. A job run in slices names its longest step in the `Walk map built` line. The landing line is now `Landing frames summary (...)`. The frame timers allocate nothing per frame. A new bench test prints ms and bytes per frame of the current path planner for 48 slimes. No setting changed. Not play-tested.
- Public API version 2 (only additions). `IsTooBigForShip` now gives the real answer on every player's game. New `CanCapture(slime)` and `GetRadius(slime)`. `Capture` also refuses a slime that is dying, in a launch or super jump, in the landing descent, crossing a shaft, floating in orbit or on the roof, on the chain, or during the ship recall. A captured slime drops its job (load put down, monster let go; Cooking contents and Lantern light stay) and starts fresh on release. API.md is rewritten from the code, and the soft-dependency example has a small captor. No setting changed. Not play-tested.
- Fix: the Rescue Slime now frees players bitten by Hung to Dry's tarantula. It goes to one who lies collapsed or was let go, and leaves one who is being dragged. A grown slime waits while the tarantula holds the player at the burrow, like a crewmate, and goes when they are let go. A too-big one also frees a player held at the burrow. The tarantula rescue came from the Hung to Dry author (Militus1).
- Fix: the Rescue Slime no longer dances when its cut springs a Hung to Dry mask trap and the player is still wrapped.
- Removed the Shopping Cart link. Slimes leave shopping carts alone.
- A missing optional mod now logs one Info line (it was Debug). Interactive Terminal API has type and member checks, and its slime list only registers when the link is ready.
- Calls into Lethal Casino, Casino Plus, JPOG Raptor, Sell Bodies and Farm and Cook turn their feature off with one log line on the first failure. They no longer fail again every frame. A test rejects a silent catch in `src/Compat`.
- COMPATIBILITY_TESTING.md lists the tested version of each optional mod.
- Fix: slimes holding each other up in narrow mineshaft corridors (story "Mineshaft: slimes hold each other up"). Indoors, two slimes that refuse each other now sort it out in seconds: the slime on a job (else the lower id) passes through the other for one hop, the other backs off 0.5, 1, 2, 4 s; six seconds of refusals by slimes alone count as one failed try for the indoor last resort. The facility hop test ignores slimes on another level and slimes hidden in the shaft. A narrow pipe or door opening (below the squeeze need) is passed by an indoor slip after two refusals at one spot; `SqueezeMinOpening` is unchanged, and the logged "needs" now matches the box test. A shaft landing picks a spot free of slimes and players (ring spots when the side spots are taken). A Scout aims at the main entrance with its level, arrives only on that level, and counts as finished when it reaches the main entrance. A climb above the ladder jump's limit inside a mineshaft goes to the shaft crossing (no more `TooHigh` loops). The indoor last resort uses the free shaft exit spot when the goal is on the other level, and never a door with no route to the goal. No setting changed. Not play-tested.
- Docs: the README and guide present the Dead Slime return (80% of everything fed, food counted double) as a reward, and say that only the mineshaft elevator shaft is not play-tested. Text only; no behavior changed.
- Log noise fixes. The crumb dump on a scene unload is written only after a fault since the last dump (Info with DebugLogging on), never for 0 events. Frame timers run only in a live network session, and the host or client label is right. The TooManyEmotes self-check runs once when the local player exists. The 30 s heartbeat is written only in a game. No setting changed.
- Change: frame budget and one shared think cap (story "Frame budget for big herds"). Budget, landed, 30 grown slimes: host mod average at most 4 ms and no frame over 20 ms; client at most 1 ms and 5 ms (docs/INTERNALS.md). AI intervals, searches, the timed checks and the danger scan now share one 3 ms cap per frame, where before the AI cap (2 ms) and the search cap (3 ms) added up and one AI interval could run 30 ms. Each AI interval has the 4 ms limit. A waiting job runs after at most 6 frames (hop decision), 3 (AI interval), 15 (danger scan) or 30 (timed check). Motion code is not deferred. The danger scan no longer allocates a list and parsed name sets on every call. The frame timers now run on clients too, every line names `host` or `client`, and one `Landing frames` line is written per landing with the top three costs. No setting changed. The numbers come from a model run (30 slimes: average 4.16 to 3.21 ms, longest frame 35.6 to 14.4 ms, frames over 20 ms 353 to 0; 70 slimes: 9.31 to 6.93 ms, longest 45.1 to 16.7 ms), not from a play test. Not play-tested.
- Version and settings check on join. A client with another mod version, or different values for the settings in docs/MULTIPLAYER.md, sees one HUD tip and a log listing. The host log names the player. For a short list of gameplay settings the client uses the host's values in memory for the session; no config file is changed.
- A player who joins late now sees what the Porter, Forager and Scavenger slimes carry, and the chips bags the Casino Slime made (with their scan node). The host sends them again to the new player only. A play test has not checked this.
- A new test scans the code for a sound, particle, face or tip that starts only under a host check.
- Save safety: the save has a format number. A bad, unknown or newer grown slime entry no longer breaks loading or erases data, and a save or load error in a slime item can no longer stop the game's own item loop. Tests now round-trip every kind and state.
- New: one short HUD tip at the first egg, hatch, feed, grown slime and too-big slime, once per save for each player. `[General] ShowFirstTimeTips` (default true) turns them off.
- Every setting description starts with a scope tag (`[Host]`, `[Each player]` or `[All players must match]`), and settings read only at load also carry `[Restart]`. No default, key or range changed.
- MoreCompany hardening for lobbies above four players: the Scavenger death check is bounds-checked and drops a dead player who left, and the Lethal Casino Plus game owner lookup skips slots with no player. A test covers 32 players.
- COMPATIBILITY_TESTING.md has the code review notes and the exact owner steps for LethalConfig and MoreCompany. Neither is play tested yet.
- Crash breadcrumbs. The mod keeps a ring of recent events (state changes, jobs, super jumps, spawns, RPCs) and writes it to the log with a `FAULT` line when mod code throws, on a scene unload, and with a 30 s heartbeat line. Every patch, RPC handler and update loop now catches and reports once instead of every frame, and a slime that keeps faulting rests for 30 s. The disk log is flushed after each dump. Works with `DebugLogging` off. No new setting. See docs/INTERNALS.md. Not play-tested.

## 0.1.2 - 2026-12-31

- Store page shortened to about 8,000 characters. The detail moved to docs/GUIDE.md, docs/MONSTERS.md, docs/MULTIPLAYER.md and docs/INTERNALS.md. Store page text corrected to match the mod: the super jump section, the monster attack table removed, the kinds table brought up to date, the optional mods table and known limits fixed, and wrong defaults (`FightBackKinds`, `MonstersToAlwaysKeepClearOf`) corrected. A test now checks the defaults in the most useful settings list.

## 0.1.1 - 2026-12-31

- The full settings list moved to docs/SETTINGS.md on GitHub. The store page now shows a short list of the most useful settings.
- A slime egg costs 60 credits in the store by default (was 100), so a new crew can buy one with its starting credits.

## 0.1.0 - 2026-12-31

First public release. It is an open play test: the owner has played it in single player across many moons. Expect rough edges, more so in multiplayer and with very large herds. Report problems on GitHub issues.

### What it adds

- **Slime eggs.** Eggs are rare scrap in facilities. You can carry, scan and sell them. The Company store also sells them (`buy slime egg`, 100 credits by default).
- **Hatching.** Every egg in the ship hatches into a baby slime when the next quota starts. Each egg turns into a random kind.
- **Feeding.** A baby is a one-hand item. Hold an item, look at the slime and press E. It eats the scrap value of the item, and food counts double. Scrap with no value gives nothing, so a slime also works as trash disposal.
- **Growing.** A baby that has eaten enough becomes a grown slime. A grown slime has four size stages. Feeding it up a stage makes its job better. Stages 2 and 3 are too big for the ship door and do a different job from outside.
- **Health.** A hurt slime looks smaller and regrows over time on a moon. A dead slime leaves a Dead Slime scrap item. You can sell it at the Company desk or feed it to another slime.
- **Bouncing.** Land on top of a grown or too-big slime and you bounce with no fall damage.
- **Giants in orbit.** Too-big slimes stay outside the ship. In orbit they ride on the chain below the ship.
- **Feeding a clinging creature.** A slime can pull a Tulip Snake or a Snare Flea off you and eat it.

### The kinds

- **Equipment.** Gives one random store item each day the ship lands.
- **Bee Lover.** Flies out to a free beehive and comes back with a Slimed Beehive. A too-big one takes every free hive on the moon.
- **Lantern.** A grown one goes into the facility and lights it. A too-big one gives a beam of light over the ship, a searchlight on the nearest outdoor monster, and a glow at the doors.
- **Scout.** A grown one walks to the main entrance, so you can follow it out. A too-big one sheds a trail of motes that shows the way.
- **Porter.** Carries scrap that a player has held, and the dropship deliveries, to the ship. A too-big one spits each item through the ship door.
- **Distraction.** Draws chasing monsters away from the crew.
- **Scavenger.** Hauls dead monster bodies and Dead Slimes to the ship. A too-big one brings back dead crewmates. Needs the Sell Bodies mod.
- **Casino.** At the Company, a Casino Slime that fits through a door jumps into the casino, leaves a bag of casino chips inside the entrance, and tours the games. It watches a player, cheers a win and slumps at a loss, and stays until take-off. A too-big one waits outside and spits out a chips bag. Feed it a worthless item or a key and it rolls a value: part pays you as a chips bag, the rest feeds it. Needs the Lethal Casino mod.
- **Forager.** Collects loose outdoor items that players have never held.
- **Cooking.** A grown one cooks the ingredients you feed it. A too-big one brings back raw ingredients. Needs the Farming and Cooking mod.
- **Medic.** A hurt player presses E on it and bites it to heal. The Medic gets smaller. Hurt slimes bite a too-big Medic too.
- **Rescue.** Cuts down wrapped or hanging teammates. A too-big one eats spiders and spits out a Silk Bundle. Needs the Hung to Dry mod.

### Terminal

- `slime <kind>` opens a bestiary entry for each kind. An entry unlocks when any player scans that kind.
- `slimes` opens the Slime Field Notes page. `slimes list` shows every living slime of your crew.

### Optional mods

None is needed. Each adds something when installed: Lethal Gorilla, JPOG Raptor, FairAI, Hung to Dry, TooManyEmotes, Interactive Terminal API, LethalLevelLoader, DawnLib, Lethal Casino, Lethal Casino Plus, Sell Bodies, Farm and Cook, RandomDelivery and Shopping Cart. See the README for what each one does.

### Multiplayer

Every player needs the mod. Every player must use the host's config file. Every setting is listed in the README.

### Reporting problems

Debug logging is on by default during the 0.x play test. Attach your `LogOutput.log` (in the BepInEx folder) to each report. Set `DebugLogging = false` for a slightly smaller log.
