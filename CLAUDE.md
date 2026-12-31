# Contributor notes

## Config rules

- Never change, ignore or reinterpret a setting because of the value it holds. A setting is used as written.
- To change a default, change the default only. Do not move, copy or rewrite old values, old lists or old keys. The mod is unpublished, so there are no old config files to carry forward.
- A value that cannot be parsed or is out of range falls back to the default, with one warning that names the setting.
- A renamed or removed setting stays in the file as an orphan. Do not read it.
- Save-file handling of removed kinds (`RemovedKinds`) is save data, not config, and is allowed.
- `Tests/ConfigAsWrittenTests.cs` guards this rule. It fails if `PluginConfig.cs` gains a migration or any write other than the invalid-value reset.

## Network rules

- A `NetworkVariable` or `NetworkList` uses only `bool`, `int`, `float`, `ulong` or `FixedString128Bytes`.
- Any other type throws on every spawn in game, though the build and the unit tests pass.
- `Tests/NetworkVariableTypesTests.cs` guards this. Add a type to its list only after an in-game spawn proves it.

## Test rules

- A test never asserts on elapsed time. A benchmark prints time and asserts on counted work.
- Never pass a clock value into code under test. Use a modelled cost.
- `Tests/NoWallClockAssertTests.cs` guards this rule.
