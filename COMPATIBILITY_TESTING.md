# Compatibility test checklist

Nothing here is tested yet. The owner runs it with the Steam Machine modpack and fills in the results.

Setup: host plus one client, same modpack and same config file. Turn on `DebugLogging`.

## Tested versions

The version of each optional mod that the code was written against. "Checked by" says how the names in `ModSpecs` were confirmed. "Play-tested" is "No" unless a person ran the mod in a game. Nobody has play-tested the mods marked "No" against this release.

| Mod | GUID | Version | Checked by | Play-tested |
|-----|------|---------|------------|-------------|
| Lethal Gorilla | bcs4313_Gorilla | 1.4.1 | read from the mod's code when the link was written | No |
| JPOG Raptor | JPOGRaptor | 1.1.0 | read from the mod's code when the link was written | No |
| FairAI | GoldenKitten.FairAI | 1.6.2 | read from the mod's code when the link was written | No |
| Hung to Dry | Militus.HungToDry | 1.25.2 | read from the mod's code when the link was written | No |
| TooManyEmotes | FlipMods.TooManyEmotes | 2.3.17 | read from the mod's code when the link was written | No |
| Interactive Terminal API | WhiteSpike.InteractiveTerminalAPI | 1.3.3 | compiled against the pinned DLL; every spec name checked by reflection on 2026-12-31 | No |
| LethalLevelLoader | imabatby.lethallevelloader | 1.7.13 | checked by decompile on 2026-12-31 (Thunderstore package) | No |
| DawnLib | com.github.teamxiaolan.dawnlib | 0.9.27 | checked by decompile on 2026-12-31 (Thunderstore package) | No |
| Lethal Casino | mrgrm7.LethalCasino | 1.1.3 | read from the mod's code when the link was written | No |
| Lethal Casino Plus | LittleMarkoG.LethalCasinoPlus | 1.8.34 | read from the mod's code when the link was written | No |
| Sell Bodies | Entity378.sellbodies | 1.14.1 | read from the mod's code when the link was written (SellBodiesFixed) | No |
| Farm and Cook | MelanieMelicious.FarmAndCook | 1.6.1 | read from the mod's code when the link was written (Craft Core 1.2.8) | No |
| RandomDelivery | Timofey.RandomDelivery | 1.5.5 | checked by decompile on 2026-12-31 (Thunderstore package) | No |
| LethalThings Reloaded | HQ_Team.LethalThingsReloaded.Internals | 0.11.9 | checked by decompile on 2027-01-01 (Thunderstore package HQ_Team-LethalThingsReloaded) | No |

Each mod also has a unit test with a fake assembly that lacks each name in turn (`Tests/SoftMods/SoftLinkTests.cs`). A missing mod logs one Info line. A missing name logs one Warning and turns the feature off.

## LethalLevelLoader

- [ ] The game starts and the mod loads with no errors in the log.
- [ ] An egg spawns in a facility on a modded moon.
- [ ] `RarityOverrides` works. Example: `Titan:40,Rend:0`. A moon set to 0 has no egg.

## MoreCompany

Code review (done, not a play test): no array is sized for four players, no bitmask uses the player index, and no loop caches `allPlayerScripts.Length`. Three small fixes went in: the Scavenger death check is bounds-checked, a dead player who left no longer stays a death record, and the Lethal Casino Plus owner lookup skips slots with no player. A harness test assigns trips for 32 players.

Owner steps (5 or more players, MoreCompany on every player):

- [ ] Player 5 or later picks up an egg, feeds a slime and sees the hatch.
- [ ] A slime of each kind with a hurt 5th+ player: Medic goes to that player, Rescue frees that player if wrapped.
- [ ] Kill the 5th+ player outside. The Scavenger (too-big) brings the body. Check the log has no exception.
- [ ] A player joins late and sees every slime and egg.
- [ ] The 5th+ player dies, then leaves the lobby. The Scavenger drops the job and the log has no exception.

## LethalConfig

Code review (done, not a play test): LethalConfig 1.4.6 builds a control for bool, int, float, string and enum settings, and ours use only those (including `Key`). About 260 settings list. LethalConfig marks every automatic setting "may require a restart" and has no host-only mark, so each description now starts with a tag: `[Host]`, `[Each player]` or `[All players must match]`, plus `[Restart]` for settings read only at load. Tests check that every setting has a tag row. The slider for a setting with a very high limit is hard to drag: type the number in the box.

Owner steps (LethalConfig installed):

