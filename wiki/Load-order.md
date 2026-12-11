The player orders their mods in the launcher's Mods tab. That list is the load order, and it decides every clash:
wherever two mods change the same thing, the mod higher in the list wins. Your mod can't change its own place or claim
to win. The player decides, by moving mods up and down.

## What it decides

| When two mods... | The mod higher in the load order... |
|---|---|
| Write the same member of a content row (species, items, trainers, the type chart) | Keeps its value. See [content](Content#when-two-mods-change-the-same-row). |
| Change the same part of a base map | Keeps its change. See [maps](Maps). |
| Claim the same key: a sound, a picture, a behaviour, a configuration option, a weather assignment | Has its claim used. See [`ModKeyConflict`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ModKeyConflict.md). |
| Give the same trainer a line for the same slide | Has its line shown, unless the other mod's line is for the current difficulty and its own isn't. See [trainer slides](Trainer-slides). |
| Bind the same control to an input action | Gets the control; the other action doesn't fire. See [`IInputActions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IInputActions.md). |
| Wrap the same function | Is the outermost wrapper, so it runs first and decides whether the others run. See [`GameFunctions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IGameFunctions.md). |
| Provide the same kind of service, such as a render pass or a UI layer | Comes first: its pass runs first, and its layer draws on top. See [`Mod.Provide<T>(T)`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modprovidett). |
| Supply 3D content for the same world | Presents that world. See [below](#3d-worlds). |

When the game starts, the host records the clashes, and the launcher's Mods tab lists them under ISSUES: one warning
for each pair of mods that are on, naming the one that wins, with the things they both change. The winner is worked
out from the list as it is now, so it is right as soon as the player moves a mod. A patch overriding a mod it patches
isn't reported. The record covers content rows, behaviours, sounds, pictures, every keyed claim (configuration
options, weather assignments, the clock, time encounters and the rest), base map parts and input controls.

Some things the load order decides aren't recorded. Trainer slides and fusions are settled only when the game asks for
them, in a battle or when a fusion item is used. 3D worlds aren't recorded either, nor are services the game uses one
at a time, such as a scene source or a resource converter: only the higher mod's is used (a scene source that fails is
retired and the next one is used; a converter that fails isn't replaced). Wrappers,
render passes and UI layers don't clash: every mod's is called, in order, though a wrapper can stop the ones inside it.

Clashes over content rows, behaviours, sounds, the game's own pictures and input controls are also logged. Inside a
mod you can ask:
base map clashes are the `Conflicts` of [`GameMaps.LastComposition`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Maps/GameMaps.md), and
`GameConfig.Conflicts`, `GameClock.Conflicts`, `GameTimeEncounters.Conflicts`, `mod.Audio.Conflicts()` and
`mod.Resources.Conflicts()` list theirs as [`ModKeyConflict`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ModKeyConflict.md) entries.

Inside your own mod, a later claim on a key replaces your earlier one, and your wrappers nest in the order you added
them, the first outermost. Trainer slide lines are the exception: of one mod's lines, the one registered first is used.

## Patches

A mod whose [`mod.json`](Mod-manifest) declares `patches` is a patch for the mods it
names. It always sits directly above the highest of them, however the player rearranges the list: moving a mod takes
its patches with it, and a patch can only move among the other patches of the same mod. So a patch always wins over the
mods it patches. Those mods are its dependencies too, so they load before it. See
[patch-based compatibility](Patch-based-compatibility) for when to make one.

## Where a new mod goes

A mod the player has just added starts at the top of the list, so it wins until the player says otherwise. Then hints
can move it: its own `load_above` and
`load_below` in `mod.json`, and other mods' hints that name it. It goes to
the place that breaks the fewest hints, and of those, the one nearest the top. A patch goes directly above the mods it
patches instead.

Hints are only advice: they place a mod when the player adds it, and afterwards the player can move it anywhere. The
Mods tab can put a mod back where its hints recommend: right-click it and choose **Move to recommended place**. Use
them when your mod belongs next to another one, such as a texture pack that should sit above the mod whose pictures it
improves. Don't use them to win clashes the player should decide.

## The base game and the platform

The base game is below every mod, so any mod's change wins over the game's own. The platform is below every mod too: it
includes the SDK's built-in mod, which can't be moved, and the scene source the SDK provides for the host's 3D view. So
your wrappers are always outside the SDK's own, and a scene source of yours is used before the SDK's.

A few services belong to the platform alone, such as the host's audio mixer and the link session. The platform's comes
before every mod's, so a mod can't replace them, wherever it is in the list.

## Load order and loading

A mod's dependencies always load before it, wherever they are in the list. That decides when code runs: a library your
mod uses is ready by the time your `Load` runs. It doesn't decide clashes. A dependency below your mod in the list still
loses to your mod where you both change the same thing, and one above it still wins.

## 3D worlds

A world is presented by one mod's 3D content alone: that of the mod highest in the load order that presents that world.
Mods lower in the list still present the worlds the higher ones don't, but content from several mods is never combined
in one world.

A world no mod presents is shown as the game's own 2D picture.
