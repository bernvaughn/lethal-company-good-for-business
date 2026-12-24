# GoodForBusiness

A Lethal Company mod that adds slime eggs hidden in generated dungeons. These hatch into colorful slimes with unique abilities that players can feed scrap to grow and unlock powerful daily abilities.

## Installation

1. Install [BepInEx](https://valkyrie.atlassian.net/wiki/spaces/BEXA/pages/513314819/Installing+BepInEx+pack) for Lethal Company.
2. Install [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/).
3. Download the latest release from Thunderstore or GitHub.
4. Place the `GoodForBusiness.dll` in your `BepInEx/plugins/` folder.
5. Launch the game. A config file will be generated at `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg`.

## Features

- **Slime Eggs**: Rare spawns in dungeons that hatch into slimes at quota reset.
- **Equipment Slime** (Blue): Produces 1 random equipment item every day.
- **Bee Lover Slime** (Yellow/Black): Hunts beehives and produces Slimed Beehives.
- **Medic Slime** (Cake): Looks like a cake. A hurt player presses E on a grown one to eat a bite. A bite heals 20 health and makes the slime one step smaller, down to baby size. Feed it to make it grow again.
- **Configurable**: Spawn rates, growth costs, equipment drops, and more via BepInEx config.
- **Multiplayer**: The host decides all slime logic. Every player needs the mod and the same config. Not fully play-tested yet.

## Development

### Build

```bash
dotnet build GoodForBusiness.csproj --configuration Release
```

### Project Structure

```
src/          - Mod source code
Tests/        - Unit tests
.github/      - CI/CD workflows

Thunderstore package files live at the repository root: `manifest.json`,
`icon.png` (256x256), `README.md`, `CHANGELOG.md` and `thunderstore.toml`.
```

### Packages

Every CI run builds the Thunderstore package with `tcli` and uploads it as an
artifact. Download it and import it in r2modman with "Import local mod".

## Releasing

A release is one click and one approval. No version is written by hand.

1. In each pull request, write the change under `## Unreleased` in `CHANGELOG.md`. Those lines become the release notes.
2. On GitHub, open Actions, pick Release, click Run workflow, keep the branch `main`, and pick the bump: `patch`, `minor` or `major`. Pick `none` only for the first release (0.1.0): it releases the version already in the files.
3. Wait for the run to reach the `thunderstore` environment, then approve the deployment.

The run does this, in order: bump the version everywhere, build, test and check the package, then commit the bump to `main`, push the tag `vX.Y.Z`, make the GitHub release with the zip, and (after approval) publish that same zip to Thunderstore. The package is checked before the push, so a bad package never leaves a commit or a tag. The workflow refuses any branch but `main`, and two releases cannot run at once.

A Thunderstore version cannot be replaced or deleted. Check the GitHub release before you approve. If the publish fails, the commit, tag and release stay: use "Re-run failed jobs" on the run. A version that is already on Thunderstore is skipped, so a re-run never publishes twice. Do not push a tag by hand: a tag does not start a release.

`scripts/bump_version.py` raises the version in `src/PluginInfo.cs`, `GoodForBusiness.csproj`, `manifest.json` and `thunderstore.toml`, and turns `## Unreleased` into `## X.Y.Z - date`.

## Multiplayer

- Every player needs the mod. It adds network prefabs, so a player without it cannot join.
- Every player must use the same config file as the host. The host's values decide gameplay. Copy the host's `com.bernvaughn.GoodForBusiness.cfg` to every player.
- `EnableMod` must match on all players. With it off, the mod does nothing and adds no network prefabs.
- `NeverEatNames` and `AllowSlimedBeehive` are also read on the client. A different value gives wrong tips or a refused feed.

## Compatibility

Not play-tested yet. See `COMPATIBILITY_TESTING.md` for the checklist and results. `MULTIPLAYER_TESTING.md` has the multiplayer checklist.

### Business Goo

A grown slime is an enemy type named `Business Goo`, with prefab name `GoodForBusiness_Goo`. Other mods match on these names. Keep both in the Orbit Enemy Purge keep list. The type is in no moon spawn list. It never hurts a player.

#### Slimes and monsters

A slime never starts a fight and never draws a monster. It does take damage:

- Explosions, shotgun pellets and stray attacks hurt a slime that is in the way.
- Monsters in `MonstersThatAttackSlimes` (default `MouthDog,ForestGiant,Earth Leviathan`) attack a slime they meet. Steering is best effort: the dog and the giant turn toward a nearby slime. The worm only hurts a slime that is close. Old Birds, baboon hawks, foxes and kiwis are not steered, because that would draw them to every slime. Add their names to the list for contact damage only.
- A hit slime shows the hurt face. A small slime runs away with the scared face. A large slime hits back at a monster. It never hurts a player.
- The host decides all damage.

Config section `Danger`: `MonstersThatAttackSlimes`, `MonsterHitDamage` (default 3), `FightBackMinStage` (default 2), `FightBackDamage` (default 1, 0 means never), `FightBackKinds` (default `Equipment,BeeLover`).

Turn on `DebugLogging` to log each monster name once, so you can check the names for the list.

**Mines and turrets** need no code from this mod. [FairAI](https://thunderstore.io/c/lethal-company/p/GoldenKitten/FairAI/) decides which enemies set off mines and get shot. FairAI writes `BepInEx/config/GoldenKitten.FairAI.cfg` after you host a lobby once. In section `[Mobs]` it adds these keys for `Business Goo` (FairAI strips spaces): `BusinessGoo.Mine`, `BusinessGoo.Turret Target`, `BusinessGoo.Turret Damage`, `BusinessGoo.Quicksand Kill`, and also `.Boomba`, `.Seamine` and `.Bertha`. All default to true. The master switches `ExplodeAllMobs`, `TurretTargetAllMobs` and `TurretDamageAllMobs` must stay true. `[ExplosionConfig] Damage` sets explosion damage to enemies.

### Wandering

After the ship lands and the door opens, a grown slime may walk out and wander near the ship. The bigger the size stage, the farther it goes and the closer a monster may come before it turns back. The smallest grown stage stays at the ramp. Baby slimes and the Company moon never see wandering. When the ship starts to leave, every slime outside walks back. After 4 seconds the host teleports any slime that is still outside to the ship doorway, so no slime is left behind. Aboard, grown slimes hop with the same hop system as baby slimes.

Config section `Wander`: `SlimesWander` (default on), `WanderRangePerSizeStage` (metres from the ramp, default `3,12,24,40`) and `TurnBackDistancePerSizeStage` (metres, default `25,18,12,8`).

## Configuration

All settings can be configured via the BepInEx config file at `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg` or through the in-game LethalConfig menu (if installed).

Key settings:
- **Slime Egg**: One `Rarity` for all moons, optional per-moon `RarityOverrides` (for example `Titan:40,Rend:0`), scrap `Value`
- **Equipment Slime**: Growth cost (default 300). Once per landed day, each grown slime spits out one store item with value 0. `AllowedItems` and `BlockedItems` (comma-separated, default block `Clipboard, ToyCube`), `SelectionMode` (`Random` or `PriceWeighted`, default `PriceWeighted`), `PriceWeightFactor` (default 1.0). Modded store items are included. No item on the Company moon
- **Bee Lover Slime**: Growth cost (default 400), `SlimedBeehiveValue` (default 175, set by the host), `TripSeconds` (default 60). Once a day, after the ship lands, a grown Bee Lover slime hops out of the ship and is gone for `TripSeconds`. If a free hive is still on the moon, the hive and its bees are removed for everyone and the slime spits out a Slimed Beehive on the ship floor. If players took the hive first, nothing happens and the day is not spent.
- **Medic Slime**: `Enable`, `Weight`, growth cost (default 300), `BiteHeal` (default 20), `BiteSteps` (default 3). Every slime kind has a `Weight` for the egg pick (default 10).
- **Visuals**: Slime bobbing, face players toggle, size variation
- **Feeding**: Look at a slime with scrap in hand and press E. The slime eats it and grows at the growth cost. It never eats eggs, bodies or anything in the `Feeding.NeverEatNames` list (default: Apparatus, Shopping Cart, Belt bag, Utility Belt, Key). Scrap from other mods can be fed. Food gives double growth (see `[Food]` config). `AllowSlimedBeehive` (default off) lets it eat the Slimed Beehive.
- **Testing** (off by default): `EnableTestHotkeys`, `HatchEggsKey` (F9) and `GrowSlimesKey` (F10). With the switch on, the host hatches every egg on the ship or grows every slime one stage with one key. Only the host can use them.

## License

MIT License