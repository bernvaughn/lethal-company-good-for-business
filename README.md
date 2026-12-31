# GoodForBusiness

A Lethal Company mod. Find slime eggs, hatch them, feed them scrap and get a helpful slime.

> **Status: first test release.** The owner has not finished the play tests. Nothing here is proven in a real lobby yet. Report problems on [GitHub issues](https://github.com/bernvaughn/lethal-company-good-for-business/issues). Checklists: `MULTIPLAYER_TESTING.md` and `COMPATIBILITY_TESTING.md`.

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
4. **Feed it.** Hold an item, look at the slime and press E. It eats the scrap value. Scrap with no value gives 0, so a slime also works as trash disposal (hold E for a moment). A store tool (not scrap, not a key) is refused with "Slime won't eat this". Food counts double. The slime opens its mouth, the item flies in and it chews with a crunch (set `Visuals.EatingAnimation` to false for the old sound). A refused item gets a head shake with one soft note and stays in your hand. It never eats eggs, bodies, or items in `Feeding.NeverEatNames` (Apparatus, Shopping Cart, Belt bag, Utility Belt, Key).
5. **It grows** when it has eaten its growth cost. A baby that reaches its cost becomes a grown creature where it is: off the ship, in water, in the facility, or in a hand (it drops first). A grown slime is never grabbable. It walks, can wander near the ship, and can be killed. It is pulled back to the ship on take-off.
6. **A dead slime is not a total loss.** A grown slime that dies swells for a moment and bursts with a wet splat, throwing blobs of goo in its own colour that land and fade after a few seconds (a bigger slime makes a bigger mess; `Visuals.DeathBurst` false plays the old 1.5 second shrink instead). A death by explosion (rocket, landmine, Old Bird missile, or a hit beside a blast) bursts much bigger and throws the Dead Slime a few metres away from the blast. It leaves a **Dead Slime** scrap item where it died, worth `DeadSlimeValueShare` (default 80%) of everything it was fed, rounded down. It lies flat like a puddle. Sell it at the Company desk, or feed it to another slime (it feeds for its value, with no food bonus). A baby slime that dies leaves nothing, and the fired reset removes slimes without an item.
7. **Slimes are bouncy.** Fall onto the top of a grown or too-big slime and you bounce off it with no fall damage, so a slime under a ledge, a cliff or the ship's roof is a safe way down. The bounce grows with the fall speed and the slime's size (`BounceFactor`, held between `BounceMinSpeed` and `BounceMaxSpeed`). Hold jump as you land for a higher bounce (`JumpBoost`). The landing after the bounce is also free for about 3 s, so a bounce never kills. You keep control and can steer off the slime. Walking into a slime or standing on one does nothing, and a baby slime does not bounce you. The slime squashes and wobbles, makes a soft boing and is not hurt. Every player sees and hears it. `BounceOnSlimes = false` gives the game's normal fall damage.

## Optional mods

None of these is needed. Each one adds something when it is installed.

| Optional mod | Plugin GUID | What it adds | Without it |
| --- | --- | --- | --- |
| Lethal Gorilla | `bcs4313_Gorilla` | Distraction Slimes draw gorillas into the mod's enemy-fight state. | Gorillas are treated like any other monster. |
| JPOG Raptor | `JPOGRaptor` | Distraction Slimes redirect raptors through their help-call mode. | Raptors are treated like any other monster. |
| FairAI | `GoldenKitten.FairAI` | Slimes ignore FairAI quicksand. | Slimes can sink in FairAI quicksand (set `Quicksand Kill = false` in its config). |
| Hung to Dry | `Militus.HungToDry` | Rescue Slime and the silk bundle. | Those two are not added. |
| TooManyEmotes | `FlipMods.TooManyEmotes` | Slimes join a player's emote. | Slimes do not join emotes. |
| Interactive Terminal API | `WhiteSpike.InteractiveTerminalAPI` | The interactive slime list on the terminal. | The plain terminal page is used. |
| LethalLevelLoader | `imabatby.lethallevelloader` | Food tags for what slimes eat. | Item names decide. |
| DawnLib | `com.github.teamxiaolan.dawnlib` | Food tags for what slimes eat. | Item names decide. |
| Lethal Casino | `mrgrm7.LethalCasino` | Casino Slime, the lucky chip and the reaction to the games. | No Casino Slime, chip or reaction. |
| Lethal Casino Plus | `LittleMarkoG.LethalCasinoPlus` | The Casino Slime also reacts to the Plus games. | It reacts to the Lethal Casino games only. |
| Sell Bodies | `Entity378.sellbodies` | Scavenger Slimes haul monster bodies. | They do not haul bodies. |
| Farm and Cook | `MelanieMelicious.FarmAndCook` | The Cooking Slime and its recipes. | The Cooking Slime does no cooking. |
| RandomDelivery | `Timofey.RandomDelivery` | The Porter Slime reads the mod's trap list. | It finds traps by a turret or landmine near a delivered item. |
| Shopping Cart | `com.github.WhiteSpike.ShoppingCart` | Slimes use shopping carts. | They do not use carts. |

Each mod is read by reflection (Interactive Terminal API is the one hard link, kept behind a guard). With a mod missing, the log has one line, for example `Lethal Gorilla not installed; gorilla targeting off.` If an installed mod has been updated and a member this mod reads is gone, the log has one warning with the mod, its version and the missing member, for example `Lethal Gorilla 1.5.0: Gorilla.src.GorillaAI.anger not found; gorilla targeting off.` The feature stays off for that session. CI fails if the built DLL references any other optional mod.

## The slime kinds

| Kind | Look | Growth cost (default) | What it gives |
|---|---|---|---|
| Equipment | Blue, a navy courier cap with a gold badge | 100 | One random store item on each day the ship lands on a moon. It has value 0. |
| Bee Lover | Yellow with wide black stripes, two feelers and little see-through wings | 100 | Once a day it flies out of the ship door toward a free hive and is gone for 60 seconds. It flies back in, the hive goes and the slime spits out a Slimed Beehive (value 175 at the smallest size). A HUD tip for its leaving and its return shows only with `ShowTripTips` (off by default). While it is away its scan tag, feed prompt and collider are off. A too-big one takes every free hive on the moon in its trip and spits one Slimed Beehive per hive. |
| Lantern | Amber, glows, in a dark iron cage with a ring handle | 100 | A grown one goes into the facility and lights it. A too-big one stays near the ship while it is landed and gives three things: a thin beam of light straight up that shows from anywhere on the moon, a searchlight (`SearchlightMeters`, 60 m) that locks on the outdoor monster closest to the ship (a thin line, gold to red, with a pulsing red spot on the monster; no tip or text), and a warm glow at the ship door and outside the main entrance and each fire exit. They stop when it dies. |
| Scout | Mint green, in a tan ranger hat | 100 | A grown one walks through the facility to the main entrance. Follow it out. A too-big one cannot enter. When the ship has landed it sheds mint-green motes that drift from the deck toward the facility, and a stream of motes inside runs along the route to the main entrance. Follow the motes to find the way out. A too-big one on the ground also wears a slow cloud of the same motes (`Visuals.ScoutMoteCloud`), faint without a trail and full with one, so you can always tell it is a Scout. |
| Porter | Olive backpack with shoulder straps and an orange bedroll. Its front pocket bulges when it carries items. | 100 | A grown one carries scrap that a player has held before, from the main entrance, and the dropship's deliveries, to the ship. A too-big one carries more, stands in front of the ship door and spits each item through it onto the ship floor. |
| Distraction | Hazard orange with a yellow and black striped band and a beacon on top that flashes while it draws a monster; it makes a bubbling call | 100 | A grown one, while the ship is landed, goes out when any monster (not on `CreaturesNotHostileToPlayers`, not on its `NeverDistracts`) starts a chase on a player or comes near one, and it is within `NoticeMeters` of the slime. It hops away from the crew and draws the monster after it, and pulls a monster that chases a player off the player. It can be hurt and die. It holds turrets off in range (see Turrets). A monster hurts it only with its own attack, like any other slime. |
| Scavenger | A solid grey-green body bag with a zipper and a toe tag | 100 | Needs the mod Sell Bodies. A grown one hauls dead monster bodies and Dead Slimes to the ship, and goes into the facility for one when none lies outside. A too-big one brings back dead crewmates and the items they held. |
| Casino | Deep red with white diamonds above a black tux and a black top hat with a gold band | 100 | Needs the mod Lethal Casino. A grown one eats a worthless item (a busted item, or a key) for a random amount of food. A too-big one spits out a bag of casino chips each time the ship lands at the Company. |
| Forager | A tan wicker basket with an arched handle, berries and a leaf on top | 100 | Collects loose outdoor items that players have never held. A too-big one carries several per trip. |
| Cooking | Purple pot with side handles, a chef hat and a little steam | 100 | Needs the Farming and Cooking mod. A grown one is a living crockpot: feed it ingredients and it spits out the cooked dish. A too-big one brings back raw ingredients on each landing (`ForageCountPerSizeStage`, default 0,0,2,4 for stages 0 to 3). |
| Medic | A party cake with drips, sprinkles and a cherry | 100 | A hurt player presses E on it with empty hands. A bite heals 20 health and costs the Medic health, so it looks smaller. It never kills the Medic. |
| Rescue | Pale silver-white, with a darker silk stripe, in a red helmet with a lamp | 100 | Needs the mod Hung to Dry. A grown one hops to a wrapped or hanging teammate within 350 m and cuts them down after 8 seconds beside them. A too-big one goes too, within 500 m, and eats a spider that attacks it or comes within 4 m, digests for 120 seconds, then spits out a Silk Bundle (scrap, 40 to 90). |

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

All values are the defaults and can be changed in the config. A short list uses the default for the missing stages.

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

## Store

With `[Slime Egg] SoldInStore` on (the default), the Company store sells the **Slime Egg** for 100 credits (`StorePrice`). Type `buy slime egg` (the dropship brings it) or `info slime egg`. It is the same egg as a found one: it hatches into a random kind and sells for the egg's scrap `Value`, not its price. The store's quota sales can discount it like any item. An Equipment Slime never spits out an egg.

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

## Releasing

A release is one click and one approval. No version is written by hand. The owner guide is `docs/RELEASING.md`.

1. In each pull request, write the change under `## Unreleased` in `CHANGELOG.md`. Those lines become the release notes.
2. On GitHub, open Actions, pick Release, click Run workflow, keep the branch `main`, and pick the bump: `patch`, `minor` or `major`. Pick `none` only for the first release (0.1.0): it releases the version already in the files.
3. Wait for the run to reach the `thunderstore` environment, then approve the deployment.

The run does this, in order: bump the version everywhere, build, test and check the package, then commit the bump to `main`, push the tag `vX.Y.Z`, make the GitHub release with the zip, and (after approval) publish that same zip to Thunderstore. The package is checked before the push, so a bad package never leaves a commit or a tag. The workflow refuses any branch but `main`, and two releases cannot run at once.

A Thunderstore version cannot be replaced or deleted. Check the GitHub release before you approve. If the publish fails, the commit, tag and release stay: use "Re-run failed jobs" on the run. A version that is already on Thunderstore is skipped, so a re-run never publishes twice. Do not push a tag by hand: a tag does not start a release.

`scripts/bump_version.py` raises the version in `src/PluginInfo.cs`, `GoodForBusiness.csproj`, `manifest.json` and `thunderstore.toml`, and turns `## Unreleased` into `## X.Y.Z - date`.

## Multiplayer

- Every player needs the mod. It adds network prefabs, so a player without it cannot join.
- Every player must use the same config file as the host. The host's values decide gameplay. Copy the host's `com.bernvaughn.GoodForBusiness.cfg` to every player.
- `StorePrice` and `SoldInStore` must match on all players. If the store lists differ, a client's purchase can deliver the wrong item.
- `EnableMod` must match on all players. With it off, the mod does nothing and adds no network prefabs.
- A bounce is decided on the falling player's own game. The squash and the boing are sent through the host and shown to everyone.
- `NeverEatNames` and `AllowSlimedBeehive` are also read on the client. A different value gives wrong tips or a refused feed.

## Configuration

The file is `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg`. The defaults below come from the code. The LethalConfig menu has not been tested.

### General

| Key | Default | Meaning |
|---|---|---|
| `EnableMod` | true | Turns the mod on. Needs a restart. Must match on all players. |
| `DebugLogging` | false | Writes debug lines to the log. |
| `ConvertUnavailableKinds` | true | When a save loads, a slime or egg of a kind that is turned off or whose required mod is missing becomes a random available kind. False keeps the old behavior (see Unavailable kinds in a save). |

### Slime Kinds

The host decides. A kind that is off never comes out of an egg, and the test hotkey never spawns it. The other kinds share its chance. Slimes of that kind that already exist stay and keep working. An unhatched egg of that kind picks another kind when it hatches. With every kind off, eggs do not spawn (this needs a restart) and the log shows one warning. The log shows the kinds that are on and off at start. LethalConfig lists these entries like any other (not tested).

| Key | Default | What it does |
|---|---|---|
| `EnableEquipment` | true | Equipment slimes can hatch. |
| `EnableBeeLover` | true | Bee Lover slimes can hatch. |
| `EnableLantern` | true | Lantern slimes can hatch. |
| `EnableScout` | true | Scout slimes can hatch. |
| `EnableMedic` | true | Medic slimes can hatch. |
| `EnableRescue` | true | Rescue slimes can hatch. Needs Hung to Dry. Without it this kind is off. |
| `EnablePorter` | true | Porter slimes can hatch. |
| `GiantsOpenDropship` | true | A Porter (too big or grown) opens a dropship that nobody opened. It sets off when the dropship is announced. |
| `DropshipOpenDelaySeconds` | 5 | Seconds a landed dropship waits for a player before a Porter opens it (0 to 120). |
| `GiantPorterLeap` | true | A too-big Porter going to open the dropship leaps to it in one arc. false makes it walk. |
| `PlayerDropWaitSeconds` | 30 | Seconds a player-dropped item lies still before a Porter takes it (0 to 600). |
| `PlayerDropClearMeters` | 10 | A Porter skips a dropped item while a player is this close (0 to 50). |
| `EnableScavenger` | true | Scavenger slimes can hatch. Needs Sell Bodies. Without it this kind is off. |
| `EnableCasino` | true | Casino slimes can hatch. Needs Lethal Casino. Without it this kind is off. |
| `EnableDistraction` | true | Distraction slimes can hatch. |
| `EnableForager` | true | Forager slimes can hatch. |
| `EnableCooking` | true | Cooking slimes can hatch. Needs the Farming and Cooking mod; without it this kind is always off. |

### Slime Egg

| Key | Default | Meaning |
|---|---|---|
| `Rarity` | 15 | How often the egg spawns as scrap on every moon. 0 turns it off. |
| `RarityOverrides` | empty | Per-moon rarity, for example `Titan:40,Rend:0`. |
| `Value` | 5 | Scrap value of the egg. A bought egg sells for the same value. |
| `StorePrice` | 100 | Price in the Company store, 0 to 9999. Needs a restart. |
| `SoldInStore` | true | Sell the egg in the Company store. False keeps it scrap only. Needs a restart. |
| `AnnounceNewKind` | true | Show a short tip to every player when an egg hatches a slime whose kind has no other living slime (any size, anywhere, in orbit too). Dead slimes and eggs do not count. The host's setting decides for everyone. |

### Equipment Slime

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. 0 means never. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `AllowedItems` | empty | If set, only these store items drop. |
| `BlockedItems` | `Clipboard, ToyCube` | Items that never drop. Ignored when AllowedItems is set. |
| `SelectionMode` | PriceWeighted | `Random` or `PriceWeighted` (cheap items more likely). |
| `PriceWeightFactor` | 1 | PriceWeighted only. 0 acts like Random. Used only when the per-stage list is empty. |
| `PriceWeightFactorPerSizeStage` | 1,0.7,0.4,0.1 | One factor per size stage. A lower factor makes costly items more likely. Empty uses `PriceWeightFactor`. |

### Bee Lover Slime

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `SlimedBeehiveValue` | 175 | Sell value of a Slimed Beehive. Used only when the per-stage list is empty. |
| `SlimedBeehiveValuePerSizeStage` | 175,225,275,325 | Value per size stage. Empty uses `SlimedBeehiveValue`. |
| `TripSeconds` | 60 | Seconds from the end of the flight out to the start of the flight home. |
| `ShowTripTips` | false | A HUD tip shows on each player's own screen when the slime leaves for a hive and when it comes back. false shows neither tip. The sounds, the Slimed Beehive and the dance are not changed. |

### Medic Slime

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `BiteHeal` | 20 | Health one bite heals. |
| `BiteSteps` | 3 | One bite takes the first grown size's full health (`HealthPerSizeStage`) divided by this number off the Medic, at least 1. A bite never kills it. |
| `GoesToHurtPlayers` | true | A grown or too-big Medic outside goes to a badly hurt player outside the facility, by super jump when the player is far, lands beside them (not on top) and waits. The player still presses E for a bite. False keeps the old behaviour (the Medic stays where it is). |
| `ComesInsideForHurtPlayers` | true | A door-size Medic outside or on the ship goes into the facility for a badly hurt player inside. It takes the entrance nearest the player by route (main entrance or fire exit), by super jump in stages when the door is far, then walks to the player and heals as it does outside (the player presses E). The nearest free Medic goes. A second goes only if the first gives up or dies, or for a second hurt player. It gives up when the player is healed, dead or outside, or when it finds no route, and it logs why. After the heal it goes home by the same door, unless another hurt player is inside. A too-big Medic does not come in: it waits beside the entrance nearest the player, so a player who comes out is healed at once. False keeps the Medic out of the facility. |
| `HurtPlayerHealth` | 50 | A player below this health (1 to 99) counts as badly hurt. New default: the owner gave no level, so 50 (below half) was chosen. |
| `HurtPlayerRangeMeters` | 350 | A grown Medic goes to a player within this nav route, or within super jump range in a straight line. |
| `HurtPlayerRangeMetersTooBig` | 500 | The same range for a too-big Medic. |
| `StayBesideSeconds` | 30 | Seconds the Medic waits beside the player for a bite before it goes back. It also goes back when the player is at or above `HurtPlayerHealth`, dead, or the Medic is too small to bite. A player who goes inside ends an outdoor visit (see `ComesInsideForHurtPlayers`). One Medic goes to one player. |
| `SlimesEatGiantMedic` | true | A hurt slime with nothing else to do eats from a too-big Medic. False turns it off. |
| `SlimeBiteHeal` | 3 | Health a slime gains per bite of a giant Medic. A slime also goes for a bite only when it misses at least this much health or is below half health. |
| `SlimeBiteGapSeconds` | 8 | Seconds between two bites of one slime. |
| `SlimeBiteOrbitMeters` | 40 | On the chain and in orbit a hurt slime within this distance eats from where it is. |

### Lantern Slime

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `GoesInside` | true | A grown one goes into the facility. Never on the Company moon. |
| `BabyLightLumen` / `GrownLightLumen` | 300 / 12000 | Light strength (lumen) at baby and grown size. |
| `BabyLightMeters` / `GrownLightMeters` | 6 / 30 | Light range in metres at baby and grown size. |
| `LightMultiplierPerSizeStage` | 1,1.4,1.4,1.4 | Scales the grown lumen and range per size stage. |
| `ShipLightFactor` | 0.1 | Factor on the light on the ship (inside, deck, held aboard) and in orbit. |
| `DaylightFactor` | 0.1 | Factor on the light outside in daylight. It rises to 1 as the day goes dark. |
| `GlowStrength` | 0.5 | Body glow, 0 to 1. Recessed eyes glow faintly in amber. |
| `GiantBeacon` | true | A too-big Lantern on a moon sends a thin beam straight up. |
| `GiantSearchlight` | true | A too-big Lantern's searchlight locks on the outdoor monster closest to the ship, as a thin line from gold to red with a pulsing red spot on the monster (`SearchlightBrightness`). With several Lanterns only the biggest runs one. Monsters in `CreaturesNotHostileToPlayers` are skipped. No radar marking. Log: `Lantern searchlight: locks on <monster> at <d> m from the ship`. |
| `GiantDoorGlow` | true | A warm light at the ship door and outside the main entrance and each fire exit. Log: `Lantern door glow: n doors`. |
| `SearchlightMeters` | 60 | Reach of the searchlight from the ship. Each size stage above the first too-big stage adds half. |
| `SearchlightIgnore` | (empty) | More monster names the searchlight skips. |
| `SearchlightBrightness` | 0.25 | Brightness of the searchlight line and its red landing spot, 0 to 1. 1 is the old strength. 0 hides the line. |

Light by place: the Lantern's light is full in the facility. On the ship, and for a too-big Lantern floating in orbit, it is `ShipLightFactor`. Outside it is `DaylightFactor` by day and rises to full at night (dusk runs 17:00 to 20:00 on the game clock; eclipse, storm, fog, flood, rain and dust darken the sky by their own amounts). The host works the factor out from the synced clock and weather, not from the sun light (the game dims that for a player who is inside), so every player sees the same level. The light fades over about 1.5 s. The beacon, searchlight and door glows follow the outdoor rule: dim by day, brightest at night, in fog and in an eclipse. The roof light casts no shadows, so at night it can still light the ship's inside.

### Scout Slime

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `GoesInside` | true | A grown one goes in by a fire exit (the main entrance when the moon has none). Never on the Company moon. |
| `WaitSeconds` | 30 | Seconds it waits at the main entrance before it walks the route again. |
| `HopPauseSeconds` | 0.5 | Rest between hops on its route. |
| `SpeedMultiplierPerSizeStage` | 1,1.4,1.4,1.4 | The rest between hops is `HopPauseSeconds` divided by this, per size stage. |
| `ScanRange` | 40 | Scan range in metres. Other slimes use the normal range. |
| `ChirpOnShip` | false | When true, a grown Scout chirps on every hop, also aboard the ship. Default: it chirps only off the ship and in the facility. |
| `TrailMoteSeconds` | 20 | How long one mote of a too-big Scout's scent trail lives. Doubled above the first too-big stage. |
| `TrailSpacingMeters` | 4 | Metres between trail motes along the route. |

### Porter Slime

A grown Porter carries the crew's things to the ship. It carries only items a player has held before (the game's "has been held" flag) or items that came from the dropship. It brings Slime Eggs to the ship floor after a dropship delivery or a player drop outside. It never takes untouched scrap, beehives, bodies, slimes or an item that someone holds.

