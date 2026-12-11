The SDK is how a mod for Pokémon Emerald Expansion on ADMG-101 reaches the game: its data, its events, its world and
its features, by name. A mod is a .NET assembly the game loads as it starts. It holds no game code and no ROM data, so it
runs on any player's copy of the build.

This documentation is for SDK 0.2.11 on Emerald Expansion build 46. See [versions](Versions).

## Start here

- [Getting started](Getting-started): what you need, and the SDK package.
- [Your first mod](Your-first-mod): build the template, install it and watch it run.

## How it works

- [mod.json](Mod-manifest): every field of a mod's manifest.
- [Mod lifecycle](Mod-lifecycle): what runs when, and what happens when mods meet.
- [Load order](Load-order): the player's order of mods, which decides every clash between them.
- [Patch-based compatibility](Patch-based-compatibility): changing another mod through a patch the player can see and turn off.
- [Configuration](Configuration): Emerald Expansion's options, chosen by mods.
- [Feature bindings](Feature-bindings): features switched on by a flag or var.
- [Save data](Save-data): what a mod keeps in the save, and how a save loads later.

## Guides

**Making things**

- [Graphics](Graphics) and [audio](Audio): pictures and sounds, the game's and your own.
- [Content](Content): species, moves, items and the game's other tables.
- [Behaviours](Behaviours): what abilities, items and moves do, written in C#.
- [Trainers](Trainers): teams, pools, difficulty and AI options.
- [Maps](Maps): adding maps, changing the game's, and moving the player.
- [Event scripts](Event-scripts) and [battle scripts](Battle-scripts).
- [Trainer battles](Trainer-battles): battles from scripts, and the steps every trainer battle runs.

**Reading and changing the game**

- [Game data](Game-data): the game's tables, by name.
- [Events](Events): new game, map entered, battle started and the rest.
- [Flags and vars](Flags-and-vars): the game's switches and counters.
- [World state](World-state): the player, the party, and the safe moment to change things.
- [Presentation](Presentation): reading the field to draw it your own way.
- [Game functions](Game-functions): hooking, wrapping, replacing and calling the game's own functions.

**Drawing over the game**

- [Render passes](Render-passes): shaders over the game's picture.
- [UI and input](UI-and-input): your own UI, and input the game doesn't see.

**Features**

[Apricorns](Apricorns) ·
[battle AI](Battle-AI) ·
[battle gimmicks](Battle-gimmicks) ·
[battle start](Battle-start) ·
[berries](Berries) ·
[clock](Clock) ·
[codes](Codes) ·
[companion](Companion) ·
[developer tools](Developer-tools) ·
[DexNav](DexNav) ·
[evolution](Evolution) ·
[fast travel](Fast-travel) ·
[fishing](Fishing) ·
[forms](Forms) ·
[random numbers](Random-numbers) ·
[link play](Link-play) ·
[overworld encounters](Overworld-encounters) ·
[map previews](Map-previews) ·
[move relearner](Move-relearner) ·
[multichoice](Multichoice) ·
[outbreaks](Outbreaks) ·
[party menu](Party-menu) ·
[creating Pokémon](Creating-Pokémon) ·
[random generation](Random-generation) ·
[regions](Regions) ·
[rematches](Rematches) ·
[shops](Shops) ·
[speakers](Speakers) ·
[spot patterns](Spot-patterns) ·
[sprite text](Sprite-text) ·
[start menu](Start-menu) ·
[storage](Storage) ·
[summary screen](Summary-screen) ·
[text speed](Text-speed) ·
[time encounters](Time-encounters) ·
[trainer slides](Trainer-slides) ·
[weather](Weather)

## Reference

- [API reference](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/README.md): every public type and member of the SDK, one page per source file.
- [Platform reference](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/README.md): the platform types a mod meets through the SDK.
- [Versions](Versions): build 46, the SDK's version, compatibility, and what breaks saves.

## For maintainers

- [New Emerald Expansion build](New-Emerald-Expansion-build): how a build of the fork becomes one ADMG-101 can run.