- [ ] Open the config menu from the main menu and in a lobby. Scroll every GoodForBusiness section.
- [ ] The BepInEx log has no `No UI component found` and no exception for GoodForBusiness.
- [ ] Change a `[Restart]` setting (Slime Egg `Rarity`). Restart the game and check the new value took effect.
- [ ] Change a live setting (Bounce `BounceFactor`). Check it works with no restart.
- [ ] Type an out-of-range number. Check one error in the log and that the setting returns to its default.
- [ ] As a client in a lobby, change a `[Host]` setting (Medic Slime `BiteHeal`). Check the host's game does not change.

## Water and quicksand (owner play test)

- [ ] On a rainy moon, watch a slime cross quicksand unharmed. Test with FairAI loaded.
- [ ] On a flooded moon, watch a slime float as the water rises.
- [ ] Drop a baby slime in water. It floats at the surface.
- [ ] The slime sits at the visible water surface, not in a gap above it.

## Results

| Mod | Version | Status | Notes |
|-----|---------|--------|-------|
| LethalLevelLoader | | Not tested yet | |
| MoreCompany | | Not tested yet | |
| LethalConfig | | Not tested yet | |

## Slime dance with emotes

TooManyEmotes: with the mod installed, do one of its emotes near a slime and check that the slime dances and stops when the emote ends. Remove the mod and check that the game starts with no error.

Self Sorting Storage: with the mod installed, check that the game starts with no error, that the Equipment Slime drops its item beside it, and that a player can put the item in the storage by hand.

## Hung to Dry (Rescue Slime)

With the mod installed (owner play test):

1. Hatch a Rescue Slime (it must be on in `[Slime Kinds]`) and grow it. Get wrapped by a spider within `RescueRangeMeters` of it. Check that it hops to you and, after `RescueSeconds` beside you, cuts you down, and that you can move again. Check this outside, on the ship deck, and in the facility with `GoesInside` on.
2. Check that it does not walk toward a spider closer than its turn-back distance, and that a player carried by a live spider is left alone.
3. Grow it to a too-big stage. Spawn a Bunker Spider (or a Hung to Dry spider) by it, and check that every player sees the spider pulled in and shrink. Check that a second spider is not eaten for `DigestSeconds`, and that the slime can be hurt while it digests.
4. After the digest, check that it spits a Silk Bundle, and that the bundle sells at the Company desk for a value in `SilkBundleValueRange`.
5. Edit `EatsMonsters` and check that only the listed names are eaten.
6. With `DebugLogging` on, get bitten by a Hung to Dry tarantula near a grown Rescue Slime. Check that the slime waits while you are dragged and while you are held at the burrow, and that it frees you once you are let go.
7. Do the same with a too-big Rescue Slime. Check that it frees you while you are held at the burrow, or eats the tarantula first and you end up free.
8. After step 6 or 7, check that you can move and are not stuck in the burrow.
9. Turn on `DebugLogging` and check that each rescue and each spider eaten writes one log line.

Remove Hung to Dry and check that the game starts with no error, the log says the Rescue kind needs Hung to Dry, and eggs never hatch into it.
## Lethal Casino (Casino Slime)

With Lethal Casino installed (owner play test):

1. Hatch a Casino Slime and grow it. Lose a bet at a casino game so the item is worth 0. Feed the item to the slime. Check that the tip shows "I'm feeling lucky! (feed): Hold [E]", the slime gains a random amount from `WorthlessFeedRangePerSizeStage`, and every player sees the feed. With `LuckyFeedPaysChips` on, check that part of the amount comes out as a Chips bag on a visible surface within 2 m of you, that the slime dances, that no tip shows, and that a second feed within 10 s adds to the bag. Turn it off and check that all of the amount feeds the slime. Hold a flashlight and check that the tip shows "Slime won't eat this" and E does nothing, on a baby and a grown slime. Feed it a key and check that it eats the key. Check that another kind still refuses a key, and that `EatsKeys` off makes the Casino Slime refuse it.
1. Grow a Casino Slime to a too-big size. Feed it from on top of it and from its side. Both feeds must work, and the prompt must say "Hold [E]".
2. Grow it to a too-big stage. Land at the Company. Check that the slime spits one Chips bag beside it, with a value in `ChipValueRangePerSizeStage`, and the happy dance, on every screen. Check that the desk buys the bag, and that the casino takes it as a bet like chips from the ATM. Check that a lost bet at 0 value makes the bag vanish.
3. Turn on `DebugLogging` and check that each lucky feed and each chip writes one log line with its value (a lucky feed also logs its split, the bag and the fed total).