- **Scrap run.** When held-before scrap lies within `PickupMeters` (default 8) of the main entrance outside, the slime hops there, takes up to `CarryCountPerSizeStage` items (default `2,3,5,8`, one number per size stage), carries them to the ship and drops them inside by the door. The ship counts them as it counts scrap that a player sets down there.
- **Delivery run.** When the dropship has landed and opened, it does the same with the delivered items.
- **Dropship and surface items.** A Porter opens a dropship that nobody has opened, the way a player does. It sets off when the dropship is announced and waits beside the landing place. It opens after `DropshipOpenDelaySeconds` (default 5 s; `GiantsOpenDropship` false turns it off). It must be within about 4 m of the dropship, and it does not need a line to the lever. The Porter with the best arrival time goes first. A second Porter goes too when the first is late, stuck for 4 s or fails; only one opens it. The stay time is read from the game's code (30 s only as a logged fallback). A too-big Porter leaps; a grown one walks, or launches when the walk would be late. It opens the dropship the moment it is in reach, also mid-hop. Every Porter also takes items a player dropped outdoors, once an item has lain still for `PlayerDropWaitSeconds` (default 30 s) with no player within `PlayerDropClearMeters` (default 10 m). It never takes an item in the ship, in the facility, on the Company counter, held or in a cart. On the Company moon it takes no player-dropped items. Log lines: `<id> goes to the dropship: walk|leap|launch, ETA <e> s, time left <t> s`, `dropship left unopened: <reason>`, `Dropships this landing: ...`, `opened the dropship`, `cannot open the dropship: <reason>`, and `picked up <item> from the dropship|a Porter|a player`.
- **Too big.** It carries more. It cannot enter, so it stands in front of the ship doorway and spits the items through it, one every 0.4 s, with the spit sound and a short arc. Each lands on clear floor inside, counts as in the ship (scrap value collected) and shows the same on every client. If the door is shut or the doorway is blocked, it leaves the item on the deck beside the doorway and logs why (`left <item> on the deck (<reason>)`). Either way the item is finished for this landing: no Porter takes it again. A cart is left on the deck by the doorway. At take-off or a recall, what it still carries goes onto ship floor inside the doorway. Too big is by growth stage, so a hurt giant that shrank still spits. Door-size Porters walk in and drop inside, as before.
- **RandomDelivery (Solon).** A trap there is a Turret or Landmine that comes with a delivery. A too-big Porter eats it safely, with a muffled bang and the hurt face, and takes no damage. A trap holds no item, so nothing is spat out. A grown Porter refuses a trapped delivery and shows the scared face next to it, which warns the crew. While a delivered turret is live (not held, not eaten), a grown Porter also stays out of its range and fetches the items once it is held or eaten. Every Porter (and a Forager or Scavenger on a job) also keeps out of a live delivered landmine's blast range; a too-big Porter waits outside it while it deploys, eats it first, then fetches the items. A mine that already went off is left as it is.
- **Shopping Cart (WhiteSpike).** If a cart lies within `PickupMeters` of the pile, the slime loads items into it, up to the cart's own limits (and 30 items), then pushes the cart to the ship.
- **Monsters.** Only a monster that can hurt this Porter at its size interrupts a run, and only inside the turn-back distance. A creature on `CreaturesNotHostileToPlayers`, a monster with no attack of its own and a dead monster do not. An interrupted Porter keeps its load, backs off, waits and goes on when the route is clear, like the other trip slimes (`RetryAfterSeconds`, `RetryMax`). If it gives up, it carries the load home. It drops the load only when it is hit (the items go back on the pile and it takes them again), on a recall, a shut door, a time-out, death, capture or despawn.
- **Two Porters.** Each Porter claims only what it can carry, so two Porters share a pile. Any slime aboard with a goal outside and no walk route leaves the ship by door launch (same arc as the landing launch), and so does one that cannot walk out for 12 s; a Porter that delivered and sees more dropship items goes straight out again, and a run that cannot leave ends with `run ended (cannot leave the ship: <reason>)`. The time limit of a run grows with the route (30 s plus 4 s per metre, 150 to 600 s).
- **Start and log lines.** An item that came from the dropship counts even when the game's facility flag is set on it, unless a player held it. An aboard Porter with the door open starts a run when delivered items are noted, by launch when it has no walk route. An old turn-back or give-up does not block it once the slime is home, and a new delivery clears it. With `BraveOnJobs` only a monster that is after the Porter blocks the start. With `DebugLogging`, a Porter that has a pile and does not start logs `cannot start a run (...): <reason>` once per reason per landing. When items are noted but the pile is empty it logs `noted <n> item(s), pile empty: <item> (<why>), ...` (held, in the ship, claimed, in the facility and so on). With RandomDelivery it logs `landmine <d> m from the pile` once per landing. When a dropship opens, every item gets a `Porter pile: <item> - in the pile` or `- not carried: <reason>` line (and `waits: carry limit <n>` for one cut by the carry limit). A Porter never carries: an item that is held, held by a monster, in a pocket, deactivated, in the ship, on the Company counter, in the facility (unless fresh from the dropship), a body, a slime, a Hive or Slimed Beehive, the Shopping Cart, anything a slime already finished this landing, and, for a player's drop, anything never held; a parent link or container does not refuse a fresh delivery nobody has held. Launch leaves log `Slime leaves by launch (no walk route): <kind>` or `(stuck leaving, <refusal>)`. The Porter shows in the `Jobs this landing` line, with 0 started when no run began.

