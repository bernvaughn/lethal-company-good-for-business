# Multiplayer test checklist

One evening. Two players. Tick each box. Write the result at the end.

## Setup

- Two PCs, or two Steam accounts. Same mod version and same config file on both.
- Copy the host's `BepInEx/config/com.bernvaughn.GoodForBusiness.cfg` to the client.
- Set `DebugLogging` and `[Testing] EnableTestHotkeys` to true. F9 hatches eggs. F10 grows slimes. F8 spawns a random baby slime in front of you. Only the host can use them. F10 logs how many slimes it found and why it skipped any.

## 1. Host plus one client

- [ ] Both players pick up an egg and carry it. Both see the same egg.
- [ ] Look at an egg: the prompt and scan tag show the same days on both screens. Take off at the end of a day with the egg aboard: the number drops by one. At 0, or on F9, eggs on the ship floor and in pockets become baby slimes on both screens.
- [ ] Each player feeds one scrap item. The item leaves the hand. Both see the same "fed X / Y".
- [ ] Press F10. The slime grows on both screens. The scan node reads "grown".
- [ ] Scan a grown slime from several sides: it pings with its kind and "grown". Look at it with an item in hand ("Feed: [E]" or "Fully grown") and with empty hands ("Hold an item to feed"). Check on host and client, and again after a save reload and a landing.
- [ ] Scout Slime: land with a grown one. It hops to a fire exit, teleports inside and hops through the facility to the main entrance. Follow it and it leads you out. It waits, then walks back. Clients hear the blip and see its scan node from far. On leaving, it is aboard in orbit.
- [ ] Lantern Slime: land with a grown one. It hops to the main door, teleports inside (the two nav meshes are separate) and wanders. A client sees its light in the facility. On leaving, it is aboard in orbit. It stays out on the Company moon.
- [ ] Medic regrow: empty a Medic Slime, stay one full day on a moon. It has regrown about half its cost, and the client sees it grow.
- [ ] Medic Slime: a hurt client presses E and eats a bite. Health goes up. The slime gets smaller for both.
- [ ] Equipment Slime: after landing, it drops one store item. Both see it once.
- [ ] Bee Lover Slime: after landing, it leaves for `TripSeconds`. If a free hive exists, a Slimed Beehive appears on the ship floor.
- [ ] Grown slimes wander near the ship. When the ship leaves, they walk back. None is left behind.

### Giant Scout and Lantern

- [ ] Enable `ScoutMoteCloud` on both machines. Land with a too-big Scout and a too-big Lantern.
- [ ] Let the client finish loading after the host logs the trail start. Check the mint cloud around the Scout.
- [ ] Walk the same indoor route together. Compare the direction, spacing and movement of the motes.
- [ ] Compare both debug logs. Match the trail number, corner count and length. Check for one first draw per player.
- [ ] Check the Lantern beacon, searchlight and door glows on both screens.
- [ ] Hold: with the example mod, F9 on the host puts a friendly rider on the nearest grown slime; check it sits on the host's player on the joiner's screen. A baby carried by a hoarding bug shows the scared face; a friendly baby shows the happy face and can be picked up. Not play-tested.
- [ ] Capture the Scout or take off. Check that both peers clear the trail once and log the reason.
- [ ] If the lobby permits mid-round joins, join during an active trail. Check that motes resume along the route.
- [ ] Land again. Check that both players see the new route.

## 2. Late join

- [ ] Host hatches and feeds slimes, then goes to orbit.
- [ ] The second player joins now. They see every slime, its size and its fed count.
- [ ] They can feed a slime.
- [ ] Bestiary scans: the host saved a slime scan in an earlier session and reloads that save in orbit. The client joins late and does not scan anything. The client opens the terminal and types `slimes`, then `info` for the scanned kind. The kind shows as scanned with the full page. Then the client leaves, rejoins and repeats this. (Not play-tested. Vanilla `SyncTerminalValuesClientRpc` should send the ids. If this fails, send `SlimeLore.WriteScans` from the host in a named message.)
- [ ] They open the terminal bestiary. Scanned slime entries are unlocked as on the host. (See the late-join table in `docs/INTERNALS.md`.)
- [ ] A Dead Slime on the ship shows the same scrap value on the joiner's scanner.
- [ ] Too-big slimes float or hang in the chain at the same spots on the joiner's screen. A Bee Lover Slime that is away is hidden for the joiner. A held or captured slime cannot be grabbed again.
- [ ] Eggs on the ship show the right kind. Cooking, Lantern and Medic slimes show the right contents, light and size.
- [ ] Rejoin after a disconnect: the player sees the same state as a first-time late joiner.