1. Casino visit (Company moon, owner play test): grow a door-size Casino Slime, land on the Company moon and walk to the casino. Check that the slime flies off the ship, hops to the casino, goes in, and stands 1.5 to 3 m from the game you use, facing it, not on the machine's use point. Walk to another game and check that it follows. Leave and check that it leaves too. With no player going, check that it goes by itself after 30 to 60 s. If it never gets in, check the log for the entrance wait and the hop failures. Grow one too big and check that it waits by the casino entrance. Set `VisitCasino` to false and check that it stays out.
1. Casino reactions: with each game, play and check that the slime watches (wide eyes, leans in) while it runs; wins cheer (happy face, dance and chime, bigger for a bigger win); losses show the scared face for 3 s (6 s for a big loss). Games: slot machine, blackjack, roulette and the wheel; with Lethal Casino Plus, also Mines, Crash, HiLo, Towers, Plinko, Dice, Coin Flip, Death Roulette, Fortune Wheel, Key Master, Cyclone, Claw, Coin Pusher, Stacker and Dance. A second player must see the same reaction. Check a baby slime on the floor and in the hand near a game. With two games played, check that the slime reacts to the nearer one. `ReactToGames` false must give no reaction.
1. Lucky charm (owner play test): a grown Casino Slime watches you at a game. Check that your luck rises slowly (the casino's "Feeling slightly lucky" message after about 15 s), that a gold sparkle shows over the slime on every screen, that it stops and the luck fades when the slime leaves, and that two slimes add less than double. A too-big slime gives nothing. As a client, check that your own message shows and that the host's game uses the luck. `LuckyCharm` false must give nothing.
1. Casino games that cannot be read: the log says once `Casino game <name> cannot be read` and the slime still watches.

Remove Lethal Casino and check that the game starts with no error, the log says the Casino kind needs Lethal Casino, and eggs never hatch into it.

## Sell Bodies (Scavenger Slime)

With Sell Bodies and Coroner installed (owner play test):

1. Hatch a Scavenger Slime and grow it. Kill a monster outside within `HaulRangeMeters` of the ship. Check that the slime hops to the body, shows it inside its body, carries it to the floor by the door, and that the body can be grabbed and sold.
1a. Kill a slime of this mod outside, so a Dead Slime lies there. Check that a grown Scavenger hauls it to the ship floor by the door. Then leave a monster body or Dead Slime inside the facility with nothing outside. Check that the slime goes in, takes it, carries it out and delivers it, and that it drops it when hit or when the ship leaves. Set `EntersFacility` to false and check it stays outside.
2. Grow it to a too-big stage. Let a crewmate die outside, holding items. Check that the slime brings the body to the deck and the items beside it, and that Coroner counts the body as recovered with no fine. Turn on `DebugLogging` and compare the "Bodies in ship before/after" log line.
3. Let a crewmate die inside the facility while a second player watches the slime. Check that the slime waits at the main entrance, a tendril shows on both screens for `ReachSeconds`, and the body and items come back.
4. Check a death with no body (for example eaten): only the items return. Take off during a trip and check the slime is pulled back with its load. Kill the slime on a trip and check it drops the load.

Remove Sell Bodies and check that the game starts with no error, the log says the Scavenger kind needs Sell Bodies, and eggs never hatch into it.
| Interactive Terminal API (slimes list) | | Not tested yet | `slimes list` opens an interactive list; select a slime for its details and lore; Back returns. Remove the mod: `slimes list` shows the plain page. |
| Interactive Terminal API (or another terminal mod) | | Not tested yet | `slimes` and a kind keyword (for example `medic`) still open their pages; scanning a slime unlocks the entry. |

## Lethal Gorilla (Distraction Slime)

With Lethal Gorilla installed (owner play test):

1. The log has one line: `Distraction Slimes can draw Lethal Gorilla gorillas.` Land with one gorilla outside near the crew and a Distraction Slime. Check the log shows `draws <name>, pack of 1` and `gorilla takes the slime as target`, and the gorilla runs to the slime, not a player.
2. Do the same with a pack. Check the pack size in the log and that the other gorillas follow the slime.
3. Put the gorilla on `DistractionNeverDistracts`. Check that the slime ignores it.
4. Check a gorilla holding a player or in a tree hop logs `target not settable: <why>`.
5. Check the slime is held in the gorilla's grab (no hopping), and a too-big slime is not killed.

Remove Lethal Gorilla and check that the game starts with no error and the log says `Lethal Gorilla not installed; gorilla targeting off.`

## JPOG Raptor (Distraction Slime)

With JPOGRaptor installed (owner play test):

1. The log has one line: `Distraction Slimes can redirect JPOG raptors.` Land with a Raptor outside and a grown Distraction Slime 20 to 40 m from it.
2. Let the Raptor start a chase on a player. Check the log shows `draws Raptor`, and 3 s later `Raptor takes the slime as target` (or `keeps <player>: <reason>`). The Raptor should walk to the slime.
3. Stand the slime out of reach (more than `NoticeMeters`) and start a chase. Check the log shows `too far to help` once.
