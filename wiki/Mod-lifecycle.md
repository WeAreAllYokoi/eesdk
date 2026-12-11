A mod's life has two halves. Before the game's first frame, the host finds your mod, checks it can run, loads its code
and gives it one chance to set everything up. After that the game runs, and your code runs only when the game reaches
something you hooked, or at a moment the SDK picks for you. This page follows that path, and explains the rules that
decide what happens when mods meet each other, or fail.

## From launch to the first frame

1. **The host finds the mods.** Every folder or zip in the mods folder with a `mod.json` is a mod. The player's own
   choices say which are on, and a mod that's on turns on the mods it depends on. Only mods whose `game_id` is the
   running game's, or a game of its family, take part. See [`ModManifest`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModManifest.md).
2. **It checks them, before any mod code runs.** For each mod, it checks that the project is at least the mod's
   `minimum_recomp_version`, that its dependencies are there in versions it accepts, that no mod it conflicts with is on,
   and that its `requires` block holds on this build. See [`Requirements`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Requirements.md).
3. **It loads them.** Mods load in the player's order, each after the mods it depends on. Your assembly must have
   exactly one public class that implements [`IMod`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IMod.md), with a constructor that takes no
   arguments. The host calls its `Load` once. That's where you call
   [`ExpansionSdk.Attach`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionSdk.md#expansionsdkattachmod), install your hooks, and declare your
   content, scripts and other definitions.
4. **It tells every mod that all mods have loaded**, with [`Mod.AllModsLoaded`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modallmodsloaded).
   It's the place to pick up what other mods provide.
5. **It composes content and freezes the game's tables.** Every mod's content is put together at once, the game's
   tables are moved to their extended copies, and nothing moves again. Definitions the SDK accepts only while mods load
   are refused from here on. See [`ModContent`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md).
6. **It reads the save**, and raises [`Mod.SaveLoaded`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modsaveloaded).
7. **The game starts**, on its own thread.

If a check or a mod's `Load` fails, the native host stops: it takes every mod back, the game doesn't start, and the
player is told which mods failed and why. If content can't be composed, the game doesn't start either, and the player
is told what went wrong.

## What a failed mod takes with it

When a mod's `Load` throws, or a later step refuses it, the host takes back everything the mod did: its hooks,
wrappers and replacements, the services and keyed claims it provided, its event handlers, and what it registered with
the runtime's resources, input actions, sound routes and mod state. A native function the game was given keeps its
address, but a call through it fails instead of running the removed mod's code.

So `Load` can install things in any order. Either all of it stays, or none of it does.

## Who wins when mods meet

Mods often touch the same thing. Each kind of meeting has a fixed rule, so the result doesn't depend on chance:

| What | Rule |
|---|---|
| Wrappers on one function | They nest in the [load order](Load-order), the mod highest in it outermost; one mod's wrappers in the order it added them. See [`GameFunctions`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IGameFunctions.md). |
| Replacing a function | Only one mod can; a second one fails its load. |
| Hooks on one function | All of them run, in the order they were added. |
| Services of one type | All are kept: any the platform provides first, then in the [load order](Load-order), the mod highest in it first. See [`Mod.Provide<T>(T)`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modprovidett). |
| Claims on one key | The mod higher in the [load order](Load-order) wins, and the clash is reported. See [`ModKeyConflict`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ModKeyConflict.md). |
| Writes to one content member | The mod higher in the [load order](Load-order) keeps its value, and the clash is reported. See [`ModContent`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/IModContent.md). |
| A patch and the mod it patches | The patch is always directly above that mod in the load order, so it wins. See [patch-based compatibility](Patch-based-compatibility). |
| Configuration options | See [configuration](Configuration). |

Things a mod adds are named by [keys](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/ModKey.md), `namespace:name`, never by a number or an address.
A key holds the mod's ID, so two mods' additions can't collide by accident; the game's own things use the `game`
namespace.

## Running code while the game runs

The game runs on one thread. Your hooks, wrappers, event handlers and native functions all run on it, inside the
game's own call, and each gets a [`GuestContext`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/GuestContext.md) for reading the game's state and
calling its functions. A context is good only while your callback runs, so keep none for later.

A lot of what a mod wants to do, such as opening a menu or starting a script, isn't safe in the middle of whatever the
game happens to be doing. For that there's the field boundary:
[`RunAtFieldBoundary`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext) runs your work
at the start of the next frame in which the player is on the overworld with nothing else going on. You can ask for it
from any thread. The SDK's requests, such as a shop or a summary screen, use it, which is why they come back as request
objects you check later, rather than results.

## When something throws

What happens when your code throws depends on whether skipping it would leave the game as it was:

- **Providers that don't change game state**, such as a render pass or an overlay, are retired when they throw. The
  next provider is used instead, and the fault is recorded.
- **Keyed gameplay behaviour**, such as an ability's trigger, runs on a copy of the game's state. If it throws before it
  ran game code or changed native memory, the copy is put back, the claim is retired, and the next claim or the game's
  own behaviour runs. If it can't be undone, the game stops.
- **Everything else**, meaning hooks, wrappers, replacements, native functions, field boundary work and event handlers,
  stops the game when it throws. The player is told which mod failed, and where.

## When the game resets

A soft reset restarts the game on the same thread. Mods aren't loaded again: everything they installed stays installed,
and the game starts over under them. Just before it starts over, [`Mod.Resetting`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modresetting)
fires, and field boundary work that's still waiting is dropped.

Some SDK services forget what they hold when this happens, such as registered codes or declared encounters. Each one's
reference page says so in its warnings, since a definition your mod made while loading isn't made again.

## How hooks reach the game

Every function of the build has a patch slot, and calls to the function go through it. That's where the hooks of every
mod, and the SDK's own, sit. A hook sees each call that goes through the slot, and nothing else.

That has a consequence worth knowing. When the game's compiler inlines a function into its caller, that call site has
its own copy of the function's code, and never goes through the slot. Code that changes the same state directly, without
calling the function, is invisible to a hook too. A hook on a function sees most of the game's uses of it, but not
always all of them.

For build 46, every function the SDK hooks was checked. None of the SDK's events, link play, field boundary or
behaviour dispatch depend on an inlined function. Six of its hooks are bypassed somewhere:

| Function | Where the build inlines it | What the SDK does about it |
|---|---|---|
| `GetPlayerTextSpeed` | Its first test, everywhere | [`TextSpeed`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/TextSpeed.md) hooks the split copy, `GetPlayerTextSpeed.part.0`, which every text printer reaches. |
| `MPlayStart` | `m4aSongNumStart`, `m4aSongNumStartOrChange` and `SetPokemonCryTone` | [`GameAudio`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Audio/GameAudio.md) also wraps `m4aSongNumStart`, `m4aSongNumStartOrChange` and `PlayCryInternal`, which cover those starts. |
| `BtlController_EmitTwoReturnValues` | `SetFinalChosenTarget`, which submits the AI's moves | [`GameMegaEvolution`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/MegaEvolution.md) also wraps `SetFinalChosenTarget`. |
| `BtlController_Complete` | The shared battle controller code, such as `BtlController_HandlePrintString` | Nothing needed: the SDK's link battles watch for the player's menus closing, and those call the function. |
| `GetItemPrice` | `GetItemSellPrice` | Nothing needed: [`Shops`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Shops.md) changes only buy prices. |
| `InitMenuNormal` | `CreateYesNoMenuAtPos` | Nothing needed: [`StartMenu`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/StartMenu.md) watches for the Start menu opening, and that calls the function. |

The same holds for your own hooks. Before relying on one, check where the build calls the function. A wrap on
`GetItemPrice`, for example, doesn't change what the game pays when you sell.
