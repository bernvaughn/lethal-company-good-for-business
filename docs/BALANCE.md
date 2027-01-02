# Balance review: defaults for a normal crew

Status: report only. This review changes no default. No play test happened.

## 1. Scope and method

- **Question.** Do the defaults fit a normal crew of 4 players with 2 to 5 slimes and plain-game scrap?
- **Why.** Test sessions used 30 to 70 slimes, a 10-credit egg and test hotkeys.
- **Mod numbers** come from the code. Each row names the file.
- **Vanilla numbers** (moon scrap weights, scrap counts, haul value, monster health, store prices) are **not in this repository**. They are **estimates** from memory of the public Lethal Company wiki. I did not check them online or in a game. I did not read the game version for them. A reviewer must check them before any default changes.
- Because of that, each table uses a range of inputs, not one moon. The formula sits beside each table.
- No other mods. Default settings only.

### Defaults used

| Setting | Default | Source |
|---|---|---|
| Egg `Rarity` | 15, every moon | `src/Configuration/PluginConfig.cs:445` |
| Egg `Value` | 5 | `PluginConfig.cs:450` |
| Egg `StorePrice` / `SoldInStore` | 60 / true | `src/Logic/ConfigRules.cs:19`, `PluginConfig.cs:453` |
| `GrowthCost` | 100 | `src/Logic/GrowthCostRules.cs` |
| `StageGrowthCosts` | 200,200,400 | `src/Logic/SizeStages.cs:14` |
| Total fed to reach stage 0 / 1 / 2 / 3 | 100 / 300 / 500 / 900 | 100, +200, +200, +400 |
| `Food` `Multiplier` | 2 | `PluginConfig.cs`, `Food` section |
| `HealthPerSizeStage` | 4,6,9,12 | `PluginConfig.cs:483` |
| `RegrowPerDay` | 0.5 of full health | `PluginConfig.cs:487` |
| `MonsterHitDamage` / `ExplosionDamage` | 3 / 6 | `PluginConfig.cs:1020-1025` |
| `FightBackMinStage` / `FightBackDamage` | 2 / 1 | `PluginConfig.cs:1026-1031` |
| `FightBackKinds` | Equipment, BeeLover, Lantern, Scout | `src/Logic/SlimeCombat.cs` |
| `DeadSlimeValueShare` | 0.8 | `PluginConfig.cs:1034` |
| Beehive value per stage | 175,225,275,325 | `src/Logic/StageBonus.cs:14` |
| Equipment price factor per stage | 1,0.7,0.4,0.1 | `StageBonus.cs:13` |
| Casino feed range per stage | 10-40,20-60,30-80,40-100 | `src/Logic/CasinoRules.cs:10` |
| Casino chips range per stage | 0-0,0-0,50-150,100-300 | `CasinoRules.cs:11` |
| Cooking forage per stage | 0,0,2,4 | `StageBonus.cs:17` |
| Silk Bundle value | 40-90 | `src/Logic/RescueRules.cs:42` |
| Kind `Weight` | 10 each, 12 kinds | `PluginConfig.cs`, per kind |

## 2. First egg

**Formula.** W = total scrap weight on the moon, N = scrap items per landing.
Chance per spawn p = 15 / (W + 15). Chance per landing = 1 − (1 − p)^N. Expected landings = 1 / that chance.

Estimated input range: W 500 to 1500, N 10 to 20 (estimate, see section 1). A bigger W means a rarer egg. Other mods add weight too.

| W \ N | N = 10 | N = 15 | N = 20 |
|---|---|---|---|
| 500 | 3.9 landings | 2.8 | 2.2 |
| 1000 | 7.2 | 5.0 | 3.9 |
| 1500 | 10.5 | 7.2 | 5.5 |

- The egg is scrap with value 5. A crew must find it, and it can stay on the moon.
- **Store route.** 60 credits buys one egg. It hatches after its own timer of 1 to 3 take-offs (`src/Egg/EggHatcher.cs`, `docs/GUIDE.md`). So the store egg costs a few days of waiting.
- **Finding.** On a rich moon the egg appears in about 2 to 4 landings. On a poor one it takes 7 to 10. The range is wide because W varies by moon.

