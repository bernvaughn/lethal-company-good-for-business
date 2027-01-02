# Multiplayer

Part of the [player guide](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/GUIDE.md).

- Every player needs the mod. It adds network prefabs, so a player without it cannot join.
- Every player must use the same config file as the host. The host's values decide gameplay. Copy the host's `com.bernvaughn.GoodForBusiness.cfg` to every player. A few client-side visuals read the player's own config: the scan node size text, the Medic shrink scale, the Medic bite check, the searchlight pick, the squeeze pose and the orbit tumble speed. They differ only if the configs differ.
- `StorePrice` and `SoldInStore` must match on all players. If the store lists differ, a client's purchase can deliver the wrong item.
- `EnableMod` must match on all players. With it off, the mod does nothing and adds no network prefabs.
- A bounce is decided on the falling player's own game. The squash and the boing are sent through the host and shown to everyone.
- First-time tips (`ShowFirstTimeTips`) are decided on each player's own game. The host keeps its record in the save. A client keeps its own record for each host.
- `NeverEatNames` and `AllowSlimedBeehive` are also read on the client. A different value gives wrong tips or a refused feed.


## Version and settings check

When a player joins, the client sends its mod version and the values of the settings below to the host. The host answers with its own. Each side compares them.

- Different version: the client sees one tip ("you have 0.1.2, the host has 0.1.3. Update to match.") and a log warning. The host log names the player.
- Different settings: the client sees one tip ("N settings differ from the host; see the log."). The log lists each key with both values. The host log names the player.
- A version difference shows only the version tip. The log always lists every differing key.
- A peer with an older version has no check. After 20 seconds the host log names the player, and the client sees a tip and a log line.
- No config file is read, changed or saved by the check. For a setting marked "host value used this session", the client uses the host's value in memory until it leaves the game. Your file keeps your own value. A value the client cannot read is skipped, with a log warning that names the setting.
- A player without the mod cannot join. This did not change.

| Setting | Scope | Why |
|---|---|---|
| `[General] EnableMod` | log only, copy the host's file | Read once at start, before any join. It decides the network prefabs. |
| `[Slime Kinds] EnableEquipment` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableBeeLover` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableLantern` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableScout` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableMedic` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnablePorter` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableDistraction` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableForager` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableRescue` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableScavenger` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableCasino` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Kinds] EnableCooking` | log only, copy the host's file | Read when eggs register, before any join. |
| `[Slime Egg] StorePrice` | log only, copy the host's file | The store item is added at start. |
| `[Slime Egg] SoldInStore` | log only, copy the host's file | The store item is added at start. |
| `[Slime Egg] Value` | log only, copy the host's file | Set when the egg item registers. |
| `[Danger] HoardingBugsStealBabies` | log only, copy the host's file | Decided by the host. |
| `[Bee Lover Slime] SlimedBeehiveValue` | log only, copy the host's file | Set when the item registers. |
| `[Feeding] AllowSlimedBeehive` | host value used this session | Decides a refused feed on the client. |
| `[Feeding] NeverEatNames` | host value used this session | Decides the feed tip on the client. |
| `[Feeding] SnareFleaReachMeters` | host value used this session | Reach check for the client. |
| `[Feeding] EatsBabyManeater` | host value used this session | Decides the baby Maneater feed tip on the client. |
| `[Feeding] BabyManeaterFood` | host value used this session | Decides the too-big warning on the client. |
| `[Casino Slime] EatsKeys` | host value used this session | Part of the never eat check. |
| `[Grown Slime] DoorLimitStage` | host value used this session | Decides too-big on the client. |
| `[Grown Slime] StageGrowthCosts` | host value used this session | Stage count and costs shown on the client. |
| `[Grown Slime] SizePerSizeStage` | host value used this session | Draw size on the client. |
| `[Grown Slime] HealthPerSizeStage` | host value used this session | Medic bite prompt. |
| `[Baby Slime] BabySize` | host value used this session | Draw size on the client. |
| `[Equipment Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Bee Lover Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Medic Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Lantern Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Scout Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Scavenger Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Casino Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Rescue Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Porter Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Forager Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Distraction Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Cooking Slime] StageGrowthCosts` | host value used this session | Costs shown on the client. |
| `[Medic Slime] BiteSteps` | host value used this session | Medic bite prompt. |
| `[Scout Slime] ScanRange` | host value used this session | Scan range set on the client. |
| `[Food] Multiplier` | host value used this session | Food tip on the client. |
| `[Food] FoodNames` | host value used this session | Food check on the client. |
| `[Food] FoodTagsDawnLib` | host value used this session | Food check on the client. |
| `[Food] FoodTagsLethalLevelLoader` | host value used this session | Food check on the client. |
| `[Food] NotFoodNames` | host value used this session | Food check on the client. |
| `[Grown Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Equipment Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Bee Lover Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Medic Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Lantern Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Scout Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Scavenger Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Casino Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Rescue Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Porter Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Forager Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Distraction Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |
| `[Cooking Slime] GrowthCost` | log only, copy the host's file | Terminal lore text only. |

These settings stay per player and are not compared: visuals, volumes, bounce, hotkeys, `DebugLogging`, and the other settings that only the host reads.

## First landing wait

Before the ship lands for the first time in a session, slimes do not eat, grow or hatch. This keeps slime state still while players join. The host decides (`[General] WaitForFirstLanding`, default true) and publishes one flag on each slime, so a late joiner gets it with the rest of its sync. The gate stays open after the first landing until the lobby closes. It does not cover a late join in a later orbit: a mod that lets players join then can still change slimes while they sync.