## 3. Client disconnects while holding an egg

- [ ] The client holds an egg. Close their game.
- [ ] The egg drops or is gone. The host game keeps running. No red errors loop in the host log.
- [ ] The client rejoins. It sees the slimes and can pick up eggs.
- [ ] Repeat with a baby slime in hand. The baby drops or is gone, and the host log has no looping errors.
- [ ] The host quits to the menu. The client returns to the menu with no loop of red errors, and can join a new lobby.

## 4. Save and reload

- [ ] Quit to the main menu. Load the save again.
- [ ] Baby slimes, grown slimes and eggs are back with the same kind and fed count.
- [ ] "Used today" flags stay: no second equipment item after the reload.

## 5. Fired

- [ ] Fail the quota until you are fired.
- [ ] The new game has no slimes and no eggs from the old run.

## 6. Player without the mod

- [ ] A player with no mod tries to join. The join is refused.
- [ ] A player with `EnableMod = false` tries to join a host with it on. The join is refused.

## API check

Build `examples/SoftDependencyExample` and put its DLL in `BepInEx/plugins` on the host and the client. It logs every slime event.

- [ ] Hatch an egg and feed the baby. Host and client logs show the same `Hatched`, `Fed` and `Grew` lines.
- [ ] The kind, stage and emotion in the `Emotion` lines match on both.
- [ ] A baby that grows shows one `became` line on both.
- [ ] A hit on a grown slime shows one `Hurt` line on each game.

## Extra checks: worthless feed and Equipment Slime item

- On a client, hold a 0-value item (for example a Strange Device) and look at a baby slime. The tip says "Eat worthless item: Hold [E]". Hold E to feed. The item leaves the hand and the log says "Slime fed 0 (no value)".
- Grow a slime to the largest stage. Feed it from on top of it and from its side. Both feeds must work. Stand 8 m away and check that the prompt does not show.
- Land with a grown Equipment Slime aboard. On the host and a client, find the item. It must pop out of the slime and land on the floor beside it, in the same place for both. Reload the save and check again.
- Turn on DebugLogging and check the log shows the slime position and the item landing spot.

## Door and stairs (modded ship)

Install the Wider Ship Mod and the two-storey ship mod. Turn `DebugLogging` on. Land with two grown slimes aboard.

1. Read the log at landing. It has one `Walk map built (landed)` line. It ends with `Route out: ...` or `No route out of the ship: <reason>`.
2. Open the ship door. Watch the slimes. Each one hops through the door, wanders and comes back. The log shows `crossed the ship door outward` and `inward`.
3. Watch the stairs. A slime on either deck walks up or down the stairs on its own. It never stops at the foot.
4. Block the door with furniture. A slime stays inside and logs `has no route out of the ship`. It does not wait at the sill.
5. With a Lantern Slime, check that it walks out and does not jump from inside the ship.

## Results

- Date:
- Mod version:
- Section 1 (host plus client): not tested
- Section 2 (late join): not tested
- Section 3 (disconnect with egg): not tested
- Section 4 (save and reload): not tested
- Section 5 (fired): not tested
- Section 6 (no mod): not tested
- Notes:

## Grown slime hop chains

A grown slime travels in several hops. Watch it from the host and from a client. The chain must look the same on both, and each hop must end where it lands, with no snap back. Land and take off three times while the slime is aboard. It must stay at the same spot in the ship.

## Five slimes: land and take off three times

1. Grow five slimes of mixed size. Turn `DebugLogging` on.
2. Land, open the door, let them wander, then take off. Repeat three times.
3. Check that no slime sits in a wall, in the door frame, in furniture or inside another slime.
4. Check that every slime still hops after each take-off. A stuck slime moves itself within about 20 seconds.
5. Look for "Slime cannot hop" lines. The blocker names the collider and its layer. A missing furniture layer shows here.
6. Walk through a slime. It must not block you.

## Company moon: grown slimes wander

1. Land on the Company moon with two grown slimes.
2. Check that they leave the ship and wander, and can reach the desk area.
3. Check that baby slimes stay aboard.
4. Take off. Check that every slime is aboard in orbit.

## Slime dance with emotes

With two players: one player stands within 12 m of a slime and does an emote. Check that the slime dances with the happy face on both screens, and stops within a second of the emote ending. Check that a scared or hurt slime does not dance.

## Happy dance on abilities

