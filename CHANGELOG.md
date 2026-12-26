# Changelog

## Unreleased

- An Equipment Slime now makes an item with a show. It plays a short bloop and a jiggle in 3D (heard up to 18 m). The item flies in a visible arc from the top of the slime to its landing spot and plays its normal drop sound. Then the slime keeps a happy face and dances in place for 6 seconds without hopping away (a scared or hurt slime stops at once). With `DebugLogging` on, the log shows when the sound and the dance start.
- Grown slimes now leave the ship on the Company moon and wander twice as far (`[Wander] CompanyMoonRangeMultiplier`, default 2). Baby slimes stay aboard. Lantern and Scout Slimes still never go inside there. All slimes are still aboard when the ship leaves.
- A bitten Medic Slime slowly regrows with the day clock: `[Medic Slime] RegrowPerDay` (default 0.5, 0 turns it off) of its cost over one full day while the ship is landed. Nothing regrows in orbit. It stops at full, never raises the size stage and adds nothing to the lifetime-fed total. A bite now needs at least the last bite step of fed total (100 of 300 at the defaults). The Company moon has no day clock, so there it uses real time at the game's clock speed. With `DebugLogging` on, the host logs a regrowing Medic at most once a minute.
- Hoarding bugs steal baby slimes like scrap, outside or in the facility. The slime plays a short alarm when a bug takes it, and a player can take it back from the nest. A baby on the ship is safe, and grown slimes are never taken. `[Danger] HoardingBugsStealBabies` (default true) turns this off.
- Fix: slimes hopped nowhere after the walk map landed. A hop toward the next point of a route was refused when every candidate was not closer to a point that was nearer than one hop. The hop point is now a full hop ahead on the route, and a route hop skips the closer-than-before check. A Lantern or Scout Slime that makes no progress for 90 seconds, with no player within 30 m, jumps to the door as before. A blocked slime now logs its goal, next point and distances.
- Slimes on the ship look scared from the fired alarm until they fly out.
- Grown slimes leave the ship door, wander and come back, on any ship. The mod builds a walk map of the ship and the ground around it from the real colliders and the level's nav mesh, once when the ship lands. Slimes hop along the route it finds out through the door and back in. A slime with no route out stays inside and does not wait at the sill. On a ship with more than one deck, slimes walk up and down the stairs, and a baby that spawns on the upper deck stays there. A Lantern or Scout Slime walks out of the ship toward the entrance. It only teleports from the ship when no route exists. With `DebugLogging` on, the log shows the route at landing (or why there is none) and each door crossing.
- With `DebugLogging` on, each hit on a slime logs its kind and size stage, who hit it, the damage and the health left. A killing hit adds a second line, "Slime dies", with the kind and the cause.
- Spiders attack slimes. `Bunker Spider` joins the default of `[Danger] MonstersThatAttackSlimes`. When Hung to Dry is installed, its spiders (Old Tarantula, Orb Weaver, Ogre-faced Spider, Trapdoor Spider, Tarantula Wolf Spider) attack slimes too. The new `[Danger] HungToDrySpidersAttackSlimes` (default true) turns this off. The Jumping Spider is left out. A slime now shows its scared face while a listed monster is near and in sight. An existing config keeps its old list. To add the spider by hand, append `,Bunker Spider` to `[Danger] MonstersThatAttackSlimes` in the mod's file in `BepInEx/config`, or delete that key so the new default is written.
- When the crew is fired, every free slime on the ship (baby, grown and too-big) is pulled out through the ship door into space, tumbling, as the players are. The ship reset removes them as before.
- Slimes never get stuck in the ship. Every hop, spawn, grow, recall and rescue checks room for the slime's whole body at its real size (personal size and door clamp included), against walls, doors, the door frame and furniture. Grown slimes keep apart; players still walk through them. The take-off recall gives each slime its own spot and moves it once. Slimes in or near the door frame move inside before the door closes, and a slime that gives up leaving goes to the middle of the ship. A slime inside something solid, or one that wants to hop but cannot for about 20 seconds, moves to the nearest clear spot. The same check runs for saved slimes after a load. With `DebugLogging` on, a blocked slime logs its position and the refusing check (at most every 10 seconds), and each rescue logs one line.
- Scout Slime: a new kind, mint green. A grown one walks to a fire exit (the main entrance when the moon has none), goes into the facility and hops to the main entrance. It waits there (`WaitSeconds`), walks back to the fire exit side and repeats. It plays a soft blip on each hop and its scan node shows from further away (`ScanRange`). It reuses the Lantern door crossing, and the ship recall brings it aboard.
- A grown slime keeps growing when fed, through size stages above grown (`StageGrowthCosts`, `SizePerSizeStage`). From `DoorLimitStage` (default 2) it is too big for the ship door. It is squeezed out onto the ship deck, looks sad, stays with the ship in orbit, on landing and at take-off, and saves and loads on the deck. A Medic bite or a config change that drops it below the limit lets it back inside. The mod measures the door opening in game and logs it once. A too-big slime is drawn at least 1.2 times as wide as the door. A smaller one is drawn narrower than it.
- Test hotkey F8 (`SpawnBabyKey`) spawns a baby slime of a random kind in front of the host.
- Slimes float on water, rise with a flood and ignore quicksand, including FairAI's quicksand kill. A baby slime dropped in water stays at the surface.
- Public API for other mods: `GoodForBusiness.GoodForBusinessAPI` (version 1). Queries, host-only requests (feed, hurt, kill, emotion, capture and release), never-eat and wander-block hooks and events. See API.md.
- Grown slimes stay with the ship through landing and take-off, are no longer despawned at take-off, and travel in chains of hops to a chosen spot, rest, then pick another. Hops no longer snap back. With `DebugLogging` on, the slime logs where it is at landing, door open, leaving the ship and take-off.
- Grown slimes can be scanned again and show a feed prompt.
- Grown slimes scan while the ship is landed, even on modded ships, because their scan tag no longer needs a clear line of sight.
- F10 grows baby slimes again. It now finds slimes through the slime registry, and logs how many it found and why it skipped any.
- Slimes eat any held item the hard rules allow. An item with no scrap value gives 0 growth ("Eat worthless item: [E]", held for a moment), so slimes work as trash disposal.
- The Equipment Slime drops its item beyond its body radius, so it cannot hide inside a big slime. A held baby slime no longer shows a feed prompt on a grown slime.
- The Equipment Slime's item pops out of the slime and lands on a checked floor spot beside it, in the same place on every client.
- The default block list (Clipboard, ToyCube) no longer logs a "matches no store item" warning.

