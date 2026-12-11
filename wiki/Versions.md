This page says which game the SDK runs on, which versions a mod names, how a mod finds out whether a build has what it
needs, and what can break a player's save.

## The game: build 46

ADMG-101 doesn't ship the game. A player brings a retail Pokémon Emerald ROM and the BPS patch for Emerald Expansion
build 46, and the launcher applies the patch and recompiles the result into a native game on their own machine.

Build 46 is a fork of Emerald Expansion 1.18.0, from upstream commit `d3a8882`, with upstream's fixes after it to
`9a559936` and ADMG-101's changes added one commit at a time: the native host's integration, and the hooks behind
what the SDK opens to mods. Its fork commit is `520b5191`, tagged `build-46`. It's an extended ROM (`.admgrom`): more
data than a GBA cartridge holds, which only ADMG-101 can run.

| | Build 46 |
|---|---|
| Game ID | `emerald-expansion-1.18.0-d3a8882-admg101-r46` |
| Mod game ID, `game_id` in `mod.json` | `emerald-expansion` |
| Recipe | 46 |
| Patched ROM SHA-1 | `5a45e68530ff1854b3ee51fd9133c3cec5d0cc6f` |
| API descriptor | ADMG-101's `target-profiles/api-descriptors/emerald-expansion-1.18.0-d3a8882-admg101-r46.json` |

The API descriptor is generated from build 46's own headers. It holds struct members and their offsets, constants,
name tables, table shapes, flag and var rules and every function's prototype, and no addresses. The SDK picks it because
its ROM SHA-1 matches the running ROM, and reads every address from the game the host loaded.

## The versions a mod names

| Version | What it is | In `mod.json` |
|---|---|---|
| SDK 0.2.11 | The Emerald Expansion SDK, which the host provides as the built-in mod `emerald-expansion-sdk` | `"dependencies": ["emerald-expansion-sdk:^0.2.0"]` |
| Host 0.1.0 | The native host, the version mods' runtime checks compare against | `"minimum_recomp_version": "0.1.0"`, and `recomp:>=0.1.0` as a capability |

`^0.2.0` accepts SDK 0.2.x. While the SDK is 0.x, a release that doesn't break the API raises the patch version
(0.2.7), and one that breaks it raises the minor version (0.3.0); a mod that depends on `^0.2.0` is refused there
rather than failing inside.

A mod built against one SDK release runs on later ones with the same minor version: 0.2.0 runs on any later 0.2.x. A
game with an older SDK refuses it, even if the mod's `^` dependency accepts that SDK.

## How compatibility is decided

What a mod uses decides whether it runs, not which build is running. A mod lists what it needs in its manifest's
`requires`: functions, with their prototypes if it cares, symbols, struct fields and their types, constants, and
capabilities, which stand for what an SDK feature needs. See [`Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Requirements.md#requirements)
for the forms.

The host checks every active mod before the game starts:

| Outcome | When | What happens |
|---|---|---|
| Compatible | Everything holds, and the build is validated | The mod loads |
| Compatible, unvalidated build | Everything holds; the build has a descriptor but no recorded verification | The mod loads, with an `unvalidated-build` warning |
| Incompatible | Something is missing or has changed | The mod is refused, naming the item, and the game doesn't start |
| No descriptor | The build has no API descriptor | Functions and symbols are still checked; a mod that needs fields, constants or prototypes is refused |

A host loads every SDK mod whose requirements hold with no warning on a build its ADMG-101 records as validated, in
`target-profiles/api-descriptors/validated.json`.

A field that moves to another offset is fine, because the SDK reads it at the running build's offset. A field is
incompatible only when it's missing, or its kind, width or signedness no longer fits.

Never reference the prepared game assembly, `EmeraldExpansion.GameFunctions`: its constants would copy one build's
addresses into your mod. The template's build refuses it.

## What breaks saves

A save carries the layout of the state that wrote it, and every mod's data in sections of its own, so most changes are
safe ([save data](Save-data)). These aren't:

| Change | What happens to a save |
|---|---|
| A save of another game | Refused; nothing is overwritten |
| A mod changes which reserved flag or var it keeps something in | The save's old flag is read as the new one: flags and vars are matched by number only |
| A mod changes the format of its own save data | Your mod reads its old bytes; version your blocks yourself |
| Storing a random-generation option ID | IDs change when a mod with rulesets is added or removed ([random generation](Random-generation)) |
| Fusion mods added, removed or reordered, when the SDK picks the partner slot | A fusion can get another slot, and with it a partner the save kept for another fusion; give `PartnerSlot` to keep yours ([forms](Forms#fusions)) |

These are safe:

- **A mod removed:** its data stays in the save, and its added content's IDs stay reserved, so the content comes back
  where it was when the mod returns.
- **A mod added:** its content gets new IDs; nothing already in the save moves.
- **Mods loading in another order:** added content keeps the IDs the save recorded.
- **Apricorn tree mods added, removed or reordered:** each tree's picked state is saved by its name, so it stays with
  its tree ([apricorns](Apricorns)).
- **Two mods with fusions:** fusions share one registry, so their partner slots don't overlap
  ([forms](Forms#fusions)).
- **A later version of the game:** fields are matched by name; a new field starts at zero, and one the version doesn't
  have is kept for a version that does.
