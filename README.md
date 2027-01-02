# GoodForBusiness

A Lethal Company mod. Find slime eggs, hatch them, feed them scrap and get a helpful slime. Each slime has a job: carry loot, heal, light the way, draw monsters, and more.

Nothing you feed a slime is wasted. A grown slime that dies leaves a Dead Slime worth 80% of everything it ate, and food counts double. A slime raised on food can pay back more scrap than it cost.

![A Lantern Slime and a Distraction Slime on the ship, with a third slime napping behind them](https://raw.githubusercontent.com/bernvaughn/lethal-company-good-for-business/main/docs/screenshots/slimes-on-the-ship.png)

![A giant Bee Lover Slime asleep and drifting in orbit](https://raw.githubusercontent.com/bernvaughn/lethal-company-good-for-business/main/docs/screenshots/sleeping-giant-in-orbit.png)

> **Status: first public release.** The owner has play-tested it in single player across many moons. Multiplayer with friends is being tested now, so expect rough edges there and with very large herds. Report problems on [GitHub issues](https://github.com/bernvaughn/lethal-company-good-for-business/issues).

## Install

1. Open r2modman or the Thunderstore Mod Manager.
2. Search for `GoodForBusiness` and install it. BepInEx and LethalLib come as dependencies.
3. Manual install: put `GoodForBusiness.dll` in `BepInEx/plugins/GoodForBusiness/`.
4. Start the game once. The config file appears at `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg`.

Every player in the lobby needs the mod and the host's config.

## How to play

1. **Find an egg.** It is rare scrap in facilities, and the Company store sells it. You can carry, scan and sell it.
2. **Bring it to the ship.** Each egg has a hatch timer of 1 to 3 days (look at the egg to see it). It goes down by one at each take-off at the end of a day, while the egg is in the ship room. At 0 the egg hatches into a baby slime of a random kind.
3. **Carry the baby.** It is a one-hand item.
4. **Feed it.** Hold an item, look at the slime and press E. It eats the scrap value, and food counts double. An item worth 0 needs a held E and adds nothing. It refuses store tools, eggs, bodies and keys.
5. **It grows.** A slime that has eaten enough becomes a grown slime. It can no longer be picked up. It hops, wanders near the ship, does its job and can be killed. For a far trip it makes a charged super jump. When the ship leaves, every slime flies back to it.
6. **A dead slime pays you back.** A grown slime that dies leaves a Dead Slime worth 80% of everything it ate. Sell it at the Company desk or feed it to another slime. A baby that dies leaves nothing.
7. **Slimes are bouncy.** Fall onto a grown slime and you bounce off with no fall damage.
8. **A crew wipe costs scrap, not slimes.** Eggs and Dead Slimes are lost; babies in the ship and grown slimes stay (see the guide).

## The slime kinds

| Kind | Look | What it does | Needs |
|---|---|---|---|
| Equipment | Blue, in a navy courier cap | Gives one random store item each time the ship lands. | |
| Bee Lover | Yellow with black stripes and little wings | Jumps out to a free hive once a day and comes back with a Slimed Beehive. A too-big one takes every free hive. | |
| Lantern | Amber, glowing, in an iron cage | A grown one goes into the facility and lights it. A too-big one stays by the ship with a sky beam, a searchlight on the nearest monster and glowing doors. | |
| Scout | Mint green, in a ranger hat | A grown one goes in by a random fire exit and walks to the main entrance. It opens locked doors with no key and carries loose keys home to the ship floor. Follow it out. A too-big one leaves a trail of motes that shows the way. | |
| Porter | Olive backpack with a bedroll | Carries items that players dropped or ordered to the ship, and opens the dropship. Every delivery ends with a throw: the slime goes to the ship doorway, winds up and throws each item onto the deck. A too-big one carries more, leaps to the dropship and throws from outside the door. | |
| Distraction | Hazard orange with a flashing beacon | Draws a chasing monster away from the crew, dancing as it goes. It holds turrets off. | |
| Scavenger | A grey-green body bag | Hauls dead monster bodies and Dead Slimes to the ship. A too-big one brings back dead crewmates. | Sell Bodies |
| Casino | Deep red, in a tux and top hat | At the Company it jumps into the casino, watches the games and cheers or slumps, and a grown one watching you slowly raises your casino luck. Feed it a worthless item or a key for a lucky feed that can pay chips. A too-big one spits out chips. | Lethal Casino |
| Forager | A tan wicker basket | Collects loose outdoor items that no player has held. A too-big one carries several. | |
| Cooking | Purple pot with a chef hat | A grown one is a living crockpot: feed it ingredients and it spits out the dish. A too-big one brings back raw ingredients. | Farm and Cook |
| Medic | A party cake with a cherry | Goes to a badly hurt player. Press E with empty hands for a bite that heals 20 health. It shrinks with each bite. | |
| Rescue | Pale silver-white, in a red helmet | Super jumps to a wrapped or hanging teammate and cuts them down. It also comes in for a Snare Flea. A too-big one eats spiders. | Hung to Dry |

- `slime <kind>` opens one entry: `slime equipment`, `slime beelover`, `slime lantern`, `slime scout`, `slime medic`, `slime rescue`, `slime porter`, `slime scavenger`, `slime casino`, `slime distraction`, `slime forager`, `slime cooking`. The in-game terminal entries carry the detail for each kind.

## Size stages

A baby grows when it has eaten 100 in total. A grown slime has four size stages. It reaches the next stages at 300, 500 and 900 in total. From stage 2 it is too big for the ship door: it stays outside, floats around the ship in orbit and does a different job from outside. A bigger slime does its job better and has more health.

## Optional mods

None of these is needed. Each one adds something when it is installed.

| Optional mod | What it adds |
|---|---|
| Lethal Gorilla, JPOG Raptor | Distraction Slimes can draw gorillas and raptors. |
| FairAI | Slimes ignore FairAI quicksand. |
| Hung to Dry | The Rescue Slime and the Silk Bundle. |
| TooManyEmotes | Slimes join a player's emote. |
| Interactive Terminal API | An interactive slime list on the terminal. |
| LethalLevelLoader, DawnLib | Food tags for what slimes eat. |
| Lethal Casino, Lethal Casino Plus | The Casino Slime and its reaction to the games. |
| Sell Bodies | The Scavenger Slime. |
| Farm and Cook | The Cooking Slime and its recipes. |
| RandomDelivery | The Porter Slime reads the mod's trap list. |

## The most useful settings

The full list of every setting is in [docs/SETTINGS.md](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/SETTINGS.md).

The most useful settings:

- `EnableMod` (default true): turns the mod on. It must match on all players.
- `DebugLogging` (default true): writes detailed lines to the log.
- `[Slime Kinds]`: the host turns each kind on or off.
- `[Slime Egg]` `Rarity` (default 25) and `StorePrice` (default 60): how often eggs spawn and what the store charges.
- `NeverEatNames` (default `Apparatus, Shopping Cart, Belt bag, Utility Belt, Key`): items a slime refuses.
- `SuperJumpEnabled` (default true): false makes slimes walk and use plain launches instead of super jumps.
- `BounceOnSlimes` (default true): false gives the game's normal fall damage.
- `SlimesWander` (default true): grown slimes wander near the ship.
- `HoardingBugsStealBabies` (default true): hoarding bugs carry off baby slimes.
- `ExplosionDamage` (default 6): damage of one explosion to a slime. 0 means never.

## Known limits

- Multiplayer is still being tested. Expect rough edges, more so with very large herds.
- The look is built in code from simple shapes. There are no 3D models. The slimes have their own sounds.
- No Equipment item on the Company moon.
- MoreCompany and LethalConfig: the code and harness tests are reviewed, but nobody has play tested them yet. LethalConfig marks every setting "may require a restart"; read the `[Host]`, `[Each player]`, `[All players must match]` and `[Restart]` tags at the start of each description instead.
- Test hotkeys work for the host only.
- A door-size slime squeezes through a mineshaft elevator shaft to reach the other level. This is new and not yet play-tested.

## More

The detail is in these pages. The in-game terminal entries (`slime <kind>`) also carry per-kind detail, so look there first.

- [Player guide](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/GUIDE.md): every kind, size stages, health, feeding, bounce, store, terminal, super jump and wandering.
- [Slimes and monsters](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/MONSTERS.md): dogs, turrets, mines, explosions, water and FairAI.
- [Multiplayer](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/MULTIPLAYER.md): which settings must match.
- [All settings](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/SETTINGS.md)
- [Internals](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/INTERNALS.md) and the [API for other mods](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/API.md): plugin GUIDs, save conversion, log lines.
- After a crash, send the `BepInEx/LogOutput.log` file. The "Crash breadcrumbs" section of the Internals page says what the last lines hold.
- [Changelog](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/CHANGELOG.md)

## License

MIT License
