# GoodForBusiness

A Lethal Company mod. Find slime eggs, hatch them, feed them scrap and get a helpful slime.

> **Status: first public release.** The owner has play-tested it in single player across many moons. Multiplayer with friends is being tested now, so expect rough edges there and with very large herds. Report problems on [GitHub issues](https://github.com/bernvaughn/lethal-company-good-for-business/issues).

## Install

1. Open r2modman or the Thunderstore Mod Manager.
2. Search for `GoodForBusiness` and install it. BepInEx and LethalLib come as dependencies.
3. Manual install: put `GoodForBusiness.dll` in `BepInEx/plugins/GoodForBusiness/`.
4. Start the game once. The config file appears at `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg`.

Every player in the lobby needs the mod.

## How to play

1. **Find an egg.** It is rare scrap in facilities. You can carry, scan and sell it.
2. **Bring it to the ship.** When the next quota starts, every egg in the ship hatches into a baby slime.
3. **Carry the baby.** It is a one-hand item. It does not fit in a pocket and the Company desk does not take it.
4. **Feed it.** Hold an item, look at the slime and press E. It eats the scrap value. An item worth 0 needs a held E and adds nothing to growth (only the Casino Slime does something with it, see its row). A store tool (not scrap, not a key) is refused with "Slime won't eat this". Food counts double. The slime opens its mouth, the item flies in and it chews with a crunch (`Visuals.EatingAnimation` false skips the show and plays a plain eat sound). A refused item gets a head shake with one soft note and stays in your hand. It never eats eggs, bodies, or items in `Feeding.NeverEatNames` (Apparatus, Shopping Cart, Belt bag, Utility Belt, Key).
5. **It grows** when it has eaten its growth cost. A baby that reaches its cost becomes a grown creature where it is: off the ship, in water, in the facility, or in a hand (it drops first). A grown slime is never grabbable. It hops, can wander near the ship, and can be killed. For a far trip it makes a charged super jump (see Super jump). When the ship starts to leave, every slime outside flies back to the ship.
6. **A dead slime is not a total loss.** A grown slime that dies swells for a moment and bursts with a wet splat, throwing blobs of goo in its own color that land and fade after a few seconds (a bigger slime makes a bigger mess; `Visuals.DeathBurst` false makes it shrink away with no goo). A death by explosion (rocket, landmine, Old Bird missile, or a hit beside a blast) bursts much bigger and throws the Dead Slime a few meters away from the blast. It leaves a **Dead Slime** scrap item where it died, worth `DeadSlimeValueShare` (default 80%) of everything it was fed, rounded down. It lies flat like a puddle. Sell it at the Company desk, or feed it to another slime (it feeds for its value, with no food bonus). A baby slime that dies leaves nothing, and the fired reset removes slimes without an item.
7. **Slimes are bouncy.** Fall onto the top of a grown or too-big slime and you bounce off it with no fall damage, so a slime under a ledge, a cliff or the ship's roof is a safe way down. The bounce grows with the fall speed and the slime's size (`BounceFactor`, held between `BounceMinSpeed` and `BounceMaxSpeed`). Hold jump as you land for a higher bounce (`JumpBoost`). The landing after the bounce is also free for about 3 s, so a bounce never kills. You keep control and can steer off the slime. Walking into a slime or standing on one does nothing, and a baby slime does not bounce you. The slime squashes and wobbles, makes a soft boing and is not hurt. Every player sees and hears it. `BounceOnSlimes = false` gives the game's normal fall damage.

## Optional mods

None of these is needed. Each one adds something when it is installed.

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

## The slime kinds

| Kind | Look | Growth cost (default) | What it gives |
|---|---|---|---|
| Equipment | Blue, a navy courier cap with a gold badge | 100 | One random store item on each day the ship lands on a moon. It has value 0. |
| Bee Lover | Yellow with wide black stripes, two feelers and little see-through wings | 100 | Once a day it jumps out of the ship door toward a free hive and is gone for 60 seconds. It jumps back, the hive goes and the slime spits out a Slimed Beehive (value 175 at the smallest size). A HUD tip for its leaving and its return shows only with `ShowTripTips` (off by default). While it is away its scan tag, feed prompt and collider are off. A too-big one takes every free hive on the moon in its trip and spits one Slimed Beehive per hive. |
| Lantern | Amber, glows, in a dark iron cage with a ring handle | 100 | A grown one goes into the facility and lights it. A too-big one stays near the ship while it is landed and gives three things: a thin beam of light straight up that shows from anywhere on the moon (it tumbles while the slime super jumps), a searchlight (`SearchlightMeters`, 60 m) that locks on the outdoor monster closest to the ship (a thin line, gold to red, with a pulsing red spot on the monster; no tip or text), and a warm glow at the ship door and outside the main entrance and each fire exit. They stop when it dies. |
| Scout | Mint green, in a tan ranger hat | 100 | A grown one walks through the facility to the main entrance. Follow it out. A too-big one cannot enter. When the ship has landed it sheds mint-green motes that drift from the deck toward the facility, and a stream of motes inside runs along the route to the main entrance. Follow the motes to find the way out. A too-big one on the ground also wears a slow cloud of the same motes (`Visuals.ScoutMoteCloud`), faint without a trail and full with one, so you can always tell it is a Scout. |
| Porter | Olive backpack with shoulder straps and an orange bedroll. Its front pocket bulges when it carries items. | 100 | A grown one carries items that players dropped or ordered to the ship: things a player has held before (from the main entrance and from outside, once they lie still for 30 s) and the dropship's deliveries. It opens a dropship that nobody opened (`GiantsOpenDropship`). A too-big one leaps to the dropship (`GiantPorterLeap`), carries more, stands in front of the ship door and spits each item through it onto the ship floor. |
| Distraction | Hazard orange with a yellow and black striped band and a beacon on top that flashes while it draws a monster; it makes a bubbling call | 100 | A grown one, while the ship is landed, goes out when any monster (not on `CreaturesNotHostileToPlayers`, not on its `NeverDistracts`) starts a chase on a player or comes near one. It covers `NoticeMeters` (40 m); for a chase farther away it super jumps up to `JumpReachMeters` (350 m, 500 m too big). It draws the monster after it, away from the crew, and pulls a monster that chases a player off the player. While it distracts it dances (`DanceWhileDistracting`) and shows a thin beam to the monster (`ShowBeam`). A door-size one also follows the crew into the facility and stays there while it draws a monster. It can be hurt and die. It holds turrets off in range (see Turrets). A monster hurts it only with its own attack, like any other slime. |
| Scavenger | A solid grey-green body bag with a zipper and a toe tag | 100 | Needs the mod Sell Bodies. A grown one hauls dead monster bodies and Dead Slimes to the ship (super jumping to far ones), and goes into the facility for one when none lies outside. A too-big one brings back dead crewmates and the items they held. |
| Casino | Deep red with white diamonds above a black tux and a black top hat with a gold band | 100 | Needs the mod Lethal Casino. At the Company, one that fits through a door jumps into the casino, leaves a bag of chips inside the entrance, tours the games, watches a player, cheers a win and slumps at a loss, and stays there until take-off. A too-big one waits outside and spits out a chips bag. Feed it a worthless item or a key (`EatsKeys`): it rolls a value, and part pays you as a chips bag (`LuckyFeedPaysChips`) while the rest feeds it. Other kinds refuse keys. |
| Forager | A tan wicker basket with an arched handle, berries and a leaf on top | 100 | Collects loose outdoor items that no player has held, within 350 m of the ship (500 m too big). It skips items worth 0 and items on `NeverTakes` (Beer, Chips, Pipe by default). A too-big one carries several per trip. |
| Cooking | Purple pot with side handles, a chef hat and a little steam | 100 | Needs the Farming and Cooking mod. A grown one is a living crockpot: feed it ingredients and it spits out the cooked dish. A too-big one brings back raw ingredients on each landing (`ForageCountPerSizeStage`, default 0,0,2,4 for stages 0 to 3). |
| Medic | A party cake with drips, sprinkles and a cherry | 100 | A hurt player presses E on it with empty hands. A bite heals 20 health and costs the Medic health, so it looks smaller. It never kills the Medic. A grown or too-big Medic outside goes to a player under 50 health (`GoesToHurtPlayers`, within 350 m, 500 m too big) by super jump, lands beside them and waits 30 s. A door-size one also comes into the facility for a hurt player there; a too-big one waits at the entrance. |
| Rescue | Pale silver-white, with a darker silk stripe, in a red helmet with a lamp | 100 | Needs the mod Hung to Dry. A grown one super jumps to a wrapped or hanging teammate within 350 m and cuts them down after 8 seconds beside them. It goes into the facility for a teammate there (`GoesInside`), and comes in for a Snare Flea on a player (`ComesInsideForSnareFlea`). A too-big one goes too, within 500 m, stays outside, and eats a spider that attacks it or comes within 4 m, digests for 120 seconds, then spits out a Silk Bundle (scrap, 40 to 90). |

Every kind grows when it has eaten 100 in total. Its size stages follow at 300, 500 and 900 in total (see Size stages).

### Unavailable kinds in a save

The host drops slimes with retired IDs 6, 7 and 8 when loading a save. It also drops eggs with ID 7. Each dropped item gets one log entry.

A kind is unavailable when its `Enable<Kind>` setting is false or the mod it needs is not installed. When the host loads a save, each egg, baby, grown and too-big slime of an unavailable kind (on the ship, in orbit or outside) becomes an available kind. The new kind is a weighted pick using the egg weights (`Weight` of each kind). It keeps its age, size stage, health fraction, position and fed progress. If the growth cost of the new kind is different, the fed total is set to the new kind's threshold for the same stage plus the same fraction of progress to the next stage. Cooking contents are reset unless the new kind holds them. The pick is seeded from the save, so it is the same on every load, and the result is written to the save. Turning a kind back on does not convert anything back. With no kind available, nothing changes. A setting changed during a session counts at the next load. The host sees one tip, such as "2 Casino slimes became other kinds", and the log names each slime (`Kind unavailable: Casino (required mod missing) -> Lantern, size stage 2`). Clients that join later do not see the tip. Dead Slimes keep their kind. Items held by a storage mod convert only if that mod restores them through the game's own item loader. This was not checked. With `ConvertUnavailableKinds` false, a baby or grown slime keeps its kind (a slime that is off by config still acts; one whose mod is missing has no ability), and an egg keeps its kind and picks a new one when it hatches. With no kind on, the egg stays an egg.

### Size stages

A grown slime has four size stages (0 to 3). Feeding it up a stage makes its ability better. With the default `DoorLimitStage = 2`, stages 0 and 1 fit the ship door and stages 2 and 3 are too big. The feed tip says "it will be too big for the ship" when an item would take a slime to a too-big stage. The scan text of a slime one stage below the limit says "next size: too big for the ship".

| Stage | Door | Health | Equipment item price factor | Beehive value | Lantern light | Scout speed | Medic |
|---|---|---|---|---|---|---|---|
| 0 | fits | 4 | 1 | 175 | x1 | x1 | 3 bites from full health |
| 1 | fits | 6 | 0.7 | 225 | x1.4 | x1.4 | 5 bites |
| 2 | too big | 9 | 0.4 | 275 | x1.4 | x1.4 | 8 bites; slimes eat too |
| 3 | too big | 12 | 0.1 | 325 | x1.4 | x1.4 | 11 bites; slimes eat too |

A grown slime reaches stage 0 when it has eaten 100 in total, stage 1 at 300, stage 2 at 500 and stage 3 at 900. All values are the defaults and can be changed in the config. A short list uses the default for the missing stages.

A too-big Lantern, Scout or Bee Lover does a different job from the deck (beacon and searchlight, scent trail, all hives). A stage above the first too-big stage lengthens the searchlight reach by half (60 m, 90 m, 120 m) and brightens the beacon (the Lantern list ratio when it rises, else x1.4 per stage) and the trail motes live twice as long.

An item in the TAB (utility) slot can be fed like any other held item. With `DebugLogging` on, the feed line names the item and slot: `Slime fed 12 by Weed killer (slot TAB) (food x2), now 30 / 100.` (slot 1 to 4, or TAB).

Health decides how big a grown slime looks. A hurt slime is smaller (down to about baby size just above 0 health) and regrows `[Grown Slime] RegrowPerDay` (default 0.5) of its full health over one in-game day on a moon, smoothly. Nothing regrows in orbit. Feeding a hurt slime heals it first (1 health per point of feed value, and the tip says "Heal"). Only the rest counts toward growth. Being hurt never changes what the slime was fed, its size stage or its sell value as a Dead Slime. At 0 health it dies.

A Medic bite takes the first grown size's full health divided by `BiteSteps` (4 / 3 = 1 health at the defaults) off the Medic. A bite that would take it to 0 is refused ("Too small to bite"). A bigger Medic has more health, so it gives more bites from full health: 3, 5, 8 and 11. At 0.5 per day it regrows 2, 3, 4.5 and 6 health per day.

A hurt grown slime of any kind (not a Medic) with no job, outdoors, on the chain or in orbit, goes to the nearest too-big Medic and bites it. A Medic never bites another Medic. A slime goes only when it misses at least `SlimeBiteHeal` health or is below half health, and the most hurt slime eats first. It does not queue at a Medic whose bite would be refused. The bite takes the same health off the Medic as a player's bite, so the Medic shrinks. The slime gains `SlimeBiteHeal` health per bite, and does the happy dance. One slime eats from a Medic at a time, `SlimeBiteGapSeconds` apart. No slime bites while a hurt player is within 6 m of the Medic. On the chain and in orbit a slime within `SlimeBiteOrbitMeters` eats from where it is, and a goo blob flies between them. A bite that would take the Medic to 0 is refused. Door-size Medics are never eaten.

An egg picks its kind by `Weight` (the same for every kind by default). The host can turn kinds off in `[Slime Kinds]`.

### Feeding a clinging creature

A Tulip Snake latched onto you, or a Snare Flea on your head, can be fed to a slime. Stand within reach of any slime, baby or grown, of any kind. The slime's prompt reads "Feed the Tulip Snake to the slime" or "Feed the Snare Flea to the slime". A flea blinds you, so a large prompt also fills the screen while a slime is in reach. The slime pulls the creature off you and eats it. The creature is removed and leaves no body, so it cannot also be sold. Each press eats one Tulip Snake. The reach grows with the slime's size.

A slime within reach of a Snare Flea takes it off by itself after `SnareFleaAutoRescueSeconds` (2 s). Set it to 0 to turn this off.

When a Snare Flea is on a player, the nearest free slime within `SnareFleaComeMeters` (60 m, up to 150 m, 0 = off) sets off for the player at once and calls as it goes and as it arrives. The range is a straight line, and the slime must also have a walking route. It must be on the same side of the door. A slime gives up after 15 to 60 s with no move (longer for a longer route). A Rescue Slime goes first. A baby slime that is not held does not come. A too-big slime does not come inside. `SnareFleaAutoRescueSeconds` counts from when the slime is in reach. If no slime inside can come, a Rescue Slime from outside goes in for a Snare Flea (see Rescue Slime, `ComesInsideForSnareFlea`). Tulip Snakes are unchanged: walk up and press.

The food is what the body would have sold for. With [Sell Bodies](https://thunderstore.io/c/lethal-company/p/Entity378/SellBodiesFixed/) installed, the mod reads its config as it is now: a roll between `Min price of Tulip Snake Bodies` and `Max price of Tulip Snake Bodies` (Snare Flea: the Centipede keys), with its `[Multiplier Options]` applied as it applies them to a body. Without it, the slime uses `TulipSnakeFoodMin/Max` (25 to 40) and `SnareFleaFoodMin/Max` (45 to 70). The food bonus does not apply. The host decides, and it works for every player.

Sell Bodies body items are scrap, so a slime also eats a dead monster body at its scrap value.

## Super jump

A grown or too-big slime travels far by a charged super jump. It squeezes down small and wide, goes boing, and flies to its goal in one big arc, tumbling a little. A longer jump takes a longer wind-up (up to 4 seconds). It lands with a squash and a soft thud. Every player sees and hears it.

- A slime jumps when its walk is longer than 25 m or blocked. A grown slime jumps up to 350 m, a too-big one up to 500 m (`SuperJumpMinMeters`, `SuperJumpMaxMeters`, `SuperJumpMaxMetersTooBig`). It lands on clear ground beside its goal, not on a roof, in water, on a mine or in a turret's fire. When it finds no safe spot, it walks.
- Jobs use it: a Porter, Forager or Scavenger goes out to an item and home with it, a Medic or Rescue Slime goes to a player in need, a Distraction Slime goes to a chase, and slimes jump to the main entrance, a fire exit or the casino door. A too-big Porter leaps to the dropship.
- A slime crosses a bridge or catwalk by jumping over it. A door-size slime that needs the other level of a mineshaft squeezes into the elevator shaft and comes out beside the far door. This is new and not yet play-tested.
- A slime waits 8 seconds between voluntary jumps. There is no super jump inside the facility, for babies, or near a monster that attacks the slime.
- `SuperJumpEnabled` false turns it off. Slimes then walk and use the plain launches.

## Store

With `[Slime Egg] SoldInStore` on (the default), the Company store sells the **Slime Egg** for 60 credits (`StorePrice`). Type `buy slime egg` (the dropship brings it) or `info slime egg`. It is the same egg as a found one: it hatches into a random kind and sells for the egg's scrap `Value`, not its price. The store's quota sales can discount it like any item. An Equipment Slime never spits out an egg.

## Terminal

Each slime kind has a bestiary entry at the ship terminal with three parts: Baby, Grown and Too big. An entry unlocks the first time any player scans that kind, baby or grown, with the usual new-creature popup. Before that it shows "No data". Unlocks are saved with the save file and shared with every player.

- `slime <kind>` opens one entry: `slime equipment`, `slime beelover`, `slime lantern`, `slime scout`, `slime medic`, `slime rescue`, `slime porter`, `slime scavenger`, `slime casino`, `slime distraction`, `slime forager`, `slime cooking`. `info slime <kind>` works too. This is the only form. The plain words (`medic`, `scout`) belong to the game and other mods, so buying the Medic Bag or an emote works as before.
- `slime` alone, or with an unknown kind, opens the Slime Field Notes page. `slimes` opens the same page, and `slimes list` shows your crew's slimes.
- The mod answers `slime <kind>` before the game's store matching and before other mods' matching. At startup it runs each command through the game's parser (nothing is bought). A command that would open something else is logged as a warning with what it opens.
- `bestiary` lists the entries with the vanilla ones.

The numbers in the text follow your config. Rescue, Scavenger and Cooking entries show only when their required mod is installed. Selecting a line on the page in a terminal mod such as Interactive Terminal API still opens the entry.

### Slimes list

Type `slimes list` at the terminal, or pick the `SLIMES LIST` line on the `slimes` page. It shows one entry per living slime: kind, baby / grown / too big, size "N of 4", health as a bar (a baby has none), fed "x / y", and where it is (ship, deck, outside, facility or away). It reads state that every player already has, so a client sees the same list as the host. A grown slime that the host keeps unspawned in the save is not listed. The list shows 4 slimes per page, in a stable order, with a header like "63 slimes - page 2 of 16". At the plain terminal type `slimes list 2` for page 2 (the page names the next and previous commands). With Interactive Terminal API installed, press `D` for the next page and `A` for the previous one; `Back` from a slime returns to the same page.

With Interactive Terminal API (WhiteSpike) installed, the list is interactive: move the cursor, select a slime to see its details and its lore entry. Without it, the plain page works. The mod builds and runs without that mod. A Bee Lover on a trip shows as "away", also for a player who joined during the trip.

## Multiplayer

- Every player needs the mod. It adds network prefabs, so a player without it cannot join.
- Every player must use the same config file as the host. The host's values decide gameplay. Copy the host's `com.bernvaughn.GoodForBusiness.cfg` to every player.
- `StorePrice` and `SoldInStore` must match on all players. If the store lists differ, a client's purchase can deliver the wrong item.
- `EnableMod` must match on all players. With it off, the mod does nothing and adds no network prefabs.
- A bounce is decided on the falling player's own game. The squash and the boing are sent through the host and shown to everyone.
- `NeverEatNames` and `AllowSlimedBeehive` are also read on the client. A different value gives wrong tips or a refused feed.

## Settings

The config file is `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg`. The LethalConfig menu has not been tested. The full list of every setting, with defaults, is in [docs/SETTINGS.md](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/SETTINGS.md).

The most useful settings:

- `EnableMod` (default true): turns the mod on. It must match on all players.
- `DebugLogging` (default true): writes detailed lines to the log.
- `[Slime Kinds]`: the host turns each kind on or off.
- `[Slime Egg]` `Rarity` (default 15) and `StorePrice` (default 60): how often eggs spawn and what the store charges.
- `NeverEatNames` (default `Apparatus, Shopping Cart, Belt bag, Utility Belt, Key`): items a slime refuses.
- `SuperJumpEnabled` (default true): false makes slimes walk and use plain launches instead of super jumps.
- `BounceOnSlimes` (default true): false gives the game's normal fall damage.
- `SlimesWander` (default true): grown slimes wander near the ship.
- `HoardingBugsStealBabies` (default true): hoarding bugs carry off baby slimes.
- `ExplosionDamage` (default 6): damage of one explosion to a slime. 0 means never.

## Known limits

- Multiplayer is still being tested. Expect rough edges, more so with very large herds.
- The look is built in code from simple shapes. There are no 3D models. The slimes have their own sounds (crunch, boing, calls).
- The Bee Lover slime does not walk to the hive. It jumps out and comes back.
- No Equipment item on the Company moon.
- Every player needs the mod and the host's config.
- Rescue Slime: a rescue frees the player the same way a teammate does, so a mask-trap cocoon still springs its Masked. A player a live spider carries is skipped. The digest is not saved, so a reload ends it and the Silk Bundle is not spat.
- Compatibility with MoreCompany and LethalConfig is not tested.
- Test hotkeys work for the host only.
- The Cooking Slime cooks in creature form only. It reads the other mod by reflection, so an update of Farming and Cooking that renames its fields turns the recipe match into the 3-ingredient rule.
- A baby slime does not save its lifetime total of food. After a reload it counts from what it holds now. A baby never leaves a Dead Slime, so this only matters once it grows.


## For other mod authors

Mods can ask about slimes, react to events and capture a slime through a small public API. See [API.md](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/API.md).

### Business Goo

A grown slime is an enemy type named `Business Goo`, with prefab name `GoodForBusiness_Goo`. Other mods match on these names. Keep both in the Orbit Enemy Purge keep list. The type is in no moon spawn list. It never hurts a player.

### Slimes and monsters

A slime never starts a fight and never draws a monster. It does take damage:

- Explosions, shotgun pellets and stray attacks hurt a slime that is in the way.
- **Slimes are hurt only by the game's own attacks.** The mod never walks a monster to a slime, turns it, plays its attack or deals a hit in its name. A monster hurts a slime only when its own code attacks a creature: a contact attack (`OnCollideWithEnemy`) or a target it picks itself. The hit takes health, never kills at once, and a hit slime has 2 s of grace. Vanilla monsters with such an attack: Eyeless Dog (see below), Baboon Hawk, Bush Wolf, Giant Kiwi, Sand Worm and the Old Bird (its missiles are explosions). A modded monster hurts a slime only if its own type overrides `OnCollideWithEnemy`. A touch from a monster that is not attacking does not hurt. A monster with no attack does not hurt a slime. Monsters on `CreaturesNotHostileToPlayers` never hurt a slime, and a slime is not afraid of them. Red Locust Bees never attack a Bee Lover Slime. A slime is afraid only of a monster that can really hurt it, and of hazards. The Stegosaurus always makes an idle wandering slime turn back. A slime on a trip or a job does not turn back for a monster on `MonstersToAlwaysKeepClearOf` (the Stegosaurus, Red Locust Bees and Turret by default): it goes around it at `AlwaysKeepClearMeters`.
- **Eyeless Dog.** The dog is blind. It hears a slime noise (hop landing 8 m, spit 10 m, dance 12 m, hurt 14 m) through its own hearing, hunts with its own AI, lunges the normal way, and bites only the first slime it reaches in one lunge, for `MonsterHitDamage`. A hurt slime calls the dog. The host deals the bite and every client sees it.
- A hit slime shows the hurt face. A small slime runs away with the scared face. A large slime (`FightBackMinStage`) of a kind in `FightBackKinds` hits back at a monster. It never hurts a player.
- The host decides all damage.
- Hoarding bugs take a baby slime as loot, like scrap (`HoardingBugsStealBabies`). The slime squeaks an alarm when taken. Take it back from the nest, as with other loot, and the bug gets angry. A baby on the ship is safe. A grown slime is never taken.

Config section `Danger`: `CreaturesNotHostileToPlayers` (default `Manticoil, Docile Locust Bees, Tulip Snake, Jumping Spider, Crystal Ray, Stingray`), `HoardingBugsStealBabies` (default true), `MonsterHitDamage` (default 3), `ExplosionDamage` (default 6, 0 means never), `FightBackMinStage` (default 2), `FightBackDamage` (default 1, 0 means never), `FightBackKinds` (default `Equipment,BeeLover,Lantern,Scout`), `DeadSlimeValueShare` (default 0.8, 0 leaves no item).

Turn on `DebugLogging` to log each monster name once, so you can check the names for the list.

**Turret zone.** A slime keeps out of an active turret's real zone, read from the turret (mode, rotation range, facing), not a fixed distance: 17 m while it detects, 32 m while it charges or fires, all round in berserk. A slime in the zone, targeted by the turret or hit by it moves off at once, also on a job. FairAI's rays pass through walls within 15 m, so only leaving the cone is safe up close; farther out, cover also counts. Job targets keep out of the turret's whole sweep at 32 m: a Porter, Forager or Scavenger does not fetch a load there, and no trip lands there, for as long as the turret is active; the work resumes when it is off. A hit through FairAI is named `Turret` (or `Landmine`, `Seamine`, `Boomba`, `Quicksand`), never `Plugin`.

**Mines and turrets** need no code from this mod. [FairAI](https://thunderstore.io/c/lethal-company/p/GoldenKitten/FairAI/) decides which enemies set off mines and get shot. FairAI writes `BepInEx/config/GoldenKitten.FairAI.cfg` after you host a lobby once. In section `[Mobs]` it adds these keys for `Business Goo` (FairAI strips spaces): `BusinessGoo.Mine`, `BusinessGoo.Turret Target`, `BusinessGoo.Turret Damage`, `BusinessGoo.Quicksand Kill`, and also `.Boomba`, `.Seamine` and `.Bertha`. All default to true. The master switches `ExplodeAllMobs`, `TurretTargetAllMobs` and `TurretDamageAllMobs` must stay true. `[ExplosionConfig] Damage` sets explosion damage to other enemies. It does not set slime damage: use `[Danger] ExplosionDamage`.

**Explosions and Old Birds.** An explosion hurts each grown or too-big slime inside its damage range once, by `ExplosionDamage` (6). A baby is not hurt. The mod never makes an Old Bird target a slime: only the game's own target logic can pick one. The host decides the damage.

**Water and quicksand.** Slimes float on water and rise with a flood. Vanilla quicksand does not touch them. With FairAI loaded, this mod skips FairAI's quicksand sink and kill for slimes, so no setting is needed. If the log warns that the FairAI hook failed, set `BusinessGoo.Quicksand Kill = false` under `[Mobs]` in `GoldenKitten.FairAI.cfg`. `QuicksandAllMobs = false` also works, but it affects every enemy.

### Wandering

A slime on its way to the facility, or on a trip (Lantern, Scout, Rescue, Scavenger, Porter, Casino), goes around a dangerous monster near its route. It plans a route that keeps `KeepClearMeters` from the monster, checked against the nav mesh, and plans again when the monster moves a few meters. A monster behind the slime, or off the route, does not stop it. A monster that stays in one place (a Trapdoor Spider in its burrow, a web spider) is only ever gone around. When no route round a moving monster exists, the slime does not go home. It hops away until the monster is `KeepClearMeters + 5 m` away and waits there, quiet and scared. After `RetryAfterSeconds` it checks again: when the monster can be gone around or is off the route, the slime goes on. It may take the other door (main entrance or fire exit) when that route is clear and the first is not. It goes home when it was hurt, a monster chases it, a monster comes within `FleeMeters`, it has checked `RetryMax` times, the head-home time has come, or the ship recalls it. `TurnBackDistancePerSizeStage` applies to idle wandering only. Inside the facility the rule holds the way in; the way out is not delayed. The log lines are in [docs/INTERNALS.md](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/INTERNALS.md).

**Slimes on a job.** With `BraveOnJobs` on, a slime on a job (a Porter run, a Forager run, a Scavenger trip, a Scout, Lantern or Rescue trip, or the way to the facility) does not wait, turn back or give up for a monster that has not noticed it. It still goes around it at `KeepClearMeters` when a route exists, and passes anyway when none does. It flees only when a monster targets it (approaches, winds up or hits) or has just hit it. A fleeing slime keeps its job, runs away, and goes back after the monster lets go and it was out of reach for 3 s (or after 12 s). A Porter keeps its item while it flees and drops it only when hit; it picks the item up again afterwards. After `RetryMax` flees in one trip the slime gives the trip up. Run and trip time-outs do not count time spent fleeing, waiting or going around, and a Porter run does not time out while it still gets closer to its goal. A monster on `MonstersToAlwaysKeepClearOf` is different: a slime of any size, on a job or roaming, goes around it at `AlwaysKeepClearMeters` whether it is targeted or not, never turns back or gives up the job for it, and waits at the circle's edge when its goal is inside (it never logs `Slime ignores` for it). A slime hit by any monster moves at least `FleeMeters` away from it, targeted or not. Idle slimes near the ship keep `TurnBackDistancePerSizeStage`. The log shows one `Jobs this landing` line per landing with jobs started, finished and abandoned per kind. The other log lines are in [docs/INTERNALS.md](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/INTERNALS.md).

After the ship lands and the door opens, a grown slime may leave the ship by a launch (a quick arc out of the door) and wander near the ship. The bigger the size stage, the farther it goes and the closer a monster may come before it turns back. A slime that was launched measures its range from where it landed, so it never turns back just for being launched. A slime that heads home (head-home time, a monster too close, a recall, or nothing left to do) goes toward the ship by hops or a super jump and, near the hull, flies in along an arc, the launch in reverse. It never walks up to the door from the ground. No slime walks, waits or rests under the hull or the outer deck: routes go round it, and a slime found there flies in or out. With `DebugLogging` on, each turn-back logs its reason (range, time, monster with name and distance, recall, no job). Baby slimes never wander. On the Company moon, a safe moon, grown slimes wander further, and may go anywhere in range, including near the Company desk. When the ship starts to leave, every door-size slime outside flies back to the ship in a quick arc, one after another. A too-big slime flies to its place in a chain under the ship. After 4 seconds the host teleports any slime that is still outside, or that cannot arrive in time, to the ship, so no slime is left behind. Aboard, grown slimes hop with the same hop system as baby slimes. Aboard, a slime only hops on real floor of the ship walk map: wide flat floor with a ceiling above, and stairs. Rails, ledges, window frames, furniture tops and the roof are not floor. A slime that ends up on one hops back to the nearest real floor within a few seconds, and a stuck slime is always moved to a different spot. Slimes change floors by jumping, down and up; the stairs are optional.

Config section `Wander`: `SlimesWander` (default on), `WanderRangePerSizeStage` (meters from the landing spot or the ramp, default `25,30,40,50`), `TooBigRoamMetersPerSizeStage` (meters, default `15,15,20,30`; a slime too big for the ship jumps down and roams near the ship while landed, keeps clear of the ramp, the door, buildings (`[Grown Slime] BuildingClearanceMeters`, also the casino) and other slimes, and goes back to the deck before take-off, then floats around the ship when `TooBigFloatInOrbit` is on), `LaunchOnLanding` (default on), `LaunchStaggerSeconds` (default `0.15`), `LaunchMinMeters` (default `10`), `LaunchMaxMeters` (default `20`), `TooBigNearShipMinMeters` (default `15`), `TooBigNearShipMaxMeters` (default `25`), `HeadHomeTime` (default `9:00 PM`), `[Grown Slime] TooBigLandingMeters` (default `40`, from the hull), `CompanyMoonRangeMultiplier` (default `2`) `TurnBackDistancePerSizeStage` (meters, default `25,18,12,8`, idle wandering only), `KeepClearMeters` (default `10`), `FleeMeters` (default `6`), `MonstersToAlwaysKeepClearOf` (default `Stegosaurus,Red Locust Bees,Turret`), `AlwaysKeepClearMeters` (default `12`), `RetryAfterSeconds` (default `15`) and `RetryMax` (default `4`).

## License

MIT License