## 0.1.0

First test release for friends. Eggs, three slime kinds, feeding, wandering and danger are in. Not play-tested yet.

- Slime eggs spawn as rare scrap in facilities, hatch when the next quota starts and save with the ship.
- Three slime kinds: Equipment (blue), Bee Lover (yellow and black) and Medic (a cake).
- Feed scrap to a baby slime to grow it. Food counts double. Keys, the Apparatus and bags are never eaten.
- Equipment Slime gives one store item on each landed day.
- Bee Lover slime leaves for a while and spits out a Slimed Beehive if a free hive was left.
- Medic Slime heals a hurt player 20 health per bite and shrinks one step.
- Lantern Slime glows: a bright light that reaches a room, and a glowing body. It grows with size. If it cannot walk out of the ship, it jumps to the main entrance only when no player is within 30 m. A grown one walks to the main entrance, teleports in at the door and wanders the facility. It teleports to the ship door when the ship leaves. It stays out on the Company moon.
- Grown slimes are real creatures (`Business Goo`). They walk, wander near the ship and can be killed.
- Monsters and slimes can hurt each other. Small slimes flee, large ones hit back.
- Slimes show faces, bob, hop, squash and stretch, vary in size and save with the ship.
- Host-only test hotkeys (F9 hatch, F10 grow), off by default.
- Every player needs the mod and the host's config. With `EnableMod` false the mod does nothing.
- Full settings list in the README.