Both other mods are soft dependencies. This mod loads and works without them.
### Scavenger Slime

Needs the mod Sell Bodies (soft dependency: without it the kind is off and nothing fails). It is a solid grey-green body bag with a darker band, a pale zipper down the brow and a cream toe tag on a string. It no longer shows bones inside.

A grown Scavenger hauls. While the ship is landed, when a Sell Bodies monster body or a Dead Slime (the item a slime of this mod leaves when it dies) lies outside within `HaulRangeMeters` of the ship (`HaulRangeMetersTooBig` for a too-big one), the slime hops to it, takes it in and carries it back to the ship floor by the door. Monster bodies come before Dead Slimes, the nearest first. A Dead Slime that a player put down again is still taken, unless it lies in the ship. When nothing waits outside and `EntersFacility` is true, a grown Scavenger goes in through the main entrance (or a fire exit when that route is shorter), walks to a monster body or Dead Slime inside, and carries it out to the ship floor by the door. It uses the same indoor movement as the Lantern and Scout. It takes one body per trip, and only when the walk from the door is at most `FacilityHaulMeters`. If it flees it drops the body where it is and may come back for it. If it dies the body stays there. On the leave warning it drops the body and comes home. It turns back for live monsters, as other slimes do. If it flees or dies it drops the body where it is. The body stays a normal body: players can grab it and sell it.

The Scavenger checks where the body lies when a crewmate dies and again before it sets out. The game can clear the player's facility flag at death. The log gives the side, the position used and who can take the load. If an outside route fails, the slime checks the body again before it tries a jump.

Hung to Dry can leave a body at the cocoon. The slime uses the last known cocoon position until the body appears. It can carry a normal body or a stand-in that the game lets it take. If there is nothing to take after the spawn delay, the log says why and the slime stays put. Hung to Dry is optional.

A free too-big Scavenger gets first choice. If none can reach inside, a grown one with `EntersFacility` on takes the shortest available route to the crewmate. It checks the main entrance and fire exits. The indoor walk must fit `FacilityHaulMeters`. It carries the body and nearby dropped items out through an exit.

A too-big Scavenger brings back the fallen. When a crewmate dies outside, the slime leaves the deck, takes the body and carries it to the deck. When a crewmate dies inside the facility, it hops to the main entrance and waits at the door. It reaches in with a long tendril for `ReachSeconds`, then carries the body and the items back. It stands in front of the ship doorway and spits the body and the items through it onto the ship floor, one every 0.4 s (a crewmate body gets no arc). With the door shut or the doorway blocked, it leaves them on the deck beside the doorway. If the ship takes off while it still carries a load, the load goes on ship floor inside the doorway. Delivered cargo is never fetched again that landing. A door-size Scavenger walks in and drops its load inside. The log names the load, for example `took 1 monster body, 0 items`. If the game has no body (for example it was eaten), it makes the trip only for items the crewmate held. It works on one crewmate at a time, the oldest death first. If the ship takes off, the slime is pulled back with its load. If it is killed on the way, it drops the load. With no route to the main entrance it stays on the deck. The host decides. With `DebugLogging` on, each trip is logged.

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `HaulRangeMeters` | 350 | A grown one hauls a monster body or Dead Slime that lies outside within this many metres of the ship. |
| `HaulRangeMetersTooBig` | 500 | The same range for a too-big Scavenger (5 to 2000). |
| `EntersFacility` | true | With nothing outside, a grown one goes into the facility for a body. false keeps it outside. A too-big one never goes in. |
| `FacilityHaulMeters` | 120 | The longest walking route from the door to a body inside that a grown one will take on. |
| `ReachSeconds` | 20 | How long a too-big one reaches into the facility for a body. |

Lore (terminal word `scavenger`): "A grey-green body bag with a zipper and a toe tag on a string."

### Casino Slime

Needs the mod Lethal Casino, with or without Lethal Casino Plus (soft dependency: without it the kind is off and nothing fails). It wears a little black tuxedo with a white shirt, two gold studs and a gold-edged black bow tie. White diamonds run along its deep-red sides and back just above the jacket. A gold band circles its black top hat.

A grown Casino Slime loves a loser. When you feed it an item worth 0, it takes a random amount of food instead, from `WorthlessFeedRangePerSizeStage` for its size stage. A busted item from a lost casino bet is worth 0, and so is any scrap worth 0 on any moon. The feed tip shows "I'm feeling lucky! (feed): Hold [E]". A store tool is refused. The food bonus does not change a lucky amount. With `LuckyFeedPaysChips` on (default), a lucky feed rolls twice: the amount, then a split of 0 to the amount chips, each number equally likely. The chip part comes out as a Lethal Casino Chips bag worth that part, spat toward you and landing on a visible floor within 2 m of you. The rest feeds the slime. Quick repeats add to the last bag this slime spat (under 10 s old, within 3 m). The slime dances and plays the spit sound; no tip shows. The bag needs Lethal Casino's Chips item. Without it, or with the setting off, the whole amount feeds the slime. The slime does not remember what the item was worth before a bet. Items on `NeverEatNames` are still refused. Only a grown slime does this. A baby eats a worthless item for 0.

A Casino Slime eats keys when `EatsKeys` is on (default). A key is worth 0, so it is a lucky feed. Other kinds still refuse keys. Turn `EatsKeys` off and Casino Slimes refuse keys too.

A too-big Casino Slime spits out lucky chips. Each time the ship lands on the Company moon, it spits out one bag of the casino's own Chips beside it, with a random value from `ChipValueRangePerSizeStage`. A range of 0-0 spits nothing, so only the two too-big stages pay by default. All players see it, and it plays the happy dance. The chips are plain scrap, so the desk buys them and the casino takes them like chips from the ATM. They vanish at value 0, as ATM chips do. If the game cannot find the casino's Chips item, the mod logs one warning and spits a plain scrap "Lucky Chip" with the same value instead. The host decides the random values. With `DebugLogging` on, each lucky feed and each chip is logged. Chips do not save over a reload, the same as chips from the ATM. The Lucky Chip does save.

A Casino Slime visits the casino and reacts to the games. The casino building exists only on the Company moon. There, a door-size Casino Slime goes to it when a player walks to the casino, or by itself after 30 to 60 seconds when no player does (`VisitCasino`). It uses the normal travel rules: it flies off the ship, hops, turns back for monsters, and waits and tries again. Inside, it stands behind the player's shoulder about `WatchDistance` away (at least 1.5 m from the player and 0.5 m from the machine, never in the player's view of it), and faces the game. It stays with that player after the result and tours only when nobody plays. When the player goes to another game, the slime follows. It goes in soon after landing and stays until take-off, with or without a player inside. It does not leave when the players leave and does not flee out; if it is pushed or carried out, it goes straight back in. It goes home at take-off. If it finds no way in after three failed hops, it waits at the entrance like a too-big one. A too-big Casino Slime does not fit: it waits by the casino entrance and reacts from there to a player inside within `WatchMeters`. The casino has no door transform in its code, so the entrance is the point just outside the building on the side nearest the ship. A baby Casino Slime is an item: it reacts when it lies or is held within range of a game.

