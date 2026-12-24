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
- **Configurable**: Spawn rates, growth costs, drop tables, and more via BepInEx config.
- **Multiplayer Compatible**: Synced via Unity Netcode.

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

### Packages and releases

Every CI run builds the Thunderstore package with `tcli` and uploads it as an
artifact. Download it and import it in r2modman with "Import local mod".

A tag that starts with `v` makes a GitHub release with the zip attached. To release:

1. Bump the version in `src/PluginInfo.cs`, `GoodForBusiness.csproj`, `manifest.json` and `thunderstore.toml`.
2. Add an entry to `CHANGELOG.md`.
3. Push a tag, for example `git tag v0.1.0 && git push origin v0.1.0`.

## Compatibility

This mod has been tested and is compatible with the following popular mods:

| Mod | Status | Notes |
|-----|--------|-------|
| [MoreCompany](https://thunderstore.io/c/lethal-company/p/MoreCompany/) | ✅ Compatible | Supports 6+ players |
| [LateCompany](https://thunderstore.io/c/lethal-company/p/LateCompany/) | ✅ Compatible | Supports late join |
| [BrutalCompany](https://thunderstore.io/c/lethal-company/p/BrutalCompany/) | ✅ Compatible | Enemy changes don't affect slimes |
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/LethalLevelLoader/) | ✅ Compatible | Custom moons supported via `RarityOverrides` config |
| [LethalConfig](https://thunderstore.io/c/lethal-company/p/LethalConfig/) | ✅ Compatible | Config menu integration |
| [SlotCount](https://thunderstore.io/c/lethal-company/p/SlotCount/) | ✅ Compatible | Inventory expansion works with eggs |

**Note**: Compatibility is tested with the versions listed in the manifest. New versions of these mods may require re-testing.

### Business Goo

A grown slime is an enemy type named `Business Goo`, with prefab name `GoodForBusiness_Goo`. Other mods match on these names. Keep both in the Orbit Enemy Purge keep list. The type is in no moon spawn list. It never hurts a player.

## Configuration

All settings can be configured via the BepInEx config file at `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg` or through the in-game LethalConfig menu (if installed).

Key settings:
- **Slime Egg**: One `Rarity` for all moons, optional per-moon `RarityOverrides` (for example `Titan:40,Rend:0`), scrap `Value`
- **Equipment Slime**: Growth cost (default 300), equipment drop table (JSON)
- **Bee Lover Slime**: Growth cost (default 400), `SlimedBeehiveValue` (default 175, set by the host), `TripSeconds` (default 60). Once a day, after the ship lands, a grown Bee Lover slime hops out of the ship and is gone for `TripSeconds`. If a free hive is still on the moon, the hive and its bees are removed for everyone and the slime spits out a Slimed Beehive on the ship floor. If players took the hive first, nothing happens and the day is not spent.
- **Medic Slime**: `Enable`, `Weight`, growth cost (default 300), `BiteHeal` (default 20), `BiteSteps` (default 3). Every slime kind has a `Weight` for the egg pick (default 10).
- **Visuals**: Slime bobbing, face players toggle, size variation
- **Feeding**: Look at a slime with scrap in hand and press E. The slime eats it and grows at the growth cost. It never eats eggs, bodies or anything in the `Feeding.NeverEatNames` list (default: Apparatus, Shopping Cart, Belt bag, Utility Belt, Key). Scrap from other mods can be fed. Food gives double growth (see `[Food]` config). `AllowSlimedBeehive` (default off) lets it eat the Slimed Beehive.

## License

MIT License