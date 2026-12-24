# Changelog

## Unreleased

- Monsters and slimes hurt each other. A slime never starts a fight. Explosions and stray attacks hurt it. The dog, the giant and the worm attack slimes they meet (config `Danger.MonstersThatAttackSlimes`). A small slime flees with the scared face. A large slime hits back (`FightBackMinStage`, `FightBackDamage`). The README names the FairAI settings for `Business Goo`.
- With `EnableMod` false, the plugin now stops in `Awake` before any Harmony patch. README and test checklists say every player needs the mod and the host's config. The unproven compatibility table is gone.

- Medic Slime, a new slime kind that looks like a cake: a sponge body with a lighter frosting layer on top. Eggs can hatch into it. A hurt player presses E on a grown Medic with empty hands to eat a bite. A bite heals 20 health and makes the slime one step smaller. It never disappears and cannot be bitten below baby size. A player at full health cannot take a bite. Feeding makes it grow again. The host checks the bite and every player sees the new size. New config section `Medic Slime`: `Enable`, `Weight`, `GrowthCost`, `BiteHeal`, `BiteSteps`. Equipment Slime and Bee Lover Slime also get a `Weight` for the egg pick.
- Bee Lover slimes take a bee hive. Once a day, a grown Bee Lover slime hops out of the ship, is gone for `Bee Lover Slime.TripSeconds` (default 60), then the host removes one free hive and its bees and the slime spits out a Slimed Beehive (value `SlimedBeehiveValue`, default 175, synced with the game's scrap values). Removed unused config keys `BeeDetectionRange`, `AttackRange`, `PathfindingTimeout`, `TeleportFallbackEnabled`; they return with the walking story.
- New config `Feeding.NeverEatNames`: items whose name contains an entry are refused. Default: Apparatus, Shopping Cart, Belt bag, Utility Belt, Key. It wins over every other rule.
- Food counts double when fed to a slime. Four `[Food]` config boxes (food names, DawnLib tags, LethalLevelLoader tags, not-food names) and a `Multiplier` (default 2, 1 turns it off) decide it. The Farming and Cooking mod's food counts on default config. The feed tip and the debug log show the bonus.
- Slimes now eat scrap from other mods whatever its item class. Eggs, bodies and the Slimed Beehive toggle still refuse as before.
- Grown slimes wander near the ship. After the ship lands and the door opens, a grown slime may walk out and wander within a range that depends on its size stage. A slime turns back when a monster comes near, and bigger slimes let it come closer. When the ship leaves, every slime outside walks back, and any slime still outside after 4 seconds is teleported to the doorway. No wandering on the Company moon. Aboard, slimes hop with the same hop system as baby slimes. New config section `Wander`: `SlimesWander`, `WanderRangePerSizeStage`, `TurnBackDistancePerSizeStage`.
- Equipment Slime gives one store item a day. When the ship lands on a moon (not the Company), each grown Equipment Slime spits out one random item from the store list, with value 0. It uses `AllowedItems`, `BlockedItems`, `SelectionMode` and `PriceWeightFactor`. A saved "used today" flag stops a second item after a reload. The old `DropTable` and `Equipment Crate` config keys are no longer used.

- Eggs hatch. When a quota is met and a new one starts, the host removes every egg in the ship (on the floor or in a pocket) and a baby slime appears at that spot. It is blue (Equipment) or yellow and black (Bee Lover), has a pumpkin face, faces the nearest player and bobs. It never blocks the door. A baby slime is an item: grab it with one hand, carry it and drop it. It cannot go in a pocket, it is not scrap, and the Company desk does not take it. It saves with the ship, with its kind, how much it ate and whether it grew.
- The slime egg is real scrap, cloned from a vanilla item so the game accepts it. It spawns in facilities, can be carried and scanned, and saves with the ship.
- Every slime egg has one fixed green look. It no longer takes a random Easter egg pattern, and it keeps its look after reload.
- Eggs held by one player hatch into slimes at separate spots on the ship floor.
- A saved egg keeps its slime kind after reload.
- Feeding. Look at a baby slime holding scrap and press E. The host takes the scrap value, the item leaves the hand, and the slime grows to four times the size at the growth cost. Eggs, bodies, other mods' items and the Slimed Beehive (config toggle) are refused. New config: `Feeding.AllowSlimedBeehive`.
- Slime faces show emotions: happy, excited, sad, scared and hurt. The host picks one and every player sees it. A slime is excited while a player within 3 m holds scrap. Hurt, scared and sad are ready for later stories.
- Grown slimes have a save layer. It writes one string under ES3 key `GoodForBusiness_GrownSlimes` in the current save slot, on the host, and clears it when the crew is fired. A save with slimes still loads without the mod, and newer or broken slime data loads as no slimes.
- The slime body is one smooth blob. The seam line, the hard ring at the flat bottom and the hard highlight band are gone.
- Each slime has its own size, up to 20 percent off its stage size. The host rolls it at hatch, every player sees it, it stays through growth and it saves with the slime. New config: `Visuals.SizeVariation` (0 to 50, default 20, 0 is off). Helpers for the wander and ship door stories: `SlimeSize.Bravery`, `SlimeSize.ClampForDoor`.
- A grown slime is a real creature: enemy type `Business Goo` (prefab `GoodForBusiness_Goo`), built on the game's `EnemyAI`. It walks on the ship, never hurts a player, never joins a moon spawn list and can be killed with a shovel. Every player sees one death message and it is removed from the save. Health per size stage is config `Grown Slime.HealthPerSizeStage`. It survives the end-of-round enemy despawn.
- Test hotkeys. With `Testing.EnableTestHotkeys` on (default off), the host presses F9 to hatch every egg in the ship and F10 to grow every slime one stage. Keys can be rebound. A client sees a tip. A start-up warning shows when the switch is on.
- Config: `Rarity`, `RarityOverrides` and `Value` in section Slime Egg. The eight per-moon entries and `GlobalSpawnChance` are gone.

## 0.1.0

First test build for friends. The plugin only loads and logs a message. It adds no gameplay yet.
