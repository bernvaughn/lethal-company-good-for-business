# Changelog

## Unreleased

- Public API for other mods: `GoodForBusiness.GoodForBusinessAPI` (version 1). Queries, host-only requests (feed, hurt, kill, emotion, capture and release), never-eat and wander-block hooks and events. See API.md.
- Grown slimes stay with the ship through landing and take-off, are no longer despawned at take-off, and travel in chains of hops to a chosen spot, rest, then pick another. Hops no longer snap back. With `DebugLogging` on, the slime logs where it is at landing, door open, leaving the ship and take-off.

## 0.1.0

First test release for friends. Eggs, three slime kinds, feeding, wandering and danger are in. Not play-tested yet.

- Slime eggs spawn as rare scrap in facilities, hatch when the next quota starts and save with the ship.
- Three slime kinds: Equipment (blue), Bee Lover (yellow and black) and Medic (a cake).
- Feed scrap to a baby slime to grow it. Food counts double. Keys, the Apparatus and bags are never eaten.
- Equipment Slime gives one store item on each landed day.
- Bee Lover slime leaves for a while and spits out a Slimed Beehive if a free hive was left.
- Medic Slime heals a hurt player 20 health per bite and shrinks one step.
- Grown slimes are real creatures (`Business Goo`). They walk, wander near the ship and can be killed.
- Monsters and slimes can hurt each other. Small slimes flee, large ones hit back.
- Slimes show faces, bob, hop, squash and stretch, vary in size and save with the ship.
- Host-only test hotkeys (F9 hatch, F10 grow), off by default.
- Every player needs the mod and the host's config. With `EnableMod` false the mod does nothing.
- Full settings list in the README.