With two players: check that every screen shows the same happy dance (6 seconds) when a Medic slime is bitten, a Scout reaches the main entrance, a Bee Lover slimes a hive, a Lantern arrives inside, a slime grows a size stage, and a baby becomes a grown slime. Check that a scared or hurt slime does not dance, and that two bites 0.5 s apart restart the dance.

## Slimes list

With a host and one client: type `slimes list` on both. Check that both see the same rows (kind, stage, size, health, fed, place). Feed a slime, hurt one, send one into the facility, and check that the client's list matches the host's after a refresh. Repeat with Interactive Terminal API installed on both and removed from both.

## Too-big slimes float in orbit

1. Host a lobby with 3 or more too-big slimes. Stay in orbit. Look out of the windows: the slimes float around the ship, apart from each other.
2. A second player joins late, in orbit. They see the slimes floating at the same spots as the host.
3. Save, quit and load in orbit. The slimes float again.
4. Land. The slimes come down and fly to the ground. Take off (also an early leave). They lift off and follow the ship up.
5. Scan a floating slime from the ship. Try to feed it: feeding is not expected to work.

## Too-big chain (`TooBigChain`)

- Take-off: every too-big slime outside latches on under the ship in one chain, on host and clients, in the same order. A client that joins late (or while the ship is in orbit) sees the same chain and the same orbits.
- Orbit: the links let go from the bottom; each slime drifts to its own orbit. Compare two screens: each slime is at the same spot in its orbit.
- Landing: the slimes gather into the chain and drop off near the ground. Check the log for the `Ship chain: take-off` and `Ship chain: landing` lines and any `could not reach the chain in time` line.
6. Kill a grown slime with a client watching: the client sees it swell and pop, sees goo blobs land and fade, and hears the splat. The Dead Slime is grabbable at once. Repeat with a rocket or landmine: a bigger burst, and the Dead Slime lands a few metres away.

## Version and settings check

- [ ] Both players use the same config and version: no tip. The host log says the player has the host's version and settings.
- [ ] The client changes `[Feeding] NeverEatNames`: the client sees the settings tip. The client log lists the key with both values. The host log names the player.
- [ ] A 0.1.2 client joins: the host log names the player after 20 seconds. The client sees no crash.
- [ ] After the client leaves and loads a game alone, its own `NeverEatNames` applies again and its config file is unchanged.

## Late join: carried items and chips bags

Not yet play tested.

1. Host with a Porter, a Forager and a Scavenger Slime, each carrying items (and a body for the Scavenger). Let a Casino Slime spit a chips bag.
2. A second player joins now. After about 4 seconds, they see the carried items packed in each slime, and the chips bag shows its scan node and value.
3. The host log has one `Late join: sent N carried items and M chips bags` line.

## Idle slime stack

- Host: wait for two or three grown slimes to idle outside. They hop onto each other, largest at the bottom. The top one hops now and then.
- Client (and a late joiner): same stack, same order, same sway; no slime floats or sits inside another.
- Hit a rider: it hops off to the ground. Walk a monster near the stack: all hop off. Recall the ship: all hop off.
- Give a too-big slime time idle outside: up to three grown slimes sit on its top. Fire a super jump or launch it: they hop off first.
- Ship (hand check, not play-tested): fill the deck with grown slimes. They stack inside the ship, not at the door lane, terminal, charger, lever, closet, ladder or suit rack, and no slime touches the ceiling or lamps (debug: `Slime stack formed (ship)` shows top and headroom). Take off and land: the stack stays through orbit; kinds that pop out leave at touchdown, the rest keep the stack and nap. Feed a stacked slime: it stays seated; feed one until too big: it leaves. Walk through the ship: you are never blocked. A late joiner sees the same stacks. Orbit check: with 24 grown slimes aboard before the first landing, `Slime stack formed (ship)` lines appear within a minute and the heartbeat `stacked` is above 0. If not, read `Ship stack refused (<reason>)` and the `refused` field of the `Frame window` line: NotInRoom, MapNotReady, NotIdle, NoBase, Blocked (ship-local spot) or TooLow (headroom and source).

## Napping slimes

Wake kinds: wake a napper by walking up (yawn, stretch, blink, soft sound), by a monster near (small stretch, then scared face, no yawn) and by the ship take-off (small stretch). Host and client must see the same kind.

Leave a grown slime idle until it naps. On the host and on a client, check: closed-eye arcs and a small dot mouth, a slow visible breath, a small "Zzz" every 2 to 3 s within 40 m, and a soft sleepy bubble sound (`NapSoundVolume`) within about 10 m (nearest four only). The `Nap voice on` Debug line names the distance and volume.