## 3. Growth

**Formula.** Landings = target total ÷ (haul value × feed share). Estimated haul value per landing: 400 credits (estimate). Feed share is the part of the haul the crew gives to slimes.

| Fed per landing | To 100 | To 300 | To 500 | To 900 |
|---|---|---|---|---|
| 40 (10 % of 400) | 2.5 | 7.5 | 12.5 | 22.5 |
| 100 (25 %) | 1.0 | 3.0 | 5.0 | 9.0 |
| 200 (50 %) | 0.5 | 1.5 | 2.5 | 4.5 |

- **Food.** Food counts x2 (`src/Slimes/SlimeNetworkSync.cs:677`, `FoodRules.FedAmount`). Fed as food, the landings above halve.
- **Quota cost.** Every credit fed is a credit not sold. The first quota is 130. At 25 % feed, one landing gives a slime its first size and costs a quarter of the haul. A slime at stage 3 costs 900 credits of scrap in total. That is about seven first quotas.
- **Finding.** Grown in 1 to 3 landings is fast for a 4-player crew with 2 to 5 slimes. The first size is cheap. The top size takes 5 to 9 landings at 25 %, which looks right.

## 4. Return per kind per landing

Equipment values are the expected store price of one item. Formula for factor f: E = Σ p^(1−f) ÷ Σ p^(−f), over the item prices p. I used an assumed list of 14 store items (12, 15, 20, 25, 25, 30, 30, 50, 50, 60, 60, 120, 400, 700 credits; estimate, and the real pool removes `BlockedItems`).

| Stage | Factor | Equipment expected item price |
|---|---|---|
| 0 | 1 | about 32 |
| 1 | 0.7 | about 42 |
| 2 | 0.4 | about 61 |
| 3 | 0.1 | about 100 (the plain mean is 114) |

| Kind | Return per landing | Payback of the 100 fed (grown size) |
|---|---|---|
| Equipment | One item, about 32 to 100 credits of store price. Item value is 0 when sold. | About 3 landings (stage 0) as credits saved. |
| Bee Lover | One hive per day if a free hive exists: 175 / 225 / 275 / 325. | Less than 1 landing when a hive exists. Depends on the moon. |
| Casino | Chips 0 / 0 / 50-150 / 100-300 at the Company only. Lucky feed rolls 10-40 up to 40-100. | Stage 2 and 3 only. Needs Lethal Casino. |
| Cooking | Dishes. 0 / 0 / 2 / 4 raw ingredients per landing. | Not measurable here. Needs Farm and Cook. |
| Rescue | Silk Bundle, 40-90, when it digests a spider. | Rare. Needs Hung to Dry. |
| Porter, Forager, Scavenger | Carries scrap that players would carry. Saves time. | Time, not credits. |
| Lantern, Scout | Light and a way out of the facility. | Safety. |
| Distraction | Draws a monster away from a chase. | Safety. |
| Medic | Heals 20 per bite, 3 bites from full at stage 0. | Safety. |

**Finding.** Bee Lover is the best credit return for the cost. Equipment pays back fast at later stages. Casino and Cooking depend on other mods and cannot be judged alone.

## 5. Dead Slime

**Formula.** Dead Slime value = floor(lifetime fed × 0.8) (`src/Logic/DeadSlimeRules.cs`).

| Stage | Total fed | Dead Slime value |
|---|---|---|
| 0 | 100 | 80 |
| 1 | 300 | 240 |
| 2 | 500 | 400 |
| 3 | 900 | 720 |

- 720 is about 1.8 landings of haul (400 estimated), and more than five times the first quota.
- **Risk.** The lifetime total uses the fed amount, which includes the x2 food bonus (source: the feed code at `SlimeNetworkSync.cs:677`; I did not trace the save of the lifetime total). If so, a slime fed only food returns 0.8 × 2 = 1.6 times the real value. Feeding food and then losing the slime would then be a profit. A slime is also a savings box that loses only 20 %.
- **Finding.** The 0.8 share is high for a crew that can get it back through the Scavenger or by hand. It is only a loss of 20 % when fed with plain scrap, and a gain when fed food.

## 6. Egg price against the quota

