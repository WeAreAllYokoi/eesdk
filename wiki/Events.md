Events tell your mod when something happens in the game: a new game or a continue, a save loaded or written, the player
entering a map, a battle starting or ending, a Pokémon being created, a flag or var changing. Subscribe in `Load`, and
your handler runs each time, for as long as the game runs.

```csharp
game.Events.MapEntered += e => mod.Log.Info($"Entered {e.MapName ?? e.Map.ToString()}.");
game.Events.BattleEnded += e => mod.Log.Info("A battle ended.");
```

The events are on [`game.Events`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEvents.md#gameevents):

| Event | Raised | Capability |
|---|---|---|
| `NewGame` | when a new game's data has been set up | `sdk.events.new-game` |
| `ContinueGame` | when the player continues a saved game | `sdk.events.continue` |
| `SaveLoaded` | when the save's party and objects have been loaded | `sdk.events.save` |
| `Saving` | when the game is about to save | `sdk.events.save` |
| `MapEntered` | when the player enters a map | `sdk.events.map` |
| `BattleStarted`, `BattleEnded` | when a battle starts, and when it ends | `sdk.events.battle` |
| `MonCreated` | when the game creates a Pokémon | `sdk.events.mon-created` |
| `FlagChanged`, `VarChanged` | when a flag or var changes | `sdk.events.flags` |

List the capabilities you subscribe to under `requires` in your manifest. Subscribing to an event the build can't
raise throws, naming what's missing; requiring it refuses your mod cleanly before the game starts.

## What a handler can do

A handler runs on the game thread, inside the game function the event comes from, before the game goes on. Its
argument says what happened: [`MapEnteredContext`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEventArgs.md#mapenteredcontext) has the map,
[`MonCreatedContext`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEventArgs.md#moncreatedcontext) the species, level and personality, and
[`FlagChangedContext`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEventArgs.md#flagchangedcontext) the flag and its old and new value.

Its `Guest` is valid only while the handler runs: use it there to call game functions, or to read flags with
[`game.Flags`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Flags/FlagsAndVars.md#expansionflags). Don't keep it.

An event fires in the middle of the game's own code, so it's no place to change what the player is doing: start a
script, move the player or open a menu. Queue that instead with
[`game.RunAtFieldBoundary`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/ExpansionGame.md#expansiongamerunatfieldboundaryactionguestcontext), which runs
it when the field is idle. [World state](World-state) covers that.

## A handler that throws stops the game

Nothing catches a handler's exception. The game stops, naming your mod and the function it was in, because the game
can't safely carry on from the middle of a function with half its work done. Catch what you can recover from inside
your handler.

## What an event doesn't see

Each event is raised by one or more of the game's functions. When the game reaches the same state some other way, the
event isn't raised. For example:

- `MapEntered` isn't raised when the player returns to the map they were on without it loading again: after a battle,
  a menu or the bag, and on an ordinary continue.
- `BattleEnded` isn't raised for link battles, so a `BattleStarted` may have no matching `BattleEnded`.
- A new game clears every flag and var at once, which raises no `FlagChanged` or `VarChanged`.
- `MonCreated` is raised before the game has finished the Pokémon: its caller still sets some of it afterwards.

[`GameEvents`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/Events/GameEvents.md#gameevents) lists each event's gaps. If you need to be sure of a
state, check it when you need it, rather than relying on having seen every change.

## Other moments your mod can use

The platform has a few more on your [`Mod`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#mod):

- [`FrameFinished`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modframefinished), once every frame, on the game thread.
- [`SaveWritten`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modsavewritten), once a save is on disk.
- [`Resetting`](https://github.com/WeAreAllYokoi/eesdk/blob/main/docs/sdk/reference/platform/Mod.md#modresetting), when the player soft-resets. Mods aren't loaded again after
  a reset, so clear anything you keep about the game here.

[Mod lifecycle](Mod-lifecycle) has when each runs.