When a player wins, the slime cheers: a happy face, a bouncing dance and a short bright chime. The reaction grows with the win, by payout against bet: a small win (a short dance and a two-note chime), a big win (3 times the bet or more: a longer dance and a three-note chime), and a jackpot (10 times the bet or more, or the game's own jackpot: the full 6 second dance and an arpeggio). When a player loses, the slime flinches and shows the scared face for 3 seconds; a big loss (100 or more lost) lasts 6 seconds. While a game runs, the slime leans in and watches with wide round eyes. A tie or refund gets no reaction. It reacts to the nearest game that is played within `WatchMeters`, and only when `ReactToGames` is on. The host reads the game and decides, so every player sees the same reaction; several slimes react together, each with a small random delay (up to 0.4 s). Lethal Casino games: Slot Machine, Blackjack, Roulette and The Wheel. Lethal Casino Plus (when installed): Mines, Crash, HiLo, Towers, Plinko, Dice, Coin Flip, Death Roulette, Fortune Wheel, Key Master, Cyclone, Claw, Coin Pusher, Stacker and Dance. Jukebox, TV and the purchase machines (ATM, beer, cigars) have no win or loss, so the slime only stands near them. Both mods are optional and read by reflection. If a mod update renames something the mod needs, the log says once which game and member was missing; that game is still watched, but the slime does not react to it. With `DebugLogging` on, the first event of each game is logged.

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `WorthlessFeedRangePerSizeStage` | `10-40,20-60,30-80,40-100` | The random amount for an item worth 0, as min-max per size stage. A bad entry uses the default for its stage. |
| `ChipValueRangePerSizeStage` | `0-0,0-0,50-150,100-300` | The value of the chips a too-big one spits out at the Company, as min-max per size stage. |
| `EatsKeys` | true | A Casino Slime eats keys. Other kinds still refuse them. |
| `LuckyFeedPaysChips` | true | A lucky feed pays part of its amount as a casino Chips bag near you. Needs the Lethal Casino Chips item. `false` keeps all of it as food. |
| `VisitCasino` | true | On the Company moon a grown Casino Slime goes to the casino (Lethal Casino) and stands near the game a player uses. |
| `ReactToGames` | true | A Casino Slime cheers a win, flinches at a loss and watches a game that runs. A baby reacts too. |
| `WatchDistance` | 2.5 | How far from the player a watching Casino Slime stands, in metres (the middle of a 1 m ring). It stays out of the player's view of the game; in a tight room it stands up to 5 m away. Range 2 to 5. |
| `WatchMeters` | 10 | How far from a game a Casino Slime reacts to it. It reacts to the nearest game that is played. Range 2 to 40. |

Lore (terminal word `casino`): "A deep-red high roller in a little black tux and bow tie. White diamonds sit above the jacket. A gold band circles its black top hat."
### Distraction Slime

While the ship is landed with the door open, a Distraction Slime watches for any monster except those on `NeverDistracts` (empty by default, same name matching) and the creatures on `[Danger] CreaturesNotHostileToPlayers`, which are never drawn. A draw starts when a monster outside starts a chase on a player (its `targetPlayer` or chase state), or comes within a start distance of a player: 6 s of its own walking, at least 12 m and at most `NoticeMeters`. A calm monster far from every player does not start a draw. **Reach:** `[Distraction Slime] NoticeMeters` (default 40) is how far the slime covers, measured slime to monster in 3D; the release is 1.5 times this. There is no second `ReachMeters` key. A chase that starts with no Distraction Slime within the reach logs `Distraction Slime: too far to help (<d> m)`, once per chase. For every draw the log says, 3 s later, `Distraction Slime: <monster> takes the slime as target` or `Distraction Slime: <monster> keeps <player>: <reason>` (`its own path` when it had no player target), for vanilla and modded monsters. When a draw starts, the slime leaves the ship and makes a bubbling call (full within 6 m, gone by 35 m). The eyeless dog hears the noise. The forest giant is sent to the noise when it has no player target. The slime hops away from the crew and the ship, and the monster follows for as long as the slime lives. A hop never goes toward a player, never lands within 12 m of one, and never makes the monster pass a player. With no safe hop the slime stays put. For a monster draw, the call and the lure noise only go out while the slime is at least 12 m from every player and the ship, and the monster's way to it passes no player; otherwise the slime stays quiet. It does not run to the ship. A monster that already chases a player switches to the slime when the slime is within `NoticeMeters` of it and the safety rules above hold; the slime prefers such a monster over a calm one. A monster whose own AI keeps overriding the pull is logged once by name. **Too-big decoys and the dance.** A too-big Distraction Slime cannot be killed, so it draws monsters under the same rules (`NeverDistracts`, `CreaturesNotHostileToPlayers`, same side, range). A monster hurts it only with its own attack. While a slime tries to distract a monster it dances (squash, stretch and wiggle, a little faster and bigger than the happy dance) for every player. A grown one dances between hops and while it holds, and still hops away as fast as before. `[Distraction Slime] DanceWhileDistracting` (default true) turns it off. **Beam.** A thin cyan beam runs from the slime to the monster it holds and to each turret it has switched off (up to 4, nearest first). It pulses with the bubbling call and stops at a wall. It fades over 0.3 s when it ends. `[Distraction Slime] ShowBeam` (default true) turns it off.
**Far chases (super jump).** A too-big slime also goes to a monster that menaces a player at any distance within its reach: a baboon hawk within 15 m of a player when two or more hawks are within 15 m of each other or it is focused on that player, and a Kidnapper fox staring at a player within 15 m. A monster that attacks a player beats a firing turret and uses the urgent charge. A grown or too-big Distraction Slime also answers a monster that **chases a player** beyond `NoticeMeters`, up to `JumpReachMeters` (350 m; `JumpReachMetersTooBig`, 500 m, for a too-big one; never farther than the super jump range). It super jumps (reason `distract <monster>`) to its distraction distance from the monster: out of the monster's reach, on the far side from the chased player, not between them, and not within 12 m of a player or the ship. With no jump it walks to that spot. Once within `NoticeMeters` it pulls the monster and dances as before. A calm monster beyond `NoticeMeters` is still skipped. New keys: `JumpReachMeters` (350), `JumpReachMetersTooBig` (500).


**Turrets.** A grown Distraction Slime holds every active turret in range switched off while it is in range (`[Distraction Slime] DisablesTurrets`, default true). A too-big slime does this outside the facility with `TurretDisableRangeTooBig` (default 20 m); a door-size one does it inside with `TurretDisableRange` (default 8 m). Range is 3D. One slime holds every turret in range, for example both turrets from one dropship. The host uses the game's own switch, `Turret.ToggleTurretEnabled(false)`, the call a terminal code makes, so FairAI and other mods see `turretActive == false`. When the last slime leaves range or dies, the turret switches back on with `ToggleTurretEnabled(true)` after `TurretReenableSeconds` (default 3), unless a terminal cooldown is still running (the game then switches it on). Every peer ignores a vanilla switch-on while the hold lasts, so a terminal toggle does not flicker against it. The slime goes for the threat closest to the player closest to itself: the nearest active turret or the monster it may draw. It stays 2.5 m or more from the turret, inside the range and outside the turret's line of fire, and dances there. Turrets near each other (closer than twice the range less 3 m) are held from one spot inside every range. A monster that threatens nobody does not pull the slime off a turret that fired in the last 30 s; a monster that chases a player or stands near a working slime does, and the slime goes back after the lure. Two too-big slimes split the turrets and monsters, and a turret that shoots a slime calls the nearest free one. Turrets keep targeting slimes that no aura protects. **Inside.** A door-size Distraction Slime with no outdoor monster to draw walks in by the main entrance while a crew member is inside, follows the same rule among the inside players, turrets and monsters, and walks out when nobody has been inside for 5 s, at recall, or when the ship leaves. Too-big slimes stay near the ship.

**Gorillas (Lethal Gorilla, optional).** A gorilla always has a player target near players and ignores the lure noise (it only hears noise within 3 m of a player), so the slime cannot lure it the usual way. Instead the slime puts the gorilla into the mod's own enemy-fight state (`EnemyAggro`) with the slime as target, at the moment the slime would send its lure, so the same distance, noise and crew-safety rules decide. A gorilla that already chases a player is drawn the same way. A pack is one threat: each other gorilla within the mod's pack alert range (55 m) that passes the same rules and the name lists (`NeverDistracts`, `CreaturesNotHostileToPlayers`) follows the slime; one that cannot (holding a player, in a tree hop, tamed) keeps its own AI. The slime keeps the gorilla's anger up each second while it leads. The slime still makes its bubbling call. The gorilla attacks with its own grab: the mod adds no hold or knock-back for it, and the slime's health and safety rules do not change (a too-big slime ignores monster hits as before). The log shows `Distraction Slime: draws <name>, pack of n`, `<name>: gorilla takes the slime as target` and `<name>: target not settable: <why>`, once per gorilla per draw. Without Lethal Gorilla nothing changes; one startup line says whether gorilla targeting is on. Unproven until a play test.

**Raptors (JPOGRaptor, optional).** The raptor targets players only (`targetPlayer`) and has no monster target and no noise hearing, so the lure noise does nothing. In its chase state it resets its destination to the player on every AI tick, so a pulled destination always loses. The one way in is its own help-call mode in state 0 (searching): it skips the player search and walks to a noise spot. The slime puts the raptor into that mode with the slime's position as the spot, by reflection, at the same lure gate and under the same safety rules, and refreshes it each second. A chasing raptor is switched to state 0 first. A raptor that is pouncing cannot be steered (logged as `target not settable: pouncing`); it is steered again after the pounce. The raptor bites the slime with its own attack; the slime's health and safety rules do not change. One startup line says whether this is on. Unproven until a play test. The JPOG T-rex and Stegosaurus are not handled. Each raptor AI tick, a prefix on the raptor's own `DoAIInterval` puts a raptor held by a slime back into its help-call mode on the slime, from stalking, chasing or answering a call. Only a pounce in progress cannot be steered. When the lure ends, the raptor goes back to its own behavior. The debug log names the raptor's state and the reason when it keeps its own path.

**Monsters the slime cannot redirect.** A monster with no nav agent (logged once by name: `cannot redirect '<name>': it has no active nav agent`), and a raptor while it pounces. A monster whose own AI keeps replacing the destination is logged once by name and listed in the log as `keeps <player>: its own AI keeps replacing the destination`. It may still go to the lure noise.

A grown one takes damage as other slimes do, and can die (it leaves a Dead Slime). A too-big one cannot be killed by a monster it draws. A dog bites and holds it in its mouth, and a forest giant picks it up; a monster with no mouth or hand knocks it back. After a few seconds the monster puts it down, and it shows the hurt face. It cannot be grabbed again for 3 s. If a monster has no mouth or hand to hold it with, the slime is knocked a few metres away instead. Other monsters hurt it as normal at any size. With `DebugLogging` on, each draw (monster, distance, size, whom it chased) and each release is logged. Old config: `Distracts` is retired; it loads without error and its value is not used.

### Rescue Slime

Needs the mod Hung to Dry (soft dependency: without it the kind is off and nothing fails to load). The mod uses only Hung to Dry's public API.

A grown Rescue Slime watches for a player who is wrapped or hanging within `RescueRangeMeters` (350 m; 500 m for a too-big one, `RescueRangeMetersTooBig`). A player inside super jump range in a straight line counts as in reach too, even when the nav route is longer. The slime super jumps (reason `rescue <player>`) to land beside the cocoon, never on it. A grown slime aboard with no walk out leaves by the door launch. A grown slime turns back from a Trapdoor Spider that guards a buried player, faces the cocoon and shows a sad face; a too-big slime goes and eats it. The log says once per change why each Rescue Slime goes or does not (`Rescue Slime (grown) ...`), and one line when none goes. When there is a route, it hops to the player and cuts them down after `RescueSeconds` beside them. It works outside and on the ship. It goes into the facility only when `GoesInside` is true, by the main entrance, as a Lantern does. It never walks toward a spider that is nearer than its turn-back distance, and it follows the normal scared and hurt rules. It skips a player a live spider is carrying, a dormant cocoon and a player held by a tarantula.

**Snare Flea inside.** When a Snare Flea is on a player inside the facility and no slime inside can come (`SnareFleaComeMeters`), the nearest free grown Rescue Slime outside or on the ship goes in (`ComesInsideForSnareFlea`, true). It picks the entrance with the shortest route inside to the player (main entrance or a fire exit; the outside leg must be within `RescueRangeMeters`), super jumps to it with the fast player-in-need charge (in stages when far, as the Scouts do), goes through, walks to the player, and the auto rescue (`SnareFleaAutoRescueSeconds`) eats the flea. The nearest slime goes alone; a second goes only if the first gives up or dies. A too-big Rescue Slime does not go in and does not wait at the door. It gives up when the flea lets go or dies, the player dies or leaves the facility, or it makes no progress, then walks out or goes back to its work. Only the Snare Flea: a Tulip Snake clings outdoors. It does not need `SnareFleaComeMeters` or `GoesInside`, and does not check Hung to Dry: a saved Rescue Slime that stays without it also goes. With `DebugLogging` each stage logs `Rescue Slime trip for the Snare Flea on <player>: sets off / at the door / inside / at the player / ate the flea / gave up: <reason>`, or `no slime goes in: <reason>`.

A too-big Rescue Slime eats a spider. A spider on the `EatsMonsters` list that attacks it, or comes within `EatRangeMeters`, is pulled into the slime and shrinks, and every player sees it. Then the slime digests for `DigestSeconds` and cannot eat again. It can be hurt as normal while it digests. When it is done, it spits out a Silk Bundle: sellable scrap worth a value in `SilkBundleValueRange`. `EatsMonsters` uses the same name matching as `CreaturesNotHostileToPlayers`.

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `GoesInside` | true | A grown one goes into the facility to cut down a player there. Never on the Company moon. |
| `ComesInsideForSnareFlea` | true | A grown one goes in for a Snare Flea on a player inside when no slime inside can come. |
| `RescueRangeMeters` | 350 | A wrapped or hanging player this close is a target for a grown one. The length is the nav route, or the straight line when there is no nav path. |
| `RescueRangeMetersTooBig` | 500 | The same range for a too-big one. A too-big one goes to a player outside and eats the guard spider. |
| `RescueSeconds` | 8 | Seconds beside the player before the cut. |
| `EatRangeMeters` | 4 | A too-big one eats a listed spider this close. |
| `DigestSeconds` | 120 | Seconds it cannot eat after a meal. Then it spits the Silk Bundle. |
| `SilkBundleValueRange` | `40-90` | Scrap value of a Silk Bundle, as min-max. |
| `EatsMonsters` | Bunker Spider and the Hung to Dry spiders | Comma-separated monster names it eats. |

### Forager Slime

Needs no other mod. A tan wicker basket: a woven pattern, a darker rim, an arched handle over the top, and three berries and a leaf at the top front. The body is solid. It is not the mint-green Scout.

It gathers the loose items on the surface that belong to neither the Porter (items a player held or the dropship brought) nor the Scavenger (bodies and Dead Slimes). A **forage item** is a grabbable item that lies outdoors, at rest (still for 2 s), within `ForageRangeMeters` of the ship, that no player has ever held, and that did not come from the dropship. That covers what slimes put on the ground (a too-big Cooking Slime's ingredients, dishes, and the drops of other kinds), scrap the moon spawned outdoors, items monsters dropped outside, and untouched Slime Eggs on the surface. It never takes bodies, Dead Slimes, items a player held or the dropship brought, items in the ship, on its floor or in the facility, held or pocketed items, items on the Company counter, in a container or on a parent, slimes, hives, Slimed Beehives or the Porter's cart.

- **Grown.** While the ship is landed, it goes to the nearest forage item, takes it in, carries it to the ship floor by the door and drops it there. One item per trip. It does not enter the facility.
- **Too big.** The same, within `ForageRangeMetersTooBig`, with `CarryCountPerSizeStage` items per trip. It stands in front of the ship doorway and spits each item through it, as a too-big Porter does. With the door shut or blocked it leaves them on the deck beside the doorway.
- **Claims and monsters.** It claims its item, so two Foragers do not go for the same one. An item in an active turret's fire (the turret's whole sweep at fire range, not only where it aims now) is left until the turret is off or gone. There is no time limit and no risk-taker. It turns back or goes around monsters as other slimes on a job do. If it flees, is hit or dies, it drops what it carries where it is. Too-big Foragers leave the orbit with the landing launch and come home at take-off like every other kind.

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `ForageRangeMeters` | 350 | How far from the ship a grown Forager looks (5 to 2000). |
| `ForageRangeMetersTooBig` | 500 | The same for a too-big Forager (5 to 2000). |
| `CarryCountPerSizeStage` | 1,1,3,6 | Items per trip, per size stage. Only the too-big slime carries more than one. |
| `NeverTakes` | `Beer, Chips, Pipe` | The only list of item names it ignores (exact name, case ignored). Default: the Lethal Casino's own items (bar mugs, ATM chips, Lucky Pipe). Add any item name. An empty list ignores nothing. |
| `IgnoreZeroValueItems` | true | It skips items worth 0 (tools and equipment such as flashlight, shovel, key, walkie-talkie). Slime-made items and Slime Eggs are still taken. |

With `[General] DebugLogging` on, the log shows `Forager Slime: <n> forage item(s) in range` once per landing (with the reasons any were left), `takes <item>, <d> m from the ship`, `brought <item> to the ship` and `dropped <item> (<reason>)`. The Forager takes only loose loot. It may enter the casino and take real loot there (scrap, a Gold bar prize, a dropped item). It skips an item on `NeverTakes`, an item worth 0 (when `IgnoreZeroValueItems` is on) and an untouched item that is not scrap and lies under a roof (outside the casino). Debug logging gives `skips <item>: <reason>.` once per item per landing. The Porter and the Casino Slime's chips are unchanged.

### Cooking Slime

Soft dependency on the mod "Farming and Cooking" by MelanieMelicious (and its base mod, Melanie Crafting Core). Without it, this kind is off, nothing fails to load and the mod needs no other change. The mod's code reads the other mod by reflection only.

A **grown** Cooking Slime is a living crockpot. Hold an ingredient and press E to feed it. Ingredients do not count as growth. It holds up to 4 and matches them with the Crockpot recipes of Farming and Cooking (for example 3 Vegetables make Vegetable Soup). When the items make a recipe it cooks for 10 seconds (it refuses more food), then spits out the real dish with the happy dance. Every player sees it. The dish is worth the ingredient values plus the recipe's bonus. If 4 items match no recipe, it gives them back with a short "no" sound and the sad face for about 4 seconds, with no happy dance. The scan text shows `cooking: no recipe` for that time. Every player sees and hears it. The cooking sound and the happy dance play only when a real dish comes out. The scan text shows what it holds, for example `cooking: 2 of 3`. Held ingredients are saved with the slime. Items that are not ingredients feed it as normal. Recipes that need tools are skipped. If the mod cannot read the recipes (the other mod changed), any 3 food ingredients make a random dish instead, with one warning in the log.

A **too-big** Cooking Slime forages: on each landing on a moon (not the Company moon) it spits out raw ingredients of random types, one every 4 seconds starting 5 seconds after landing, beside itself, with normal scrap values. Once per day and per slime.

| Key | Default | Meaning |
|---|---|---|
| `Weight` | 10 | Chance weight when an egg picks its kind. |
| `GrowthCost` | empty | Scrap value to feed before it grows. Empty uses `[Grown Slime] GrowthCost`. A whole number above 0 wins for this kind only. |
| `StageGrowthCosts` | empty | Extra scrap per size stage for this kind. Empty uses `[Grown Slime] StageGrowthCosts`. A list wins for this kind only and needs the same number of entries. |
| `ForageCountPerSizeStage` | 0,0,2,4 | Raw ingredients a too-big one brings back per landing, per size stage. |

With `[General] DebugLogging` on, the log shows recipes matched, dishes made and items foraged.

### Baby Slime

| Key | Default | Meaning |
|---|---|---|
| `HoardingBugNestChance` | `35` | Percent chance (0 to 100) of a baby slime in a hoarding bug's nest. The host rolls once per nest with the egg kind weights. 0 turns it off. |
| `BabySize` | `0.67` | Size of a baby slime as a factor of the old baby size (0.3 to 1.5). The look, grab box, prompt box, scan node, hat and hold pose follow it. `SizeVariation` applies on top. Grown slimes, ability ranges and item weight do not change. Applies to existing babies after a reload. |

### Grown Slime

| Key | Default | Meaning |
|---|---|---|
| `HealthPerSizeStage` | `4,6,9,12` | Health per size stage. One shovel hit does 1 damage. |
| `RegrowPerDay` | 0.5 | Part of its full health a hurt slime of any kind regains over one in-game day on a moon (0 to 1). 0 turns it off. Nothing regrows in orbit. |
| `GrowthCost` | 100 | Scrap value to feed before a slime grows, for every kind. A kind's own `GrowthCost` wins for that kind when it is not empty. |
| `StageGrowthCosts` | `200,200,400` | Extra scrap per size stage above the first grown size, for every kind. With `GrowthCost` 100 the totals are 100, 300, 500 and 900. A kind's own `StageGrowthCosts` wins for that kind when it is not empty. A grown slime keeps eating up to its top stage. |
| `SizePerSizeStage` | `2,3,4.5,6` | Size per stage, as a multiple of the base body radius: **0.40 m**, a baby at `BabySize` 1 (0.22 m mesh radius times a 1.8 boost). Body radius = 0.40 m x entry x the slime's own `SizeVariation`. The default `2,3,4.5,6` gives 0.79, 1.19, 1.78 and 2.38 m at variation 1. `BabySize` does not change them. The list must rise: a flat or falling entry is lifted (x1.25 per step) and a warning is logged. The door no longer changes the drawn size. |
| `DoorLimitStage` | `2` | From this stage up a slime is too big for the ship door. It looks sad only while it floats outside the ship (in orbit, or above the roof with no place to land), is excited on the way down, and is happy with a short dance when it lands on a moon, then shows its normal face (see `TooBigFloatInOrbit`) and roams on the ground near the ship while landed (see `TooBigRoamMetersPerSizeStage`). Stage 0 is the first grown size. -1 means never. |
| `TooBigFloatInOrbit` | `true` | While the ship is in orbit, a too-big slime floats in space on a ring around the ship, further out the bigger it is. A slime that grows too big inside the ship walks to the ship door (from upstairs it takes the stairs first), squashes narrow so it fits the doorway, slides through and pops back to full size outside, on every screen. If it cannot reach the door in 10 s, it fades out and fades back in just outside the door. From the door it drifts out along the door's normal and then round the ring to its slot, so it never passes through the floor, ceiling, walls or windows. Floating slimes keep apart, never pass through the ship and cannot be hurt. Each slot has its own height (see `OrbitHeightSpreadMeters`) and each slime its own bob phase and speed. They come down beside the ship at landing. When the ship starts to leave, slimes outside fly back in an arc to their float spot (never into the ship room), and follow the ship up. Scan reaches a floating slime; feeding does not, because the hull blocks the prompt. When false, a too-big slime rests on the deck in orbit. |
| `OrbitHeightSpreadMeters` | `10` | Each too-big slime's orbit sits up to this many metres above or below the ship's middle height, and the orbits use the whole range. Range 0 to 20; 0 puts every slime at one height. |
| `OrbitMinMeters` | `20` | Section `[Orbit]`. Inner edge of the band too-big slimes orbit in, metres from the ship's middle. Range 10 to 60. |
| `OrbitMaxMeters` | `85` | Section `[Orbit]`. Outer edge of the band. It does not grow with the slime count: slimes share tilted rings when the shells are full. Only a band too small for everyone grows, and the log says so. Range 30 to 200. |
| `OrbitTumble` | `true` | Section `[Orbit]`. A too-big slime on its orbit turns slowly on all three axes, each at its own pace. It eases in on reaching orbit and upright before it leaves. A view only. |
| `OrbitTumbleSpeed` | `1.0` | Section `[Orbit]`. Multiplies the tumble speed (one turn takes 10 to 40 s at 1). 0 keeps slimes upright. Range 0 to 3. |
| `BuildingClearanceMeters` | `1` | A too-big slime outside keeps its whole body this far (0 to 5 m) from buildings, walls and large props, also ones other mods add (the Lethal Casino). It lands, rests and roams only where it fits, and moves out within a few seconds if it overlaps one. |
| `TooBigChain` | `true` | Too-big slimes ride in a chain under the ship. When the ship starts to leave, each one outside flies at once to its place on a strand (never more than `ChainMaxPerStrand` slimes per strand, so strands = slimes / that, rounded up, and none hangs deeper than `ChainMaxDepthMeters`). Hinges are spread round the hull edge, away from the ship door and from each other; when the edge is full a second ring starts farther out. One strand hangs at the middle of the side farthest from the door. Near the ground the strands lie flat beside the hull; as the ship climbs they swing down and hang under it, swaying and trailing behind. A late slime flies up to 3 times faster; only a slime that even that cannot bring in 8 s is teleported to its place, and a log line says so. A too-big slime is never teleported into the ship at take-off. Once the ship is in orbit the links let go from the bottom, 1.2 s apart, and each slime drifts to its own orbit (own radius, height, direction, speed and tilt, kept apart from the others and from the hull; the same on every screen). A slime that grows too big in orbit joins the orbits after it leaves the ship. When the descent begins, there is no chain: every too-big slime launches from its orbit to its own landing spot (see `LaunchOnLanding`). The chain is a view only: the slimes count as with the ship the whole time. Needs `TooBigFloatInOrbit`. When false, they fly to a ring slot at take-off and launch in an arc at landing. One log line per take-off and landing gives slimes, strands, slimes per strand and the deepest centre. |
| `ChainMaxPerStrand` | `4` | 1 to 12. No strand of the chain holds more slimes than this. The slimes are shared evenly between strands, the biggest nearest the hull. |
| `ChainMaxDepthMeters` | `18` | 6 to 60. No slime in the chain hangs with its centre deeper than this below the hull. If big slimes would, a strand takes fewer and more strands are used. |
| `TooBigLandingMeters` | `40` | How far from the ship's hull a launched too-big slime may land at most, in metres (10 to 100). It lands at least `[Wander] LaunchMinMeters` from the hull. |
| `[Landing] TooBigLaunchMaxMeters` | `500` | 20 to 2000, never less than `TooBigLandingMeters`. When there is no room within `TooBigLandingMeters`, the search for landing spots widens in steps of 10 m, each retry (every 2 s) going farther than the last, up to this distance from the hull (cut to `SuperJumpMaxMetersTooBig` while super jump is on, and to the edge of the level's walkable ground), and then the spacing between slimes shrinks. At the limit it logs once and retries every 30 s. Spots are found on every side of the ship. A slime that still has no spot waits on a slow ring above the ship's roof until take-off. |

### Feeding

| Key | Default | Meaning |
|---|---|---|
| `AllowSlimedBeehive` | false | Lets slimes eat the Slimed Beehive. |
| `NeverEatNames` | `Apparatus, Shopping Cart, Belt bag, Utility Belt, Key` | Items whose name contains an entry are refused. |
| `TulipSnakeFoodMin` / `TulipSnakeFoodMax` | 25 / 40 | Food from a clinging Tulip Snake. Used only without Sell Bodies. |
| `SnareFleaFoodMin` / `SnareFleaFoodMax` | 45 / 70 | Food from a Snare Flea on the head. Used only without Sell Bodies. |
| `SnareFleaAutoRescueSeconds` | 2 | A slime in reach takes a Snare Flea off after this long. 0 turns it off. |
| `SnareFleaReachMeters` | 4 | How far a slime reaches for a Snare Flea, from its prompt box to the player's eye. |
| `SnareFleaComeMeters` | 60 | A free slime within this distance walks to a player with a Snare Flea. 0 turns it off. |

### Food

| Key | Default | Meaning |
|---|---|---|
| `Multiplier` | 2 | Food gives this many times its value as growth. 1 turns it off. |
| `FoodNames` | a long list of foods | Words that make an item food. See the config file. |
| `FoodTagsDawnLib` | `food` | DawnLib tags that make an item food. |
| `FoodTagsLethalLevelLoader` | `food` | LethalLevelLoader tags that make an item food. |
| `NotFoodNames` | `seed, fishing pole, hive frame, queen, beeswax, fertilizer, bait, candle, keg, pacifier` | Never food. Still can be fed, without the bonus. |

### Slimes

| Key | Default | What it does |
| --- | --- | --- |
| `DanceWithEmotes` | true | Slimes dance while the player they face does an emote (game emotes and TooManyEmotes). |

### Bounce

| Key | Default | Meaning |
|---|---|---|
| `BounceOnSlimes` | true | A player who falls onto the top of a grown or too-big slime bounces and takes no fall damage. False: no bounce, normal fall damage. |
| `BounceFactor` | 0.6 | Bounce speed as a share of the fall speed (times 0.9 for the smallest slime up to 1.1 for the largest). 0 to 1. |
| `BounceMinSpeed` | 8 | Smallest bounce speed in m/s (about 1 m of height). 0 to 20. |
| `BounceMaxSpeed` | 24 | Largest bounce speed in m/s, jump boost included (about 7.5 m of height; the landing stays free of fall damage). 5 to 40. |
| `JumpBoost` | 1.25 | Holding jump as you land multiplies the bounce speed by this. 1 to 2. |
| `BounceSoundVolume` | 0.8 | Volume of the soft boing (louder for a harder landing, full volume within 3 m, gone by 28 m). 0 to 1. 0 turns the sound off. |

### Super Jump

A grown or too-big slime has one big move for far trips: it squeezes down small and wide for a moment (`SuperJumpWindUpSeconds`), goes **boing** (a springy sound made in code, deep for a too-big slime and high for a small one, with a small puff of dust), then flies to its destination in one big arc (the squeeze lasts longer, and sinks deeper, for a longer jump), stretched on the way up and tumbling slowly. It lands with a squash and a wobble and a soft thud, then carries on. Every player sees and hears the same jump.

A slime uses it when its walk to the destination is longer than `SuperJumpMinMeters`, or the walk is blocked, or it has been stuck for 3 s, and a clear landing spot with a clear arc exists near the destination (ground it can stand on, room for its body, not in water, not on a roof, not under one, not inside a building, not in a turret's fire, not on a mine, not on another slime). Uses: out to an item or a body and back (Porter, Forager, Scavenger; the load comes along), to the dropship, to the main entrance or a fire exit, to a monster to distract (Distraction), to a player who needs help (Medic, Rescue). A Rescue Slime on the surface or the ship jumps to land beside a wrapped player and cuts them down; a Medic jumps to land beside a badly hurt player (`heal <player>`); a Distraction Slime jumps to its distraction distance from a chasing monster (`distract <monster>`). The launches off the ship (door launch, landing launch of a too-big slime, fly home, leave by launch, Bee Lover flights) and the Porter's leap to the dropship use the same move; the landing launch out of orbit has no wind-up and keeps its timing. Short hops (door shot, ladder jump, floor jump) stay as they are.

**Doors.** Lantern, Scout and Rescue Slimes jump to the entrance they use, and the Casino Slime on the Company moon jumps to the casino entrance. The slime lands 3 to 6 m in front of the door, never in the doorway, then hops the last metres. Slimes bound for one door take different landing spots (a spot a slime holds for up to 20 s is closed to the others), so they do not pile up. Slimes go through a door one at a time (1.2 s apart). A slime that leaves a door for the ship jumps home. With `DebugLogging` the log line names the reason and the door: `to door, main entrance`, `to door, fire exit 1`, `to door, casino entrance`, `home, from main entrance`.

No super jump inside the facility, for babies, or while a monster that attacks the slime is within reach. A slime waits `SuperJumpCooldownSeconds` between voluntary jumps (and at most two start in any second). When no spot or arc is found the slime walks as before; with `DebugLogging` on the log says why (`Slime super jump (<kind>, stage n): <reason>, from (...) to (...), x m, flight t s` and `Slime super jump refused (<kind>): <reason> (<tally>)`).

Carriers use the jump for their jobs: a Porter or Forager to a far loose item and home with it; a Porter to the dropship and (too big) to a delivered turret or mine; a Scavenger to a far body or Dead Slime outside and home with it; a Bee Lover to its beehive and home with the Slimed Beehive. The load comes along, one slime goes to a target, and no jump lands in a turret's fire. The log names the reason (`fetch`, `carry home`, `dropship`, `trap`, `hive`).

| Key | Default | Meaning |
|---|---|---|
| `SuperJumpEnabled` | true | False gives the old walking, the old plain launches and the teleports. |
| `SuperJumpMinMeters` | 25 | Walk length over which a slime jumps. 5 to 200. |
| `SuperJumpMaxMeters` | 350 | Farthest jump of a grown slime, in a straight line. 10 to 2000. |
| `SuperJumpMaxMetersTooBig` | 500 | Farthest jump of a too-big slime. 10 to 2000. |
| `BridgeMaxMeters` | 350 | Only for bridges. Maximum straight-line distance in metres, out or home. A too-big slime uses the larger of this and `SuperJumpMaxMetersTooBig`. 10 to 2000. |
| `SuperJumpCooldownSeconds` | 8 | Wait between two voluntary jumps of one slime (plus up to a quarter more). 0 to 120. |
| `SuperJumpWindUpSeconds` | 0.6 | Shortest squeeze before the boing: used at `SuperJumpMinMeters` and below, and for urgent jumps (fleeing, rescue, forced bridge jumps). 0 to 3. |
| `SuperJumpMaxWindUpSeconds` | 4 | Longest squeeze. Never exceeded. The squeeze rises in a straight line from the shortest to this at `SuperJumpFullChargeMeters` (or the kind's jump limit, if lower). 0 to 10. |
| `SuperJumpFullChargeMeters` | 300 | Distance of the longest squeeze. 10 to 2000. |

Flight time is `1.2 + 4.8 x (1 - e^(-m/120))` seconds for `m` metres (never over 6 s). The arc peak is 30% of the distance up to 100 m, then 5% more, to at most 60 m, and stays under any roof found above both ends of a jump over 100 m. The landing launch at descent and the take-off flight have no squeeze.
| `SuperJumpSoundVolume` | 0.8 | Volume of the boing and the thud. 0 to 1. |

### Visuals

| Key | Default | Meaning |
|---|---|---|
| `SizeVariation` | 20 | Percent each slime may differ from its stage size. 0 turns it off. |
| `EyeBrightness` | 0.45 | Eye brightness as a share of body brightness (0.1 to 0.8). The open mouth uses about 71% of this share. Applies to new textures with `EyeStyle = Recess`. Visual only. |
| `EyeDepth` | 1 | Scales the shadow, rim, lip and normal map (0 to 2). Zero gives a flat coloured eye. Applies to new textures with `EyeStyle = Recess`. Visual only. |
| `EyeStyle` | `Recess` | `Recess` paints the eyes and mouth as dents in the body: a deep shade of the body colour, darkest at the top, with a light lower lip and a normal map so the light shades the rim. `Flat` gives the old near-black shapes. Applies to slimes made after the change. Visual only. |
| `SlimeSquish` | true | Slimes squash and stretch when they bob and hop. Visual only. |
| `SqueezeMinDrawnWidth` | 0.65 | A squeezing slime (hop through an opening, exit door) is drawn no narrower than this share (0.3 to 1) of its width. Visual only. |
| `SqueezeMaxDrawnHeight` | 1.15 | A squeezing slime is drawn no taller than this factor (1 to 2) of its height; the rest of the volume goes along the direction of travel. Visual only. |
| `TooBigEjection` | `true` | A slime that grows too big inside the ship swells for about 1 s with a stretch creak, then is shot out of the ship along its own walking route: through the inner doorways of side rooms, down the stair opening from the upper floor, through the real exit opening (measured from the walk map and the door jambs, not from the door panels), then straight out and to its own landing point, with a loud cork pop. The body stays squeezed thin on the way and wobbles like jelly where it stops. Several slimes leave one after another (`LaunchStaggerSeconds`). A closed door is shown opening for the shot (a view only; the real door, its power and the rules are unchanged). A player in the path is pushed aside, not hurt. With no clear path it fades out and in with the pop. False: it walks to the door and squeezes out. |
| `ClassicLooks` | false | True shows the slime looks from before the owner's picks, for all kinds: the old colours, bands, strap, bones, leaves and chef hat. Visual only. Takes effect on slimes built after the change. |
| `DeathBurst` | true | A dying slime swells and bursts into goo with a splat sound. An explosive death bursts bigger. False plays the old shrink. Visual only. |
| `EatingAnimation` | true | A slime opens its mouth, the item flies in, it chews with a crunch. A too-big Rescue Slime lunges at a monster. A refused item gets a head shake. Visual only. False plays the old eat sound. |
| `ScoutMoteCloud` | true | A too-big Scout Slime on the ground has a slow cloud of scent motes around its body: faint without a scent trail, full with one. Visual only. |
| `RefuseSoundVolume` | 0.25 | Volume of the one soft note a slime makes when it shakes its head at a refused item (0.2 s, heard within about 8 m, gone by 15 m). 0 to 1. 0 turns the sound off, the shake still plays. |
| `SirenVolume` | 0.5 | Player volume for the Distraction Slime's bubbling call (`[Distraction Slime]`, 0 to 1). A lure or turret hold starts with a call and repeats it about every 5 s. Each 1.2 s call has 5 to 8 rising bubbles. The slime picks from 4 variations and skips the last one. Full within 6 m, gone by 35 m (50 m and a lower pitch for a too-big slime). The call uses the monster sound mixer group. At 0, monsters still hear the lure. With `DebugLogging`, each play logs `Distraction Slime: call, nearest player <d> m, variant <i>`. |
| `HurtSoundVolume` | 0.8 | Volume of the falling squeak a slime makes when it is hit and survives (0.25 s, 900 Hz for the smallest slime down to 500 Hz for the largest, starts 0.1 s after the hit, full volume within 3 m, gone by 25 m, played on the monster sound mixer group). One per slime per 0.5 s, and 3 at a time across all slimes. 0 to 1. 0 turns the sound off for players; monsters still hear a hurt slime (14 m). A killing hit plays the death burst instead. |

### Behaviour

| Key | Default | Meaning |
|---|---|---|
| `SlimesHop` | true | Slimes hop to new spots in the ship. |
| `IdleMinSeconds` | 6 | Shortest idle spell. |
| `IdleMaxSeconds` | 15 | Longest idle spell. |
| `HopsMin` | 2 | Fewest hops in a spell. |
| `HopsMax` | 5 | Most hops in a spell. |
| `HopLengthMultiplier` | 2 | Multiplies the length of every hop (range 0.5 to 4) for babies, grown and too-big slimes. Height and air time grow with it. A hop is shortened where there is no room. |
| `SqueezeMinOpening` | 0.33 | A slime squeezes through an opening (inner doorway, stair opening, gap between furniture, the ship's exit door, facility doorway) when the far side has room for its whole body and the opening is at least this share (0.2 to 1) of its width. The body squeezes and springs back, as at the exit door; in a tight opening the drawn body overlaps the frame. One slime squeezes through an opening at a time. Walls and closed doors are never passed; a too-big slime still cannot hop out of the exit door. 1 gives the old strict check. Floor jumps use the same rule. |
| `TravelPauseMultiplier` | 0.4 | Multiplies the pause between hops while a slime travels (range 0.1 to 1). Idle slimes keep `HopsMin`, `HopsMax` and the idle pauses. |

### Danger

| Key | Default | Meaning |
|---|---|---|
| `CreaturesNotHostileToPlayers` | `Manticoil, Docile Locust Bees, Tulip Snake, Jumping Spider, Crystal Ray, Stingray` | Creatures that do not attack players. The mod treats them as no threat wherever it needs to know that: a slime is not afraid of them, their attacks do no damage to slimes, a Distraction Slime never draws them, and the Lantern searchlight skips them. Same name matching as the game's enemy name, ignoring case. |
| `HoardingBugsStealBabies` | true | Hoarding bugs carry off baby slimes like scrap. |
| `MonsterHitDamage` | 3 | Damage of an Eyeless Dog bite, or of a monster attack that asks to kill a slime. Other attacks use their own force. |
| `FightBackMinStage` | 2 | Smallest size stage that hits back. |
| `ExplosionDamage` | 6 | Damage of one explosion (Old Bird missile, landmine, lightning, Boomba) on a grown or too-big slime in range. A baby is not hurt. 0 means never. |
| `FightBackDamage` | 1 | Damage of a slime hit. 0 means never. |
| `FightBackKinds` | `Equipment,BeeLover` | Kinds that may hit back. |
| `DeadSlimeValueShare` | 0.8 | Share of everything a grown slime was fed that its Dead Slime is worth (0 to 1). 0 leaves no item. |

### Wander

A door-size slime that grows inside the facility goes home. It walks to the nearest entrance on the indoor nav mesh, leaves by it (it reaches the inside door point and appears at the outside door point), then walks or flies to the ship. The wander range does not apply and it starts no job on the way. A stalled slime tries another route to the same door, then the other entrance. Only 60 s with no progress sends it to the ship by teleport (and the log says why). A slime within 5 m of an inside door uses the door instead. The log line is `Slime grown inside, going home (<kind>): via <main entrance | fire exit n>`.

| Key | Default | Meaning |
|---|---|---|
| `SlimesWander` | true | Grown slimes wander near the ship on a moon. |
| `JumpBetweenFloors` | true | Grown slimes change ship floors by a visible jump, down and up, when their route leads to the other floor. They land on clear map floor near where the route goes on, sized to their body, never on a player, a slime, furniture, a rail, the roof or outside the ship. Idle slimes mostly keep their floor (about one goal in six is on another). The stairs stay allowed but nothing depends on them. When false, slimes use the stairs only. |
| `LastResortAfterSeconds` | 30 | A slime with a real reason to change floors (leaving the ship, coming home, a job) that has tried this many seconds (5 to 300) and been refused at least 3 times for a reason other than another slime or a player makes one last-resort jump to a random clear open-floor spot. Idle slimes never do. After any floor change a slime makes no last-resort jump for 60 s. |
| `FloorJumpAfterSeconds` | 10 | A slime that wants another floor and makes no progress for this many seconds (3 to 60) jumps from where it stands. With no clear landing it keeps its floor and picks a goal there. |
| `LadderJumpReachMeters` | 12 | A door-size slime whose route goes up or down a ladder, an off-mesh link or a step too big for a hop jumps to the far end from anywhere this close to the foot, in metres (2 to 30). It lands on walkable floor (nav mesh, a grated walkway, a ledge or terrain; a railing never refuses it) at the link's end, on rings of 1.5, 3 and 5 m round it, or at a later route corner at least 1 m higher, and the jump must gain at least 1 m at a climb. After a second refusal the slime stays home for the landing; the refusal log carries the start, the climb end, the rise, the points tried and the nearest floor. Only solid terrain or a building blocks the arc, never a railing, the ladder, a prop or a slime. After 3 failed tries it switches to the other entrance, or goes home. Five refusals in a row (`NoFloor`, `FloorStep`, `PathBlocked` or a too narrow opening) at one place on a trip trigger the same jump over the obstruction; a slime never makes a sixth identical try. The stall jump looks at route points (farthest first, within the reach) and tries higher arcs (up to 8 m extra) to clear terrain between the two ends, and it logs `Slime stalled`. A too-big slime on a job never jumps: it goes to the other entrance, else home. |
| `LadderJumpMaxRiseMeters` | 25 | The most height such a jump covers, up or down, in metres (2 to 50). |
| `LaunchMinMeters` | `10` | A launched slime lands at least this far from the ship's hull, outer deck and ramp included, in metres (2 to 40). |
| `LaunchMaxMeters` | `20` | A launched door-size slime lands at most this far from the hull, in metres (4 to 60). Always at least 1 m above `LaunchMinMeters`. |
| `TooBigNearShipMinMeters` | `15` | A too-big slime that stays near the ship rests at least this far from the hull, outer deck included, to its edge, in metres (2 to 60). |
| `TooBigNearShipMaxMeters` | `25` | The most it rests from the hull to its edge, in metres (4 to 100). Always at least 1 m above the min. |
| `LaunchStaggerSeconds` | 0.15 | Seconds between door-size slimes leaving the ship at landing, nearest the door first (0 to 2). 0 launches them all at once. The whole launch never takes longer than 4 s: with many slimes the gap shrinks to fit. |
| `LaunchOnLanding` | true | Slimes fly off the ship in an arc, so they need no walk route to the ground. Too-big slimes launch at the start of the landing descent, one after another, from where they float or stand, and all land before touchdown, so players see the arcs. Each lands on its own spot of walkable ground in front of the ship's landed position (the door side first, then the sides, then further out), never in water, under the ship, in a building or on another slime. A slime with no such spot gets its own point further out. Slimes that overlap hop apart, and a slime under the map returns to the ground. Kinds with a job at the ship (Distraction, Lantern, Porter, Scavenger, Cooking, Scout) walk back and rest in a ring `TooBigNearShipMinMeters` to `TooBigNearShipMaxMeters` from the hull (a bigger slime stands further back). No too-big slime rests in the 6 m wide lane out from the door and ramp. Other too-big kinds roam where they landed. Door-size Lantern, Scout, Porter, Scavenger, Bee Lover and Rescue slimes fly out on the first door opening after each landing, also when the door is already open, and the walk route does not start first. They leave one after another, nearest the door first, `LaunchStaggerSeconds` apart (the whole launch takes 4 s at most), each hopping to the doorway and out through it with a soft pop. A landing spot is on the ground, never on the outer deck, the ramp or any part of the ship, and lies between `LaunchMinMeters` and `LaunchMaxMeters` from the hull. The Company moon has no nav mesh, so there the mod finds ground by probing down around the ship (level, away from edges, water, the ship, the sell desk, hatch and bell, and joined to the ship), and launches, roams and walks use that ground. Medic, Equipment, Cooking and Casino slimes and the Distraction Slime stay on or near the ship, except on the Company moon, where the on-ship kinds are flung off too. When false, slimes use the walk route. Every launch spot (too-big, door, fallback, fly-home target) must pass the same floor test the hop uses: a floor under it and a floor to hop onto. With no such spot a slime does not launch and stays in its orbit, on the deck or aboard. Spots keep clear of big structures other mods build near the ship (the Lethal Casino hall is exact; other large colliders outside the moon's scene are scanned). A slime outside that is refused `NoFloor` 5 times in a row, with no hop since it landed, moves itself to the nearest ground that passes and logs `Slime self-rescue`. On the Company moon too-big slimes do not launch: they keep their orbit through the visit and rejoin at take-off. The Casino Slime still goes out for its casino visit. Each landing logs `Landing <n> on <moon>`. A too-big slime that finds no spot waits above the roof; once the search reaches its limit or after 45 s it comes down to the nearest ground it can stand on, however far from the hull, or to the deck when there is none. |
| `HeadHomeTime` | `9:00 PM` | When every slime outside heads back to the ship (before the midnight leave). Door-size slimes go in through the door, or fly in when no walk route exists. Too-big slimes gather beside the ship. |
| `WanderRangePerSizeStage` | `25,30,40,50` | Metres per size stage. A slime that flew out measures from its landing spot, else from the ramp. |
| `TooBigRoamMetersPerSizeStage` | `15,15,20,30` | Metres from the ramp that a too-big slime roams while landed, per size stage. Only the too-big stages are used. A braver slime goes farther. |
| `CompanyMoonRangeMultiplier` | 2 | On the Company moon a grown slime's range is multiplied by this (1 to 10). |
| `TurnBackDistancePerSizeStage` | `25,18,12,8` | Metres a monster may come before an idle wandering slime turns back. A slime on a trip uses the two settings below. |
| `KeepClearMeters` | `10` | A slime on its way to a goal goes around a dangerous monster and keeps this far from it. |
| `MonstersToAlwaysKeepClearOf` | `Stegosaurus,Red Locust Bees` | Monsters that hurt whatever is near without targeting it. A slime of any size, on a job or roaming, goes around them. The ignore lists still win. A Bee Lover Slime is never kept clear of bees. |
| `AlwaysKeepClearMeters` | `12` | How far a slime keeps from those monsters. If its goal is inside, it waits at the edge and retries. |
| `FleeMeters` | `6` | A dangerous monster this close, or one that chases the slime, makes a slime on a trip flee and give up. |
| `RetryAfterSeconds` | `15` | Seconds a slime on a trip that backed off from a monster waits before it checks its route again (1 to 120). |
| `RetryMax` | `4` | How many times it checks again before it goes home. `0` goes home at once, as before (0 to 20). |
| `BraveOnJobs` | `true` | A slime on a job is afraid only of a monster that targets it or just hit it. It ignores any other monster (and goes around it when it can). `false` gives the older behavior. |

### Testing

| Key | Default | Meaning |
|---|---|---|
| `EnableTestHotkeys` | false | Host-only test keys. Leave off for a normal game. |
| `HatchEggsKey` | F9 | Hatches every egg in the ship. |
| `GrowSlimesKey` | F10 | Grows every slime one stage. |
| `SpawnBabyKey` | F8 | Spawns one baby slime of a random kind in front of you. |
| `SpawnAllKindsKey` | F11 | Spawns two slimes of every kind that is on: one grown (the largest size that fits the door) and one too big. So F11 spawns two slimes for each kind that is on. No babies. They spawn over a few frames. Press again for another set. |
| `ShowShipExitKey` | F7 | Shows the ship exit for 20 seconds on any peer: a marker at the inside point, the threshold and the outside point, and an arrow along the normal. The same values go to the log, with the local player's ship-local position and facing, so you can report where the real door is. |

### The ship exit

One component (`ShipExit`) finds the real exit opening of the ship in use, once per ship, and every slime job reads only it: the ramp and deck checks, the aboard switch at the door, the door keep-out, launches at landing, the door shot, the too-big home point, the chain release, flying home, Distraction, and the Porter and Scavenger returns. The outward direction is always a hull axis (ship-local +-x or +-z): the room-box face the game's outside door point lies beyond. It is never taken from the ship origin or the door object. From that point, `DoorPointExit` marches inward until solid hull stands on both sides, which gives the threshold and width. The finder then gathers the other candidates (the door object, the door panels, the walk-map crossing, the inner room box face), each with its normal snapped to a hull axis (a raw normal more than 15 degrees off an axis is rejected) and also slid along the wall to the real gap, and accepts one only if it is a real opening: not inside a wall, clear from inside to outside, solid jambs on both sides, a width of 1 to 3.5 m, and a normal within 15 degrees of a hull axis. A passing door-point candidate wins. If none passes, the outside door point with the snapped axis and a 1.6 m width is used and a warning is logged; the door object is never used. The load log has one `Ship exit candidate` line per candidate (pass, or the rule it broke) and one `Ship exit chosen` line. It works on the standard ship and the two-story ship, with no fixed positions.

## Known limits

- Not play-tested. Expect bugs.
- The look is a placeholder built from simple shapes. There are no models and no sounds.
- The Bee Lover slime does not walk to the hive. It leaves and comes back.
- No Equipment item on the Company moon.
- Every player needs the mod and the host's config.
- Rescue Slime: a rescue frees the player the same way a teammate does, so a mask-trap cocoon still springs its Masked. A player a live spider carries is skipped. The digest is not saved, so a reload ends it and the Silk Bundle is not spat.
- Compatibility with LethalLevelLoader, MoreCompany and LethalConfig is not tested.
- Test hotkeys work for the host only.
- The Cooking Slime cooks in creature form only. It reads the other mod by reflection, so an update of Farming and Cooking that renames its fields turns the recipe match into the 3-ingredient rule. It has not been tested with the real mod in game.
- A baby slime does not save its lifetime total of food. After a reload it counts from what it holds now. A baby never leaves a Dead Slime, so this only matters once it grows.


## For other mod authors

Mods can ask about slimes, react to events and capture a slime through a small public API. See [API.md](API.md).

### Business Goo

A grown slime is an enemy type named `Business Goo`, with prefab name `GoodForBusiness_Goo`. Other mods match on these names. Keep both in the Orbit Enemy Purge keep list. The type is in no moon spawn list. It never hurts a player.

### Slimes and monsters

A slime never starts a fight and never draws a monster. It does take damage:

- Explosions, shotgun pellets and stray attacks hurt a slime that is in the way.
- **Slimes are hurt only by the game's own attacks.** The mod never walks a monster to a slime, turns it, plays its attack or deals a hit in its name. A monster hurts a slime only when its own code attacks a creature: a contact attack (`OnCollideWithEnemy`) or a target it picks itself. The hit takes health, never kills at once, and a hit slime has 2 s of grace. Vanilla monsters with such an attack: Eyeless Dog (see below), Baboon Hawk, Bush Wolf, Giant Kiwi, Sand Worm and the Old Bird (its missiles are explosions). A modded monster hurts a slime only if its own type overrides `OnCollideWithEnemy`. Touching a monster with no such attack does nothing. Monsters on `CreaturesNotHostileToPlayers` never hurt a slime, and a slime is not afraid of them. Red Locust Bees never attack a Bee Lover Slime. A slime is afraid only of a monster that can really hurt it, and of hazards. The Stegosaurus always makes an idle wandering slime turn back. A slime on a trip or a job does not turn back for a monster on `MonstersToAlwaysKeepClearOf` (the Stegosaurus and Red Locust Bees by default): it goes around it at `AlwaysKeepClearMeters`. Slimes are much safer than before. The old `MonstersThatIgnoreSlimes`, `MonstersThatIgnoreTooBigSlimes` and `HarmlessCreatures` settings are gone; a saved value under those names is no longer used.
- **Eyeless Dog.** The dog is blind. It hears a slime noise (hop landing 8 m, spit 10 m, dance 12 m, hurt 14 m) through its own hearing, hunts with its own AI, lunges the normal way, and bites only the first slime it reaches in one lunge, for `MonsterHitDamage`. A hurt slime calls the dog. The host deals the bite and every client sees it.

| Monster | Attack | Notices | Reach | Recovery |
| --- | --- | --- | --- | --- |
| Eyeless Dog (`MouthDog`) | its own lunge and bite | slime noise | bite reach 2.2 m | its own lunge recovery |
| Forest Giant | turn, short lunge and back, bite sound, then stands eating | sight, 20 m | 4 m | 5 s |
| Bunker Spider, Hung to Dry spiders | spider strike (animation and sound) | sight, 10 m | 2 m | 2 s |
| Any other monster (and a spider with no attack trigger) | turn, short lunge and back, bite sound | sight, 8 m | 2 m | 2.5 s |
- A hit slime shows the hurt face. A small slime runs away with the scared face. A large slime hits back at a monster. It never hurts a player.
- The host decides all damage.

- Hoarding bugs take a baby slime as loot, like scrap (`HoardingBugsStealBabies`). The slime squeaks an alarm when taken. Take it back from the nest, as with other loot, and the bug gets angry. A baby on the ship is safe. A grown slime is never taken.

Config section `Danger`: `CreaturesNotHostileToPlayers`, `HoardingBugsStealBabies` (default true), `MonsterHitDamage` (default 3), `ExplosionDamage` (default 6, 0 means never), `FightBackMinStage` (default 2), `FightBackDamage` (default 1, 0 means never), `FightBackKinds` (default `Equipment,BeeLover`), `DeadSlimeValueShare` (default 0.8, 0 leaves no item).

Turn on `DebugLogging` to log each monster name once, so you can check the names for the list.

**Turret zone.** A slime keeps out of an active turret's real zone, read from the turret (mode, rotation range, facing), not a fixed distance: 17 m while it detects, 32 m while it charges or fires, all round in berserk. A slime in the zone, targeted by the turret or hit by it moves off at once, also on a job. FairAI's rays pass through walls within 15 m, so only leaving the cone is safe up close; farther out, cover also counts. Job targets keep out of the turret's whole sweep at 32 m: a Porter, Forager or Scavenger does not fetch a load there, and no trip lands there, for as long as the turret is active; the work resumes when it is off. A hit through FairAI is named `Turret` (or `Landmine`, `Seamine`, `Boomba`, `Quicksand`), never `Plugin`.

**Mines and turrets** need no code from this mod. [FairAI](https://thunderstore.io/c/lethal-company/p/GoldenKitten/FairAI/) decides which enemies set off mines and get shot. FairAI writes `BepInEx/config/GoldenKitten.FairAI.cfg` after you host a lobby once. In section `[Mobs]` it adds these keys for `Business Goo` (FairAI strips spaces): `BusinessGoo.Mine`, `BusinessGoo.Turret Target`, `BusinessGoo.Turret Damage`, `BusinessGoo.Quicksand Kill`, and also `.Boomba`, `.Seamine` and `.Bertha`. All default to true. The master switches `ExplodeAllMobs`, `TurretTargetAllMobs` and `TurretDamageAllMobs` must stay true. `[ExplosionConfig] Damage` sets explosion damage to other enemies. It no longer sets slime damage: use `[Danger] ExplosionDamage`.

**Explosions and Old Birds.** An explosion hurts each grown or too-big slime inside its damage range once, by `ExplosionDamage` (6). A baby is not hurt. The mod no longer makes an Old Bird target a slime: only the game's own target logic can pick one. The host decides the damage.

**Water and quicksand.** Slimes float on water and rise with a flood. Vanilla quicksand does not touch them. With FairAI loaded, this mod skips FairAI's quicksand sink and kill for slimes, so no setting is needed. If the log warns that the FairAI hook failed, set `BusinessGoo.Quicksand Kill = false` under `[Mobs]` in `GoldenKitten.FairAI.cfg`. `QuicksandAllMobs = false` also works, but it affects every enemy.

### Wandering

A slime on its way to the facility, or on a trip (Lantern, Scout, Rescue, Scavenger, Porter, Casino), goes around a dangerous monster near its route. It plans a route that keeps `KeepClearMeters` from the monster, checked against the nav mesh, and plans again when the monster moves a few metres. A monster behind the slime, or off the route, does not stop it. A monster that stays in one place (a Trapdoor Spider in its burrow, a web spider) is only ever gone around. When no route round a moving monster exists, the slime does not fly home. It hops away until the monster is `KeepClearMeters + 5 m` away and waits there, quiet and scared. After `RetryAfterSeconds` it checks again: when the monster can be gone around or is off the route, the slime goes on. It may take the other door (main entrance or fire exit) when that route is clear and the first is not. It goes home when it was hurt, a monster chases it, a monster comes within `FleeMeters`, it has checked `RetryMax` times, the head-home time has come, or the ship recalls it. `TurnBackDistancePerSizeStage` applies to idle wandering only. Inside the facility the rule holds the way in; the way out is not delayed. Log lines: `Slime goes around (<monster>, <kind>): <d> m, detour +<x> m`, `Slime waits (Monster, <kind>): <monster> <d> m, retry <n> of <max>`, `Slime retries (<kind>): route clear`, `Slime gives up (<kind>): <reason>`.

**Slimes on a job.** With `BraveOnJobs` on, a slime on a job (a Porter run, a Forager run, a Scavenger trip, a Scout, Lantern or Rescue trip, or the way to the facility) does not wait, turn back or give up for a monster that has not noticed it. It still goes around it at `KeepClearMeters` when a route exists, and passes anyway when none does. It flees only when a monster targets it (approaches, winds up or hits) or has just hit it. A fleeing slime keeps its job, runs away, and goes back after the monster lets go and it was out of reach for 3 s (or after 12 s). A Porter keeps its item while it flees and drops it only when hit; it picks the item up again afterwards. After `RetryMax` flees in one trip the slime gives the trip up. Run and trip time-outs do not count time spent fleeing, waiting or going around, and a Porter run does not time out while it still gets closer to its goal. A monster on `MonstersToAlwaysKeepClearOf` is different: a slime of any size, on a job or roaming, goes around it at `AlwaysKeepClearMeters` whether it is targeted or not, never turns back or gives up the job for it, and waits at the circle's edge when its goal is inside (it never logs `Slime ignores` for it). A slime hit by any monster moves at least `FleeMeters` away from it, targeted or not. Idle slimes near the ship keep `TurnBackDistancePerSizeStage`. The log shows `Slime ignores`, `Slime flees` and `Slime resumes`, `Slime keeps clear (<monster>, <kind>): <d> m, detour +<x> m` and `Slime flees (<monster>, <kind>): hit` lines, and one `Jobs this landing` line per landing with jobs started, finished and abandoned per kind.

After the ship lands and the door opens, a grown slime may walk out and wander near the ship. The bigger the size stage, the farther it goes and the closer a monster may come before it turns back. A slime that flew out from the ship measures its range from where it landed, so it never turns back just for being launched. A slime that heads home (head-home time, a monster too close, a recall, or nothing left to do) walks toward the ship and, within `LaunchMaxMeters` of the hull, flies in along an arc, the launch in reverse. It never walks up to the door from the ground. No slime walks, waits or rests under the hull or the outer deck: routes go round it, and a slime found there flies in or out. With `DebugLogging` on, each turn-back logs its reason (range, time, monster with name and distance, recall, no job). Baby slimes never wander. On the Company moon, a safe moon, grown slimes wander further, and may go anywhere in range, including near the Company desk. When the ship starts to leave, every slime outside walks back. After 4 seconds the host teleports any slime that is still outside to the ship doorway, so no slime is left behind. Aboard, grown slimes hop with the same hop system as baby slimes. Aboard, a slime only walks on real floor of the ship walk map: wide flat floor with a ceiling above, and stairs. Rails, ledges, window frames, furniture tops and the roof are not floor. A slime that ends up on one hops back to the nearest real floor within a few seconds, and a stuck slime is always moved to a different spot. Slimes change floors by jumping, down and up; the stairs are optional.

Config section `Wander`: `SlimesWander` (default on), `WanderRangePerSizeStage` (metres from the landing spot or the ramp, default `25,30,40,50`), `TooBigRoamMetersPerSizeStage` (metres, default `15,15,20,30`; a slime too big for the ship hops down and roams near the ship while landed, keeps clear of the ramp, the door, buildings (`[Grown Slime] BuildingClearanceMeters`, also the casino) and other slimes, and goes back to the deck before take-off, then floats around the ship when `TooBigFloatInOrbit` is on), `LaunchOnLanding` (default on), `LaunchStaggerSeconds` (default `0.15`), `LaunchMinMeters` (default `10`), `LaunchMaxMeters` (default `20`), `TooBigLaunchSecondsBeforeTouchdown` (default `3`, unused), `TooBigNearShipMinMeters` (default `15`), `TooBigNearShipMaxMeters` (default `25`), `HeadHomeTime` (default `9:00 PM`), `[Grown Slime] TooBigLandingMeters` (default `40`, from the hull), `CompanyMoonRangeMultiplier` (default `2`) `TurnBackDistancePerSizeStage` (metres, default `25,18,12,8`, idle wandering only), `KeepClearMeters` (default `10`), `FleeMeters` (default `6`), `MonstersToAlwaysKeepClearOf` (default `Stegosaurus,Red Locust Bees`), `AlwaysKeepClearMeters` (default `12`), `RetryAfterSeconds` (default `15`) and `RetryMax` (default `4`).

## License

MIT License