- Store price 60 is 46 % of the first quota of 130 (60 ÷ 130).
- A stored egg hatches after 1 to 3 take-offs, so the first slime from the store arrives in a few days.
- For comparison, vanilla store items near 60 are the Boombox, Extension ladder and Radar booster (estimate). Lower items such as the Flashlight are 15.
- At 60, buying an egg costs the same as one Boombox. A grown Equipment slime returns about 32 credits per landing, so the egg pays back in about 2 landings after it is grown, and growth costs 100 more.
- **Finding.** 60 looks fair early (the egg is a long-term buy). It is a strong buy late. It is not a trap on a first day.

## 7. Health and damage

**Formula.** Hits to kill = ceil(health ÷ damage).

| Stage | Health | Monster hit (3) | Explosion (6) |
|---|---|---|---|
| 0 | 4 | 2 | 1 |
| 1 | 6 | 2 | 1 |
| 2 | 9 | 3 | 2 |
| 3 | 12 | 4 | 2 |

- A hit slime has 2 s of grace (`docs/MONSTERS.md`). It regrows 0.5 of full health per day on a moon, and nothing in orbit.
- Fight-back is 1 damage, from stage 2, for four kinds. Vanilla monsters have roughly 2 to 12 health by my memory of the wiki (estimate, not checked). One damage per hit means a slime cannot kill most monsters alone. It helps a crew.
- Vanilla hits arrive as described in the wiki page "What damages an enemy in vanilla" (workspace wiki: `what-damages-an-enemy-in-vanilla`).
- **Finding.** A small slime dies in 2 hits, and one explosion kills a stage 0 or 1 slime. This feels risky but fair: the dog (the common killer) needs 2 to 4 bites. A landmine kills the small ones at once.

## 8. Findings

1. **First egg:** 2 to 10 landings. Too slow on poor moons for a crew that wants a slime early.
2. **Growth:** fast at 25 % feed. The first size is 1 to 3 landings.
3. **Dead Slime:** 0.8 is close to a savings box. With the food bonus it may be above 1.
4. **Egg price:** 60 is fine. 46 % of the quota is a real choice.
5. **Combat:** small slimes are fragile. Fight-back at stage 2 is rarely felt.
6. **Not enough proof:** all vanilla numbers need a check against the game.

## 9. Proposals

Each changes a default only. No old value moves or rewrites (`CLAUDE.md`, config rules).

| # | Setting | Now | Proposed | Reason |
|---|---|---|---|---|
| 1 | `Slime Egg` `Rarity` | 15 | 25 | Brings the first egg from 5 to 10 landings on a W 1000 to 1500 moon to about 3 to 6. Section 2. |
| 2 | `Danger` `DeadSlimeValueShare` | 0.8 | 0.6 (not adopted) | Cuts the savings-box effect, and the food profit from 1.6 to 1.2 times. Section 5. |
| 3 | `Grown Slime` `StageGrowthCosts` | 200,200,400 | keep | Growth is fast already. Do not lower. Section 3. |
| 4 | `Slime Egg` `StorePrice` | 60 | keep | A fair long-term buy. Section 6. |
| 5 | `Danger` `FightBackMinStage` | 2 | keep | Combat needs a play test first. Section 7. |
| 6 | `Danger` `MonsterHitDamage` | 3 | keep | Needs a play test first. Section 7. |

Proposals 1 and 2 need a check of the vanilla numbers first. A follow-up task should do that.

## 10. Owner decision

Answered 2026-12-31 by the owner: **egg only.**

- **Adopt:** egg `Rarity` default 15 to 25. A follow-up task changes the default only. No existing config value is changed or reinterpreted.
- **Keep:** `DeadSlimeValueShare` stays 0.8. The food bonus stays as it is. A Dead Slime worth more than the scrap that fed it is **intended, not a bug**. It rewards players who prepare food: they get more scrap back if the slime dies. This replaces the "risk" reading in section 5 and proposal 2.
- **Keep:** growth costs, egg store price, fight-back and damage defaults.

## 11. Not play tested

No play test happened for this review. Every number is computed from code defaults and estimated vanilla inputs. No claim here says a play test passed.
