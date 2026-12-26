# Compatibility test checklist

Nothing here is tested yet. The owner runs it with the Steam Machine modpack and fills in the results.

Setup: host plus one client, same modpack and same config file. Turn on `DebugLogging`.

## LethalLevelLoader

- [ ] The game starts and the mod loads with no errors in the log.
- [ ] An egg spawns in a facility on a modded moon.
- [ ] `RarityOverrides` works. Example: `Titan:40,Rend:0`. A moon set to 0 has no egg.

## MoreCompany

- [ ] Play with 5 or more players, or the 5th slot.
- [ ] A fifth player can pick up an egg, feed a slime and see the hatch.
- [ ] A player who joins late sees every slime.

## LethalConfig

- [ ] The config menu lists the GoodForBusiness settings.
- [ ] A change by the host takes effect. Check the cost after a change.
- [ ] A change by the client does not change host gameplay.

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

Self Sorting Storage: with the mod installed and a storage unit on the ship, land and check that the Equipment Slime hops to the storage and spits the item into it, and that the item can be taken out. Fill the storage and check that the item drops beside the slime. Set `UseSelfSortingStorage` to false and check the item drops beside the slime. Remove the mod and check that the game starts with no error and the item drops beside the slime.
