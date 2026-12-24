These files are outside the build. Later stories in the v0.1.0 epic bring them back against the real game API.

Parked code calls `src/Logic/` for pure logic (drop tables, growth, save data).

The slime egg now lives in `src/Egg/`. Only the hatching code here still refers to it.

The E-key patch on `PlayerControllerB.Update` is deleted. Feeding uses an `InteractTrigger` in `src/Slimes/` now.

Hatching lives in `src/Egg/` and `src/Slimes/` now. The old `SlimeNetworkSync` and `StartOfRoundPatch` are gone. The audio RPCs that passed `AudioSource` and `AudioClip` are gone from `SlimeAI`. Netcode cannot send those types. Sound will need an index or an id instead.

Grown slimes save through `GrownSlimeStore` now (`src/Slimes/`), not through the old global JSON file.
- The old Slimed Beehive item and Bee Lover variant were removed. The new ones live in src/Bees.
